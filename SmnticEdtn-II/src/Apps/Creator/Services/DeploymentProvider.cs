namespace OpenExamSuite.Creator.Services;

/// <summary>Common contract for Creator's supported exam deployment targets.</summary>
public interface IExamDeploymentProvider
{
    string ProviderId { get; }
    Task<GitHubPublishResult> TestConnectionAsync(GitHubPublishSettings settings, CancellationToken cancellationToken = default);
    Task<GitHubPublishResult> PublishExamAsync(GitHubPublishSettings settings, string localFile, CancellationToken cancellationToken = default);
}

/// <summary>Resolves the selected provider without changing the existing GitHub publishing workflows.</summary>
public sealed class DeploymentProviderFactory
{
    private readonly GitHubPublisher _github;
    private readonly AzureDevOpsPublisher _azureDevOps;

    public DeploymentProviderFactory(GitHubPublisher? github = null, AzureDevOpsPublisher? azureDevOps = null)
    {
        _github = github ?? new GitHubPublisher();
        _azureDevOps = azureDevOps ?? new AzureDevOpsPublisher();
    }

    public IExamDeploymentProvider Create(GitHubPublishSettings settings) =>
        string.Equals(settings.DeploymentProvider, "AzureDevOps", StringComparison.OrdinalIgnoreCase)
            ? _azureDevOps
            : _github;
}
