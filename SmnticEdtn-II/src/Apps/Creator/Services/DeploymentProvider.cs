namespace OpenExamSuite.Creator.Services;

/// <summary>Provider-neutral deployment configuration shared by repository adapters.</summary>
public class DeploymentSettings
{
    public string DeploymentProvider { get; set; } = "GitHub";
    public string AzureOrganization { get; set; } = "";
    public string AzureProject { get; set; } = "";
    public string AzureRepository { get; set; } = "";
    public bool HasSafeRepositoryFolder
    {
        get
        {
            var folder = Path?.Trim() ?? "";
            if (folder.Length == 0 || folder.StartsWith('/') || folder.StartsWith('\\')
                || folder.Contains('\\') || folder.Contains(':') || folder.Any(char.IsControl))
                return false;
            folder = folder.TrimEnd('/');
            var segments = folder.Split('/');
            return segments.Length > 0 && segments.All(segment =>
                !string.IsNullOrWhiteSpace(segment) && segment != "." && segment != "..");
        }
    }
    public bool IsAzureDevOpsComplete => !string.IsNullOrWhiteSpace(AzureOrganization)
        && !string.IsNullOrWhiteSpace(AzureProject) && !string.IsNullOrWhiteSpace(AzureRepository)
        && !string.IsNullOrWhiteSpace(Branch) && HasSafeRepositoryFolder && !string.IsNullOrWhiteSpace(Token);
    public bool IsDeploymentComplete => string.Equals(DeploymentProvider, "AzureDevOps", StringComparison.OrdinalIgnoreCase)
        ? IsAzureDevOpsComplete : IsComplete;
    public string Owner { get; set; } = "";
    public string Repo { get; set; } = "";
    public string Branch { get; set; } = "main";
    /// <summary>Repository-relative folder that the WebApp serves as /exams.</summary>
    public string Path { get; set; } = "SmnticEdtn-II/src/Apps/WebApp/wwwroot/exams";
    public string Token { get; set; } = "";
    public List<string> AllowedGitHubRepositories { get; set; } = [];
    public string GoogleClientId { get; set; } = "";
    public bool ShowCorrectionOptionsPanel { get; set; }
    public bool ShowJobMatchImprovementsPanel { get; set; }
    public bool AdvertisingEnabled { get; set; }
    public bool AdvertisingSiteApproved { get; set; }
    public bool AdvertisingVerificationMode { get; set; }
    public string AdvertisingProvider { get; set; } = "GoogleAdSense";
    public string AdvertisingPublisherId { get; set; } = "";
    public string AdvertisingDashboardSlot { get; set; } = "";
    public string AdvertisingLearningSlot { get; set; } = "";
    public string AdvertisingPracticeSlot { get; set; } = "";
    public bool IsComplete => !string.IsNullOrWhiteSpace(Owner) && !string.IsNullOrWhiteSpace(Repo)
        && !string.IsNullOrWhiteSpace(Branch) && HasSafeRepositoryFolder && !string.IsNullOrWhiteSpace(Token);
}

/// <summary>Compatibility name retained for existing Creator settings and website workflows.</summary>
public sealed class GitHubPublishSettings : DeploymentSettings { }

/// <summary>Provider-neutral result returned by a deployment adapter.</summary>
public record DeploymentResult(bool Success, string Message, string? Url = null)
{
    /// <summary>True when a remote operation made a change but did not complete every requested step.</summary>
    public bool IsPartial { get; init; }
}

/// <summary>Compatibility result retained by existing GitHub-specific website operations.</summary>
public sealed record GitHubPublishResult(bool Success, string Message, string? Url = null)
    : DeploymentResult(Success, Message, Url);

/// <summary>Provider-neutral request to publish an exam source file.</summary>
public sealed record ExamDeploymentRequest(string SourceFilePath);

/// <summary>Capabilities exposed by a deployment provider. UI and workflows must use these flags instead of assuming providers are interchangeable.</summary>
public sealed record DeploymentCapabilities(
    bool ExamPublishing,
    bool WebsiteSettings,
    bool AdvertisingSettings,
    bool PublishedExamManagement,
    bool SharedWebsiteData);

/// <summary>
/// AdSense live placements are not permitted in the interactive application shell.
/// Revisit only when separately eligible public editorial pages and consent controls exist.
/// </summary>
public static class AdvertisingPublicationPolicy
{
    public const string LivePlacementRestriction = "Live AdSense placements are disabled for the interactive ProfessionalHub application. Use only separately approved public editorial pages with the applicable consent controls.";
    public static bool CanPublishLivePlacements => false;
}

/// <summary>Common contract for supported exam deployment targets.</summary>
public interface IExamDeploymentProvider
{
    string ProviderId { get; }
    DeploymentCapabilities Capabilities { get; }
    Task<DeploymentResult> TestConnectionAsync(DeploymentSettings settings, CancellationToken cancellationToken = default);
    Task<DeploymentResult> PublishExamAsync(DeploymentSettings settings, ExamDeploymentRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Resolves the selected provider without changing existing provider-specific website workflows.</summary>
public sealed class DeploymentProviderFactory
{
    private readonly GitHubPublisher _github;
    private readonly AzureDevOpsPublisher _azureDevOps;

    public DeploymentProviderFactory(GitHubPublisher? github = null, AzureDevOpsPublisher? azureDevOps = null)
    {
        _github = github ?? new GitHubPublisher();
        _azureDevOps = azureDevOps ?? new AzureDevOpsPublisher();
    }

    public IExamDeploymentProvider Create(DeploymentSettings settings) =>
        string.Equals(settings.DeploymentProvider, "AzureDevOps", StringComparison.OrdinalIgnoreCase)
            ? _azureDevOps
            : _github;
}
