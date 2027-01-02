using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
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
    public DeploymentCapabilities Capabilities { get; } = new(
        ExamPublishing: true,
        WebsiteSettings: false,
        AdvertisingSettings: false,
        PublishedExamManagement: false,
        SharedWebsiteData: false);

    public AzureDevOpsPublisher(HttpClient? http = null) => _http = http ?? new HttpClient();

    public async Task<GitHubPublishResult> TestConnectionAsync(
        DeploymentSettings settings, CancellationToken cancellationToken = default)
    {
        if (!settings.IsAzureDevOpsComplete)
            return new(false, "Enter the Azure DevOps organization, project, repository, branch, folder and PAT. The folder must be a safe repository-relative path; absolute paths and '.' or '..' segments are not allowed.");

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
        DeploymentSettings settings, string localFile, CancellationToken cancellationToken = default)
    {
        if (!settings.IsAzureDevOpsComplete)
            return new(false, "Complete the Azure DevOps organization, project, repository, branch, folder and PAT settings first.");
        if (!File.Exists(localFile))
            return new(false, "The exam file to publish was not found.");

        var pushAttempted = false;
        try
        {
            var read = new Reader().FromOefFile(localFile);
            if (!read.Success || read.Exam is null)
                return new(false, "The selected file could not be read as an OEF exam. Nothing was published.");
            if (string.IsNullOrWhiteSpace(read.Exam.Properties.ProviderId))
                return new(false, "Assign this exam to a provider in Creator before publishing. The V4 exam catalogue requires provider metadata.");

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

            async Task<(bool Exists, string? Content)> ReadRepositoryFileAsync(string repositoryPath)
            {
                var url = $"{repositoryUrl}/items?path={Uri.EscapeDataString(repositoryPath)}&includeContent=true&api-version=7.1";
                using var request = CreateRequest(HttpMethod.Get, settings, url);
                using var response = await _http.SendAsync(request, cancellationToken);
                if (response.StatusCode == HttpStatusCode.NotFound) return (false, null);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                if (!response.IsSuccessStatusCode)
                    throw new HttpRequestException($"Could not read '{repositoryPath}' ({(int)response.StatusCode}): {ReadMessage(body)}");
                return (true, JsonNode.Parse(body)?["content"]?.GetValue<string>());
            }

            var examPath = "/" + folder + "/" + fileName;
            var manifestPath = "/" + folder + "/index.json";
            var existingExam = await ReadRepositoryFileAsync(examPath);
            var existingManifest = await ReadRepositoryFileAsync(manifestPath);

            JsonObject manifest;
            if (!existingManifest.Exists)
                manifest = new JsonObject();
            else
            {
                if (string.IsNullOrWhiteSpace(existingManifest.Content))
                    return new(false, "The existing exam index could not be read safely. No files were published.");
                try { manifest = JsonNode.Parse(existingManifest.Content)?.AsObject() ?? new JsonObject(); }
                catch (Exception ex) { return new(false, $"The existing exam index is not valid JSON: {ex.Message}. No files were published."); }
            }

            var examNames = manifest["exams"] as JsonArray ?? new JsonArray();
            var existingEntry = examNames.FirstOrDefault(item =>
                item is JsonValue value && value.TryGetValue<string>(out var legacyName)
                    ? string.Equals(legacyName, fileName, StringComparison.OrdinalIgnoreCase)
                    : item is JsonObject obj && string.Equals(
                        obj["fileName"]?.GetValue<string>() ?? obj["file"]?.GetValue<string>(),
                        fileName, StringComparison.OrdinalIgnoreCase));
            var properties = read.Exam.Properties;
            var metadata = new JsonObject
            {
                ["fileName"] = fileName,
                ["title"] = properties.Title,
                ["code"] = properties.Code,
                ["providerId"] = properties.ProviderId,
                ["minimumAdvanceSchedulingHours"] = Math.Max(24, properties.MinimumAdvanceSchedulingHours),
                ["cancellationCutoffHours"] = Math.Max(0, properties.CancellationCutoffHours),
                ["noShowGraceMinutes"] = Math.Clamp(properties.NoShowGraceMinutes, 0, 1440),
                ["maximumReschedules"] = Math.Max(0, properties.MaximumReschedules),
                ["timeLimit"] = Math.Max(0, properties.TimeLimit),
                ["hideAnswers"] = properties.HideAnswers
            };
            if (existingEntry is not null)
            {
                var index = examNames.IndexOf(existingEntry);
                examNames[index] = metadata;
            }
            else
            {
                examNames.Add(metadata);
            }
            manifest["exams"] = examNames;

            var changes = new JsonArray
            {
                new JsonObject
                {
                    ["changeType"] = existingExam.Exists ? "edit" : "add",
                    ["item"] = new JsonObject { ["path"] = examPath },
                    ["newContent"] = new JsonObject
                    {
                        ["content"] = Convert.ToBase64String(await File.ReadAllBytesAsync(localFile, cancellationToken)),
                        ["contentType"] = "base64encoded"
                    }
                },
                new JsonObject
                {
                    ["changeType"] = existingManifest.Exists ? "edit" : "add",
                    ["item"] = new JsonObject { ["path"] = manifestPath },
                    ["newContent"] = new JsonObject
                    {
                        ["content"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(manifest.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }))),
                        ["contentType"] = "base64encoded"
                    }
                }
            };

            var push = new JsonObject
            {
                ["refUpdates"] = new JsonArray(new JsonObject
                {
                    ["name"] = "refs/heads/" + settings.Branch.Trim(),
                    ["oldObjectId"] = oldObjectId
                }),
                ["commits"] = new JsonArray(new JsonObject
                {
                    ["comment"] = $"Publish exam {fileName} and update exam index",
                    ["changes"] = changes
                })
            };

            using var pushRequest = CreateRequest(HttpMethod.Post, settings, $"{repositoryUrl}/pushes?api-version=7.1");
            pushRequest.Content = new StringContent(push.ToJsonString(), Encoding.UTF8, "application/json");
            pushAttempted = true;
            using var pushResponse = await _http.SendAsync(pushRequest, cancellationToken);
            var pushBody = await pushResponse.Content.ReadAsStringAsync(cancellationToken);
            if (!pushResponse.IsSuccessStatusCode)
                return new(false, $"Azure Repos rejected the push ({(int)pushResponse.StatusCode}): {ReadMessage(pushBody)}. Confirm the PAT has Code (Read & write) scope and the identity can contribute to this branch.");

            // Azure Repos returns the created commit in the push response. Preserve that
            // revision in the result so the user can distinguish an accepted push from
            // a connection test (and can inspect the exact repository change).
            string? commitId = null;
            try
            {
                commitId = JsonNode.Parse(pushBody)?["commits"]?.AsArray()
                    .FirstOrDefault()?[ "commitId" ]?.GetValue<string>();
            }
            catch (JsonException) { }

            var webUrl = $"https://dev.azure.com/{Uri.EscapeDataString(settings.AzureOrganization)}/{Uri.EscapeDataString(settings.AzureProject)}/_git/{Uri.EscapeDataString(settings.AzureRepository)}?path={Uri.EscapeDataString(remotePath)}";
            var revision = string.IsNullOrWhiteSpace(commitId)
                ? "Azure Repos accepted the push, but did not return a commit ID."
                : $"Azure Repos accepted commit {commitId}.";
            return new(true, $"{revision} Published {fileName} and updated index.json in the same commit. The configured website hosting pipeline must deploy this branch before candidates can see the update.", webUrl);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) when (pushAttempted)
        {
            return new(false, $"Azure DevOps could not confirm the push result: {ex.Message}. The server may have accepted the commit before the connection was interrupted. Check the target branch commit history for the exam publish commit before retrying.");
        }
        catch (Exception ex) { return new(false, $"Azure DevOps exam publishing failed before the push was submitted: {ex.Message}"); }
    }


    async Task<DeploymentResult> IExamDeploymentProvider.TestConnectionAsync(
        DeploymentSettings settings, CancellationToken cancellationToken)
    {
        var result = await TestConnectionAsync(settings, cancellationToken);
        return new DeploymentResult(result.Success, result.Message, result.Url);
    }

    async Task<DeploymentResult> IExamDeploymentProvider.PublishExamAsync(
        DeploymentSettings settings, ExamDeploymentRequest request, CancellationToken cancellationToken)
    {
        var result = await PublishExamAsync(settings, request.SourceFilePath, cancellationToken);
        return new DeploymentResult(result.Success, result.Message, result.Url);
    }

    private static string RepositoryApiUrl(DeploymentSettings settings) =>
        $"https://dev.azure.com/{Uri.EscapeDataString(settings.AzureOrganization.Trim())}/{Uri.EscapeDataString(settings.AzureProject.Trim())}/_apis/git/repositories/{Uri.EscapeDataString(settings.AzureRepository.Trim())}";

    private static HttpRequestMessage CreateRequest(HttpMethod method, DeploymentSettings settings, string url)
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
