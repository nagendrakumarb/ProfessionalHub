using System.Net;
using System.Net.Http.Headers;
using System.Runtime.Versioning;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenExamSuite.Creator.Engine.Services;
using OpenExamSuite.Shared.Utilities;

namespace OpenExamSuite.Creator.Services;

/// <summary>
/// Persists Creator deployment settings in the current user's application-data folder.
/// New tokens use the cross-platform .NET Data Protection API and a per-user key ring.
/// Legacy Windows DPAPI tokens remain readable for backward compatibility.
/// </summary>
public sealed class GitHubSettingsStore
{
    private const string PortableTokenPrefix = "dp1:";
    private static readonly byte[] LegacyEntropy = Encoding.UTF8.GetBytes("OpenExamSuite.GitHubPublish.v1");
    private readonly string _file = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenExamSuite", "github-publish.json");
    private readonly IDataProtector _protector;

    public string? LastLoadError { get; private set; }

    public GitHubSettingsStore()
    {
        var keyDirectory = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenExamSuite", "DataProtectionKeys");
        Directory.CreateDirectory(keyDirectory);
        _protector = DataProtectionProvider.Create(new DirectoryInfo(keyDirectory))
            .CreateProtector("OpenExamSuite.Creator.DeploymentToken.v1");
    }

    public GitHubPublishSettings Load()
    {
        LastLoadError = null;
        var settings = new GitHubPublishSettings();
        try
        {
            if (!File.Exists(_file)) return settings;
            var node = JsonNode.Parse(File.ReadAllText(_file))?.AsObject()
                ?? throw new InvalidDataException("The saved settings file is empty or is not a JSON object.");
            settings.DeploymentProvider = node["deploymentProvider"]?.GetValue<string>() ?? "GitHub";
            settings.AzureOrganization = node["azureOrganization"]?.GetValue<string>() ?? "";
            settings.AzureProject = node["azureProject"]?.GetValue<string>() ?? "";
            settings.AzureRepository = node["azureRepository"]?.GetValue<string>() ?? "";
            settings.Owner = node["owner"]?.GetValue<string>() ?? "";
            settings.Repo = node["repo"]?.GetValue<string>() ?? "";
            settings.AllowedGitHubRepositories = node["allowedGitHubRepositories"] is JsonArray allowed
                ? allowed.Select(x => x?.GetValue<string>() ?? "").Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                : [];
            settings.Branch = node["branch"]?.GetValue<string>() ?? "main";
            settings.Path = node["path"]?.GetValue<string>() ?? settings.Path;
            if (string.Equals(settings.Path.Trim('/'), "SmnticEdtn-II/src/Apps/WebApp/wwwroot/exams", StringComparison.OrdinalIgnoreCase))
                settings.Path = "Apps/ProfessionalHub/wwwroot/exams";
            settings.GoogleClientId = node["googleClientId"]?.GetValue<string>() ?? "";
            settings.ShowCorrectionOptionsPanel = node["showCorrectionOptionsPanel"]?.GetValue<bool>() ?? false;
            settings.ShowJobMatchImprovementsPanel = node["showJobMatchImprovementsPanel"]?.GetValue<bool>() ?? false;
            settings.AdvertisingEnabled = node["advertisingEnabled"]?.GetValue<bool>() ?? false;
            settings.AdvertisingSiteApproved = node["advertisingSiteApproved"]?.GetValue<bool>() ?? false;
            settings.AdvertisingVerificationMode = node["advertisingVerificationMode"]?.GetValue<bool>() ?? false;
            settings.AdvertisingProvider = node["advertisingProvider"]?.GetValue<string>() ?? "GoogleAdSense";
            settings.AdvertisingPublisherId = node["advertisingPublisherId"]?.GetValue<string>() ?? "";
            settings.AdvertisingDashboardSlot = node["advertisingDashboardSlot"]?.GetValue<string>() ?? "";
            settings.AdvertisingLearningSlot = node["advertisingLearningSlot"]?.GetValue<string>() ?? "";
            settings.AdvertisingPracticeSlot = node["advertisingPracticeSlot"]?.GetValue<string>() ?? "";
            var protectedToken = node["token"]?.GetValue<string>() ?? "";
            if (protectedToken.StartsWith(PortableTokenPrefix, StringComparison.Ordinal))
                settings.Token = _protector.Unprotect(protectedToken[PortableTokenPrefix.Length..]);
            else if (protectedToken.Length > 0 && OperatingSystem.IsWindows())
            {
                try { settings.Token = UnprotectLegacyWindows(protectedToken); }
                catch (Exception ex)
                {
                    LastLoadError = $"The legacy saved provider token could not be decrypted: {ex.Message}. Repository and website settings were loaded, but reconnect with a replacement token.";
                    settings.Token = "";
                }
            }
        }
        catch (Exception ex)
        {
            // Keep the app usable, but expose the failure so a saved token is never
            // silently presented as though no credentials had been configured.
            LastLoadError = $"Saved provider settings could not be read or decrypted: {ex.Message}";
        }
        return settings;
    }

    public void Save(GitHubPublishSettings settings)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_file)!);
        var node = new JsonObject
        {
            ["deploymentProvider"] = settings.DeploymentProvider,
            ["azureOrganization"] = settings.AzureOrganization.Trim(),
            ["azureProject"] = settings.AzureProject.Trim(),
            ["azureRepository"] = settings.AzureRepository.Trim(),
            ["owner"] = settings.Owner.Trim(),
            ["repo"] = settings.Repo.Trim(),
            ["allowedGitHubRepositories"] = new JsonArray(settings.AllowedGitHubRepositories.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Select(x => (JsonNode?)JsonValue.Create(x.Trim())).ToArray()),
            ["branch"] = settings.Branch.Trim(),
            ["path"] = settings.Path.Trim().Trim('/'),
            ["googleClientId"] = settings.GoogleClientId.Trim(),
            ["showCorrectionOptionsPanel"] = settings.ShowCorrectionOptionsPanel,
            ["showJobMatchImprovementsPanel"] = settings.ShowJobMatchImprovementsPanel,
            ["advertisingEnabled"] = settings.AdvertisingEnabled,
            ["advertisingSiteApproved"] = settings.AdvertisingSiteApproved,
            ["advertisingVerificationMode"] = settings.AdvertisingVerificationMode,
            ["advertisingProvider"] = settings.AdvertisingProvider,
            ["advertisingPublisherId"] = settings.AdvertisingPublisherId,
            ["advertisingDashboardSlot"] = settings.AdvertisingDashboardSlot,
            ["advertisingLearningSlot"] = settings.AdvertisingLearningSlot,
            ["advertisingPracticeSlot"] = settings.AdvertisingPracticeSlot,
            ["token"] = string.IsNullOrWhiteSpace(settings.Token)
                ? ""
                : PortableTokenPrefix + _protector.Protect(settings.Token.Trim())
        };
        // Replace atomically so an interrupted shutdown cannot leave a truncated
        // settings file (which previously made all saved fields appear to vanish).
        var temporaryFile = _file + ".new";
        try
        {
            File.WriteAllText(temporaryFile, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporaryFile, _file, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryFile)) File.Delete(temporaryFile);
        }
    }

    [SupportedOSPlatform("windows")]
    private static string UnprotectLegacyWindows(string value) =>
        Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value), LegacyEntropy, DataProtectionScope.CurrentUser));
}

/// <summary>Uploads files with the GitHub REST API: PUT /repos/{owner}/{repo}/contents/{path}.</summary>
public sealed class GitHubPublisher : IExamDeploymentProvider
{
    public string ProviderId => "GitHub";
    public DeploymentCapabilities Capabilities { get; } = new(
        ExamPublishing: true,
        WebsiteSettings: true,
        AdvertisingSettings: true,
        PublishedExamManagement: true,
        SharedWebsiteData: true);
    private const string ApiRoot = "https://api.github.com";
    // Website-wide files live under WebApp/wwwroot; Path is only the exams folder.
    private const string WebRootPath = "Apps/ProfessionalHub/wwwroot";
    private readonly HttpClient _http;

    public GitHubPublisher(HttpClient? http = null)
    {
        _http = http ?? new HttpClient();
    }

    public async Task<GitHubPublishResult> TestConnectionAsync(
        DeploymentSettings settings, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(settings.Owner) || string.IsNullOrWhiteSpace(settings.Repo)
            || string.IsNullOrWhiteSpace(settings.Branch) || string.IsNullOrWhiteSpace(settings.Token))
            return new(false, "Enter the repository owner, repository name, branch and fine-grained token first.");
        if (!settings.HasSafeRepositoryFolder)
            return new(false, "Enter a safe repository-relative folder. Absolute paths, empty segments, '.' and '..' segments are not allowed.");

        try
        {
            var repositoryUrl = $"{ApiRoot}/repos/{Uri.EscapeDataString(settings.Owner.Trim())}/{Uri.EscapeDataString(settings.Repo.Trim())}";
            using var repositoryRequest = CreateRequest(HttpMethod.Get, settings, repositoryUrl);
            using var repositoryResponse = await _http.SendAsync(repositoryRequest, cancellationToken);
            var repositoryBody = await repositoryResponse.Content.ReadAsStringAsync(cancellationToken);
            if (!repositoryResponse.IsSuccessStatusCode)
            {
                var detail = "";
                try { detail = JsonNode.Parse(repositoryBody)?["message"]?.GetValue<string>() ?? ""; } catch { }
                return new(false, $"GitHub could not access this repository ({(int)repositoryResponse.StatusCode}: {detail}). Check the owner, repository and token access.");
            }

            var repository = JsonNode.Parse(repositoryBody)?.AsObject();
            var canPush = repository?["permissions"]?["push"]?.GetValue<bool>() ?? false;
            if (!canPush)
                return new(false, "The token can read this repository but does not have confirmed push permission. Grant the minimum required Contents read/write access.");

            var branchUrl = $"{repositoryUrl}/git/ref/heads/{Uri.EscapeDataString(settings.Branch.Trim())}";
            using var branchRequest = CreateRequest(HttpMethod.Get, settings, branchUrl);
            using var branchResponse = await _http.SendAsync(branchRequest, cancellationToken);
            if (!branchResponse.IsSuccessStatusCode)
                return new(false, $"Repository access is valid, but branch '{settings.Branch}' could not be found or read. Check the branch name and token permissions.");

            var htmlUrl = repository?["html_url"]?.GetValue<string>();
            return new(true, $"Connection verified. The token can access and push to {settings.Owner}/{settings.Repo} on branch {settings.Branch}.", htmlUrl);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) { return new(false, $"Connection test failed: {ex.Message}"); }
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

    public async Task<GitHubPublishResult> PublishSignInSettingsAsync(
        GitHubPublishSettings settings, CancellationToken cancellationToken = default)
    {
        if (!settings.IsComplete)
            return new(false, "Complete the GitHub repository and token settings first.");

        try
        {
            var configPath = $"{WebRootPath}/appsettings.json";
            var (existing, _) = await GetFileAsync(settings, configPath, cancellationToken);
            if (existing is null)
                return new(false, $"Could not find the WebApp configuration at {configPath}. Verify that the selected repository contains the WebApp project.");

            var root = JsonNode.Parse(Encoding.UTF8.GetString(existing))?.AsObject()
                ?? throw new JsonException("The WebApp settings file is not a JSON object.");
            var auth = root["Authentication"] as JsonObject ?? new JsonObject();
            auth.Remove("Microsoft");
            var google = auth["Google"] as JsonObject ?? new JsonObject();
            if (!string.IsNullOrWhiteSpace(settings.GoogleClientId))
            {
                google["ClientId"] = settings.GoogleClientId.Trim();
                google["Authority"] = "https://accounts.google.com";
                auth["Google"] = google;
            }
            else
            {
                auth.Remove("Google");
            }
            root["Authentication"] = auth;
            var resumeSettings = root["ResumeSettings"] as JsonObject ?? new JsonObject();
            resumeSettings["ShowCorrectionOptionsPanel"] = settings.ShowCorrectionOptionsPanel;
            resumeSettings["ShowJobMatchImprovementsPanel"] = settings.ShowJobMatchImprovementsPanel;
            root["ResumeSettings"] = resumeSettings;

            var result = await PutFileAsync(settings, configPath,
                Encoding.UTF8.GetBytes(root.ToJsonString(new JsonSerializerOptions { WriteIndented = true })),
                "Update website sign-in and resume settings", cancellationToken);
            return result.Success
                ? new(true, "Website settings published. The hosting workflow will deploy them when it is configured to watch this branch.", result.Url)
                : result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) { return new(false, $"Could not publish sign-in settings: {ex.Message}"); }
    }

    public async Task<GitHubPublishResult> PublishAdvertisingSettingsAsync(
        GitHubPublishSettings settings, CancellationToken cancellationToken = default)
    {
        if (!settings.IsComplete) return new(false, "Complete the GitHub repository and token settings first.");
        var publisherId = settings.AdvertisingPublisherId.Trim();
        var validPublisherId = System.Text.RegularExpressions.Regex.IsMatch(publisherId, @"^ca-pub-\d{16}$");
        if (settings.AdvertisingVerificationMode && !validPublisherId)
            return new(false, "Enter a valid AdSense publisher ID before publishing site-verification mode.");
        if (settings.AdvertisingEnabled && settings.AdvertisingVerificationMode)
            return new(false, "Turn off site-verification mode before enabling ad placements. Verification mode publishes ownership metadata only.");
        if (settings.AdvertisingEnabled && !AdvertisingPublicationPolicy.CanPublishLivePlacements)
            return new(false, AdvertisingPublicationPolicy.LivePlacementRestriction);
        if (!string.Equals(settings.AdvertisingProvider, "GoogleAdSense", StringComparison.Ordinal))
            return new(false, "Only Google AdSense has an installed advertising adapter.");
        try
        {
            var configuration = JsonSerializer.SerializeToUtf8Bytes(new
            {
                enabled = settings.AdvertisingEnabled && settings.AdvertisingSiteApproved,
                provider = settings.AdvertisingProvider,
                siteApproved = settings.AdvertisingSiteApproved,
                verificationMode = settings.AdvertisingVerificationMode,
                publisherId,
                ads = new
                {
                    dashboard = settings.AdvertisingDashboardSlot.Trim(),
                    learning = settings.AdvertisingLearningSlot.Trim(),
                    practice = settings.AdvertisingPracticeSlot.Trim()
                }
            }, new JsonSerializerOptions { WriteIndented = true });
            var webRoot = WebRootPath;
            if (validPublisherId)
            {
                var adsTxt = Encoding.UTF8.GetBytes($"google.com, {publisherId.Replace("ca-pub-", "pub-", StringComparison.Ordinal)}, DIRECT, f08c47fec0942fa0\n");
                var adsTxtResult = await PutFileAsync(settings, $"{webRoot}/ads.txt", adsTxt,
                    "Publish AdSense ads.txt authorization", cancellationToken);
                if (!adsTxtResult.Success) return adsTxtResult;
            }
            var folder = $"{webRoot}/_content/ProfessionalHub.Advertising";
            var configResult = await PutFileAsync(settings, $"{folder}/advertising-config.json", configuration,
                "Publish advertising configuration", cancellationToken);
            if (!configResult.Success) return configResult;

            // Remove artifacts left by the retired owner-key signing workflow.
            foreach (var legacyPath in new[]
            {
                $"{folder}/owner-public-key.pem",
                $"{folder}/advertising-config.signed.json"
            })
            {
                var cleanup = await DeleteFileIfExistsAsync(settings, legacyPath,
                    "Remove obsolete signed advertising artifact", cancellationToken);
                if (!cleanup.Success)
                    return new GitHubPublishResult(true,
                        $"Advertising settings were published, but obsolete file '{legacyPath}' could not be removed: {cleanup.Message}",
                        configResult.Url) { IsPartial = true };
            }

            return new(true, settings.AdvertisingEnabled
                ? "Advertising settings published. Live placements remain disabled unless the site adapter is explicitly enabled and all policy requirements are met."
                : "Advertising OFF switch published. The site remains ad-free.", configResult.Url);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) { return new(false, $"Could not publish advertising settings: {ex.Message}"); }
    }

    public async Task<GitHubPublishResult> ClearSharedJobCatalogAsync(
        GitHubPublishSettings settings, CancellationToken cancellationToken = default)
    {
        if (!settings.IsComplete)
            return new(false, "Complete the GitHub repository and token settings first.");

        try
        {
            var catalogPath = $"{WebRootPath}/data/jobs.json";
            var (_, sha) = await GetFileAsync(settings, catalogPath, cancellationToken);
            if (sha is null) return new(true, "The shared job snapshot is already cleared.");

            var body = new JsonObject
            {
                ["message"] = "Clear shared cached job snapshot",
                ["sha"] = sha,
                ["branch"] = settings.Branch
            };
            using var request = CreateRequest(HttpMethod.Delete, settings, ContentsUrl(settings, catalogPath));
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
            using var response = await _http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var text = await response.Content.ReadAsStringAsync(cancellationToken);
                var detail = "";
                try { detail = JsonNode.Parse(text)?["message"]?.GetValue<string>() ?? ""; } catch { }
                return new(false, $"GitHub returned {(int)response.StatusCode}: {detail}. Check that the token has Contents: read & write access.");
            }
            return new(true, "Removed the shared job snapshot from GitHub. The site will update after deployment completes; refresh the site afterward.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) { return new(false, $"Could not clear the shared job snapshot: {ex.Message}"); }
    }

    public async Task<GitHubPublishResult> PublishExamAsync(
        DeploymentSettings settings, string localFile, CancellationToken cancellationToken = default)
    {
        if (!settings.IsComplete)
            return new(false, "Enter owner, repository, branch, folder and token first.");
        if (!File.Exists(localFile))
            return new(false, "The exam file to publish was not found.");

        try
        {
            var read = new Reader().FromOefFile(localFile);
            if (!read.Success || read.Exam == null)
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

            var name = System.IO.Path.GetFileName(localFile);
            var folder = settings.Path.Trim().Trim('/');
            var remotePath = $"{folder}/{name}";
            var bytes = await File.ReadAllBytesAsync(localFile, cancellationToken);

            var upload = await PutFileAsync(settings, remotePath, bytes, $"Publish exam {name}", cancellationToken);
            if (!upload.Success) return upload;

            // Keep exams/index.json in sync so the web app lists the new exam.
            var manifest = await UpdateManifestAsync(settings, folder, name, read.Exam, cancellationToken);
            return manifest.Success
                ? new(true, $"Published {name} and updated the exam list in GitHub. The site updates after its deployment workflow completes.", upload.Url)
                : new GitHubPublishResult(true, $"PARTIAL PUBLISH: {name} is already in the repository, but {folder}/index.json was not updated. Do not retry blindly—the exam file may already be live in the repository. {manifest.Message}", upload.Url) { IsPartial = true };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            return new(false, $"Publish failed: {ex.Message}");
        }
    }

    /// <summary>Exam file names currently listed in exams/index.json (what candidates see on the website).</summary>
    public async Task<(bool Success, string Message, IReadOnlyList<string> Exams)> ListPublishedExamsAsync(
        GitHubPublishSettings settings, CancellationToken cancellationToken = default)
    {
        if (!settings.IsComplete)
            return (false, "Enter owner, repository, branch, folder and token first.", []);
        try
        {
            var folder = settings.Path.Trim().Trim('/');
            var (existing, _) = await GetFileAsync(settings, $"{folder}/index.json", cancellationToken);
            if (existing is null) return (true, "No exams are published yet.", []);
            var root = JsonNode.Parse(Encoding.UTF8.GetString(existing))?.AsObject();
            var names = (root?["exams"] as JsonArray)?
                .Select(ReadManifestFileName).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).ToList() ?? [];
            return (true, $"{names.Count} published exam(s).", names);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) { return (false, $"Could not read the published exam list: {ex.Message}", []); }
    }

    /// <summary>Copies a published exam to "&lt;name&gt;-copy.oef" in the repository and lists it.</summary>
    public async Task<GitHubPublishResult> DuplicatePublishedExamAsync(
        GitHubPublishSettings settings, string name, CancellationToken cancellationToken = default)
    {
        if (!settings.IsComplete) return new(false, "Enter owner, repository, branch, folder and token first.");
        try
        {
            var folder = settings.Path.Trim().Trim('/');
            var (bytes, _) = await GetFileAsync(settings, $"{folder}/{name}", cancellationToken);
            if (bytes is null) return new(false, $"{name} was not found in the repository.");

            var stem = System.IO.Path.GetFileNameWithoutExtension(name);
            var listed = (await ListPublishedExamsAsync(settings, cancellationToken)).Exams;
            var copyName = $"{stem}-copy.oef";
            for (var i = 2; listed.Contains(copyName, StringComparer.OrdinalIgnoreCase)
                            || (await GetFileAsync(settings, $"{folder}/{copyName}", cancellationToken)).Content is not null; i++)
                copyName = $"{stem}-copy{i}.oef";

            var upload = await PutFileAsync(settings, $"{folder}/{copyName}", bytes, $"Duplicate exam {name}", cancellationToken);
            if (!upload.Success) return upload;
            var manifest = await DuplicateManifestEntryAsync(settings, folder, name, copyName, cancellationToken);
            return manifest.Success
                ? new(true, $"Created {copyName} with the original provider and scheduling metadata. The site updates after its deployment workflow completes.", upload.Url)
                : new GitHubPublishResult(true, $"Created {copyName}, but it was not added to the public exam index: {manifest.Message}", upload.Url) { IsPartial = true };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) { return new(false, $"Duplicate failed: {ex.Message}"); }
    }

    /// <summary>Deletes a published exam file and removes it from exams/index.json. Website libraries drop it on their next visit.</summary>
    public async Task<GitHubPublishResult> RemovePublishedExamAsync(
        GitHubPublishSettings settings, string name, CancellationToken cancellationToken = default)
    {
        if (!settings.IsComplete) return new(false, "Enter owner, repository, branch, folder and token first.");
        try
        {
            var folder = settings.Path.Trim().Trim('/');
            // Update the list first so a failed file deletion never leaves a listed exam that cannot be downloaded.
            var path = $"{folder}/index.json";
            var (existing, _) = await GetFileAsync(settings, path, cancellationToken);
            if (existing is not null)
            {
                var root = JsonNode.Parse(Encoding.UTF8.GetString(existing))?.AsObject() ?? new JsonObject();
                var list = root["exams"] as JsonArray ?? new JsonArray();
                for (var i = list.Count - 1; i >= 0; i--)
                    if (string.Equals(ReadManifestFileName(list[i]), name, StringComparison.OrdinalIgnoreCase)) list.RemoveAt(i);
                root["exams"] = list;
                var put = await PutFileAsync(settings, path,
                    Encoding.UTF8.GetBytes(root.ToJsonString(new JsonSerializerOptions { WriteIndented = true })),
                    $"Unlist exam {name}", cancellationToken);
                if (!put.Success) return put;
            }

            var (_, sha) = await GetFileAsync(settings, $"{folder}/{name}", cancellationToken);
            if (sha is null) return new(true, $"{name} was removed from the exam list (the file was already gone).");
            var body = new JsonObject { ["message"] = $"Remove exam {name}", ["sha"] = sha, ["branch"] = settings.Branch };
            using var request = CreateRequest(HttpMethod.Delete, settings, ContentsUrl(settings, $"{folder}/{name}"));
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
            using var response = await _http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var text = await response.Content.ReadAsStringAsync(cancellationToken);
                var detail = "";
                try { detail = JsonNode.Parse(text)?["message"]?.GetValue<string>() ?? ""; } catch { }
                return new(false, $"{name} was unlisted, but GitHub refused to delete the file ({(int)response.StatusCode}: {detail}).");
            }
            return new(true, $"Removed {name}. Candidates lose it on their next visit after deployment completes.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) { return new(false, $"Remove failed: {ex.Message}"); }
    }

    private static string? ReadManifestFileName(JsonNode? item) =>
        item is JsonValue value && value.TryGetValue<string>(out var legacyName) ? legacyName :
        item is JsonObject obj ? (obj["fileName"]?.GetValue<string>() ?? obj["file"]?.GetValue<string>()) : null;

    private async Task<GitHubPublishResult> UpdateManifestAsync(
        DeploymentSettings settings, string folder, string name, OpenExamSuite.Shared.Exam exam, CancellationToken cancellationToken)
    {
        var path = $"{folder}/index.json";
        var (existing, _) = await GetFileAsync(settings, path, cancellationToken);
        var root = new JsonObject();
        if (existing is not null)
        {
            try
            {
                root = JsonNode.Parse(Encoding.UTF8.GetString(existing))?.AsObject()
                    ?? throw new JsonException("The exam index root must be a JSON object.");
            }
            catch (JsonException ex)
            {
                return new(false, $"The exam file was uploaded, but the existing exam index was not changed because it contains invalid JSON: {ex.Message}. Correct {path} in the repository, then publish the exam again to update the list.");
            }
        }
        var list = root["exams"] as JsonArray ?? new JsonArray();
        var existingEntry = list.FirstOrDefault(x =>
            string.Equals(x is JsonValue value && value.TryGetValue<string>(out var legacyName) ? legacyName :
                x is JsonObject obj ? (obj["fileName"]?.GetValue<string>() ?? obj["file"]?.GetValue<string>()) : null,
                name, StringComparison.OrdinalIgnoreCase));
        var properties = exam.Properties;
        var metadata = new JsonObject
        {
            ["fileName"] = name,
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
            var index = list.IndexOf(existingEntry);
            if (JsonNode.DeepEquals(existingEntry, metadata))
                return new(true, "Exam file and catalogue metadata are already up to date.");
            list[index] = metadata;
        }
        else list.Add(metadata);
        root["exams"] = list;
        var json = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        return await PutFileAsync(settings, path, Encoding.UTF8.GetBytes(json), $"List exam {name}", cancellationToken);
    }

    private async Task<GitHubPublishResult> DuplicateManifestEntryAsync(
        DeploymentSettings settings, string folder, string sourceName, string copyName, CancellationToken cancellationToken)
    {
        var path = $"{folder}/index.json";
        var (existing, _) = await GetFileAsync(settings, path, cancellationToken);
        if (existing is null)
            return new(false, "The exam index does not exist, so provider metadata cannot be copied safely.");
        JsonObject root;
        try
        {
            root = JsonNode.Parse(Encoding.UTF8.GetString(existing))?.AsObject()
                ?? throw new JsonException("The exam index root must be a JSON object.");
        }
        catch (JsonException ex)
        {
            return new(false, $"The existing exam index is invalid JSON: {ex.Message}");
        }
        var list = root["exams"] as JsonArray;
        if (list is null)
            return new(false, "The exam index has no exams collection.");
        var source = list.FirstOrDefault(item =>
            item is JsonObject obj && string.Equals(
                obj["fileName"]?.GetValue<string>() ?? obj["file"]?.GetValue<string>(),
                sourceName, StringComparison.OrdinalIgnoreCase));
        if (source is not JsonObject sourceMetadata)
            return new(false, "The source exam has no structured provider metadata. Add provider metadata to its index entry before duplicating it.");
        var duplicate = (JsonObject)sourceMetadata.DeepClone();
        duplicate["fileName"] = copyName;
        list.Add(duplicate);
        root["exams"] = list;
        return await PutFileAsync(settings, path,
            Encoding.UTF8.GetBytes(root.ToJsonString(new JsonSerializerOptions { WriteIndented = true })),
            $"List duplicated exam {copyName}", cancellationToken);
    }

    private async Task<GitHubPublishResult> DeleteFileIfExistsAsync(
        DeploymentSettings settings, string remotePath, string message, CancellationToken cancellationToken)
    {
        try
        {
            var (_, sha) = await GetFileAsync(settings, remotePath, cancellationToken);
            if (sha is null) return new(true, "Already absent.");

            var body = new JsonObject
            {
                ["message"] = message,
                ["sha"] = sha,
                ["branch"] = settings.Branch
            };
            using var request = CreateRequest(HttpMethod.Delete, settings, ContentsUrl(settings, remotePath));
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
            using var response = await _http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var text = await response.Content.ReadAsStringAsync(cancellationToken);
                var detail = "";
                try { detail = JsonNode.Parse(text)?["message"]?.GetValue<string>() ?? ""; } catch { }
                return new(false, $"GitHub returned {(int)response.StatusCode}: {detail}");
            }
            return new(true, "Deleted.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) { return new(false, ex.Message); }
    }

    private async Task<(byte[]? Content, string? Sha)> GetFileAsync(
        DeploymentSettings settings, string remotePath, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, settings, $"{ContentsUrl(settings, remotePath)}?ref={Uri.EscapeDataString(settings.Branch)}");
        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return (null, null);
        response.EnsureSuccessStatusCode();
        var node = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken))?.AsObject();
        var sha = node?["sha"]?.GetValue<string>();
        var encoded = node?["content"]?.GetValue<string>()?.Replace("\n", "");
        return (string.IsNullOrEmpty(encoded) ? null : Convert.FromBase64String(encoded), sha);
    }

    private async Task<GitHubPublishResult> PutFileAsync(
        DeploymentSettings settings, string remotePath, byte[] content, string message, CancellationToken cancellationToken)
    {
        var (existingBytes, sha) = await GetFileAsync(settings, remotePath, cancellationToken);
        if (existingBytes is not null && existingBytes.AsSpan().SequenceEqual(content))
            return new(true, "Already up to date.");
        var body = new JsonObject
        {
            ["message"] = message,
            ["content"] = Convert.ToBase64String(content),
            ["branch"] = settings.Branch
        };
        if (sha is not null) body["sha"] = sha;

        using var request = CreateRequest(HttpMethod.Put, settings, ContentsUrl(settings, remotePath));
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        HttpStatusCode statusCode;
        string text;
        try
        {
            using var response = await _http.SendAsync(request, cancellationToken);
            statusCode = response.StatusCode;
            text = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            return new(false, $"GitHub could not confirm whether '{remotePath}' was written: {ex.Message}. Check the target branch for this file before retrying; the server may have accepted the write before the connection was interrupted.");
        }
        if (statusCode is < HttpStatusCode.OK or >= HttpStatusCode.MultipleChoices)
        {
            var detail = "";
            try { detail = JsonNode.Parse(text)?["message"]?.GetValue<string>() ?? ""; } catch { }
            var hint = statusCode switch
            {
                HttpStatusCode.Unauthorized => " The token is invalid or expired.",
                HttpStatusCode.Forbidden or HttpStatusCode.NotFound => " Check the owner, repository, branch and that the token has Contents: read & write on this repository.",
                _ => ""
            };
            return new(false, $"GitHub returned {(int)statusCode}: {detail}.{hint}");
        }
        var url = JsonNode.Parse(text)?["content"]?["html_url"]?.GetValue<string>();
        return new(true, "Uploaded.", url);
    }

    private static string ContentsUrl(DeploymentSettings settings, string remotePath)
    {
        var encodedPath = string.Join('/', remotePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString));
        return $"{ApiRoot}/repos/{Uri.EscapeDataString(settings.Owner.Trim())}/{Uri.EscapeDataString(settings.Repo.Trim())}/contents/{encodedPath}";
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, DeploymentSettings settings, string url)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.Token.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("OpenExamSuite-Creator", "1.0"));
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        return request;
    }
}
