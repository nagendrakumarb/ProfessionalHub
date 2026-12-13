using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using OpenExamSuite.Creator.Engine.Services;
using OpenExamSuite.Shared.Utilities;

namespace OpenExamSuite.Creator.Services;

/// <summary>
/// Publishes exam files to an Azure Repos Git repository using the Azure DevOps REST API.
/// A Personal Access Token is supplied by the user and is never logged.
/// </summary>
public sealed class AzureDevOpsPublisher : IExamDeploymentProvider
{
    private readonly HttpClient _http;

    public string ProviderId => "AzureDevOps";

    public AzureDevOpsPublisher(HttpClient? http = null) => _http = http ?? new HttpClient();

    public async Task<GitHubPublishResult> TestConnectionAsync(
        GitHubPublishSettings settings, CancellationToken cancellationToken = default)
    {
        if (!settings.IsAzureDevOpsComplete)
            return new(false, "Enter the Azure DevOps organization, project, repository, branch, folder and PAT first.");

        try
        {
            var repositoryUrl = RepositoryApiUrl(settings);
            using var repositoryRequest = CreateRequest(HttpMethod.Get, settings, repositoryUrl);
            using var repositoryResponse = await _http.SendAsync(repositoryRequest, cancellationToken);
            var repositoryBody = await repositoryResponse.Content.ReadAsStringAsync(cancellationToken);
            if (!repositoryResponse.IsSuccessStatusCode)
                return new(false, $"Azure DevOps repository access failed ({(int)repositoryResponse.StatusCode}): {ReadMessage(repositoryBody)}. Check the organization, project, repository and PAT Code scope.");

            var refsUrl = $"{repositoryUrl}/refs?filter={Uri.EscapeDataString("heads/" + settings.Branch.Trim())}&api-version=7.1";
            using var refsRequest = CreateRequest(HttpMethod.Get, settings, refsUrl);
            using var refsResponse = await _http.SendAsync(refsRequest, cancellationToken);
            var refsBody = await refsResponse.Content.ReadAsStringAsync(cancellationToken);
            if (!refsResponse.IsSuccessStatusCode)
                return new(false, $"Repository is accessible, but branch lookup failed ({(int)refsResponse.StatusCode}): {ReadMessage(refsBody)}");

            var refs = JsonNode.Parse(refsBody)?["value"]?.AsArray();
            var branchExists = refs?.Any(item => string.Equals(
                item?["name"]?.GetValue<string>(), "refs/heads/" + settings.Branch.Trim(), StringComparison.OrdinalIgnoreCase)) == true;
            if (!branchExists)
                return new(false, $"Repository is accessible, but branch '{settings.Branch}' was not found.");

            var repositoryName = JsonNode.Parse(repositoryBody)?["name"]?.GetValue<string>() ?? settings.AzureRepository;
            return new(true, $"Azure DevOps repository and branch are accessible: {settings.AzureProject}/{repositoryName}. Publishing requires a PAT with Code (Read & write) scope.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) { return new(false, $"Azure DevOps connection test failed: {ex.Message}"); }
    }

    public async Task<GitHubPublishResult> PublishExamAsync(
        GitHubPublishSettings settings, string localFile, CancellationToken cancellationToken = default)
    {
        if (!settings.IsAzureDevOpsComplete)
            return new(false, "Complete the Azure DevOps organization, project, repository, branch, folder and PAT settings first.");
        if (!File.Exists(localFile))
            return new(false, "The exam file to publish was not found.");

        try
        {
            var read = new Reader().FromOefFile(localFile);
            if (!read.Success || read.Exam is null)
                return new(false, "The selected file could not be read as an OEF exam. Nothing was published.");

            var validationIssues = new QuestionBankService().ValidateForPublishing(read.Exam);
            if (validationIssues.Count > 0)
            {
                var details = string.Join(Environment.NewLine,
                    validationIssues.Select(issue => $"- {issue.Message}").Distinct());
                return new(false, $"Fix the following exam and question-bank issues before publishing:{Environment.NewLine}{details}");
            }

            var fileName = Path.GetFileName(localFile);
            var folder = settings.Path.Trim().Trim('/');
            var remotePath = "/" + string.Join("/", (folder + "/" + fileName).Split('/').Select(Uri.EscapeDataString));
            var repositoryUrl = RepositoryApiUrl(settings);

            var refsUrl = $"{repositoryUrl}/refs?filter={Uri.EscapeDataString("heads/" + settings.Branch.Trim())}&api-version=7.1";
            using var refsRequest = CreateRequest(HttpMethod.Get, settings, refsUrl);
            using var refsResponse = await _http.SendAsync(refsRequest, cancellationToken);
            var refsBody = await refsResponse.Content.ReadAsStringAsync(cancellationToken);
            if (!refsResponse.IsSuccessStatusCode)
                return new(false, $"Could not read the target branch ({(int)refsResponse.StatusCode}): {ReadMessage(refsBody)}");

            var refs = JsonNode.Parse(refsBody)?["value"]?.AsArray();
            var branch = refs?.FirstOrDefault(item => string.Equals(
                item?["name"]?.GetValue<string>(), "refs/heads/" + settings.Branch.Trim(), StringComparison.OrdinalIgnoreCase));
            var oldObjectId = branch?["objectId"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(oldObjectId))
                return new(false, $"Branch '{settings.Branch}' was not found. Nothing was published.");

            var itemUrl = $"{repositoryUrl}/items?path={Uri.EscapeDataString(remotePath)}&includeContentMetadata=true&api-version=7.1";
            using var itemRequest = CreateRequest(HttpMethod.Get, settings, itemUrl);
            using var itemResponse = await _http.SendAsync(itemRequest, cancellationToken);
            if (itemResponse.StatusCode != HttpStatusCode.NotFound && !itemResponse.IsSuccessStatusCode)
            {
                var itemError = await itemResponse.Content.ReadAsStringAsync(cancellationToken);
                return new(false, $"Could not check the destination file ({(int)itemResponse.StatusCode}): {ReadMessage(itemError)}");
            }
            var changeType = itemResponse.StatusCode == HttpStatusCode.NotFound ? "add" : "edit";

            var bytes = await File.ReadAllBytesAsync(localFile, cancellationToken);
            var push = new JsonObject
            {
                ["refUpdates"] = new JsonArray(new JsonObject
                {
                    ["name"] = "refs/heads/" + settings.Branch.Trim(),
                    ["oldObjectId"] = oldObjectId
                }),
                ["commits"] = new JsonArray(new JsonObject
                {
                    ["comment"] = $"Publish exam {fileName}",
                    ["changes"] = new JsonArray(new JsonObject
                    {
                        ["changeType"] = changeType,
                        ["item"] = new JsonObject { ["path"] = remotePath },
                        ["newContent"] = new JsonObject
                        {
                            ["content"] = Convert.ToBase64String(bytes),
                            ["contentType"] = "base64encoded"
                        }
                    })
                })
            };

            using var pushRequest = CreateRequest(HttpMethod.Post, settings, $"{repositoryUrl}/pushes?api-version=7.1");
            pushRequest.Content = new StringContent(push.ToJsonString(), Encoding.UTF8, "application/json");
            using var pushResponse = await _http.SendAsync(pushRequest, cancellationToken);
            var pushBody = await pushResponse.Content.ReadAsStringAsync(cancellationToken);
            if (!pushResponse.IsSuccessStatusCode)
                return new(false, $"Azure Repos rejected the push ({(int)pushResponse.StatusCode}): {ReadMessage(pushBody)}. Confirm the PAT has Code (Read & write) scope and the identity can contribute to this branch.");

            var webUrl = $"https://dev.azure.com/{Uri.EscapeDataString(settings.AzureOrganization)}/{Uri.EscapeDataString(settings.AzureProject)}/_git/{Uri.EscapeDataString(settings.AzureRepository)}?path={Uri.EscapeDataString(remotePath)}";
            return new(true, $"Published and committed {fileName} to Azure Repos. The configured website hosting pipeline must deploy this branch before candidates can see the update.", webUrl);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) { return new(false, $"Azure DevOps exam publishing failed: {ex.Message}"); }
    }

    private static string RepositoryApiUrl(GitHubPublishSettings settings) =>
        $"https://dev.azure.com/{Uri.EscapeDataString(settings.AzureOrganization.Trim())}/{Uri.EscapeDataString(settings.AzureProject.Trim())}/_apis/git/repositories/{Uri.EscapeDataString(settings.AzureRepository.Trim())}";

    private static HttpRequestMessage CreateRequest(HttpMethod method, GitHubPublishSettings settings, string url)
    {
        var request = new HttpRequestMessage(method, url);
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes(":" + settings.Token.Trim()));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.UserAgent.ParseAdd("OpenExamSuite-Creator");
        return request;
    }

    private static string ReadMessage(string json)
    {
        try { return JsonNode.Parse(json)?["message"]?.GetValue<string>() ?? json; }
        catch { return string.IsNullOrWhiteSpace(json) ? "No additional details were returned." : json; }
    }
}
