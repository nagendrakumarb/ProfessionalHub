using Xunit;
using System.Net;
using System.Text;
using OpenExamSuite.Creator.Services;

namespace OpenExamSuite.App.Headless.Tests;

public sealed class DeploymentProviderTests
{
    [Fact]
    public void Factory_SelectsAzureDevOpsWhenConfigured()
    {
        var factory = new DeploymentProviderFactory(
            new GitHubPublisher(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)))),
            new AzureDevOpsPublisher(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)))));

        var provider = factory.Create(new GitHubPublishSettings { DeploymentProvider = "AzureDevOps" });

        Assert.Equal("AzureDevOps", provider.ProviderId);
    }

    [Fact]
    public void Factory_DefaultsToGitHubForLegacySettings()
    {
        var factory = new DeploymentProviderFactory(
            new GitHubPublisher(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)))),
            new AzureDevOpsPublisher(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)))));

        var provider = factory.Create(new GitHubPublishSettings());

        Assert.Equal("GitHub", provider.ProviderId);
    }

    [Fact]
    public async Task AzureDevOpsConnection_ChecksRepositoryAndBranchAndUsesPatBasicAuth()
    {
        var calls = 0;
        var handler = new StubHandler(request =>
        {
            calls++;
            Assert.Equal("Basic", request.Headers.Authorization?.Scheme);
            Assert.Equal(Convert.ToBase64String(Encoding.UTF8.GetBytes(":test-pat")), request.Headers.Authorization?.Parameter);

            var body = calls == 1
                ? """{"name":"ExamRepository"}"""
                : """{"value":[{"name":"refs/heads/main","objectId":"0123456789012345678901234567890123456789"}]}""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        });
        IExamDeploymentProvider publisher = new AzureDevOpsPublisher(new HttpClient(handler));
        DeploymentSettings settings = new DeploymentSettings
        {
            DeploymentProvider = "AzureDevOps",
            AzureOrganization = "contoso",
            AzureProject = "Exams",
            AzureRepository = "ExamRepository",
            Branch = "main",
            Path = "exams",
            Token = "test-pat"
        };

        var result = await publisher.TestConnectionAsync(settings);

        Assert.True(result.Success, result.Message);
        Assert.Equal(2, calls);
        Assert.Contains("Code (Read & write)", result.Message);
    }

    [Fact]
    public async Task AzureDevOpsConnection_RejectsMissingBranch()
    {
        var handler = new StubHandler(request =>
        {
            var body = request.RequestUri!.AbsolutePath.EndsWith("/refs", StringComparison.Ordinal)
                ? """{"value":[]}"""
                : """{"name":"ExamRepository"}""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        });
        IExamDeploymentProvider publisher = new AzureDevOpsPublisher(new HttpClient(handler));
        DeploymentSettings settings = new DeploymentSettings
        {
            DeploymentProvider = "AzureDevOps",
            AzureOrganization = "contoso",
            AzureProject = "Exams",
            AzureRepository = "ExamRepository",
            Branch = "missing",
            Path = "exams",
            Token = "test-pat"
        };

        var result = await publisher.TestConnectionAsync(settings);

        Assert.False(result.Success);
        Assert.Contains("was not found", result.Message);
    }


    [Theory]
    [InlineData("../outside")]
    [InlineData("exams/../../outside")]
    [InlineData("/absolute")]
    [InlineData(@"\rooted")]
    [InlineData(@"exams\nested")]
    [InlineData(@"C:\exams")]
    [InlineData("exams//nested")]
    [InlineData("exams/./nested")]
    [InlineData("exams/../nested")]
    public void DeploymentSettings_RejectsUnsafeRepositoryFolders(string folder)
    {
        var settings = new DeploymentSettings { Path = folder };

        Assert.False(settings.HasSafeRepositoryFolder);
        Assert.False(settings.IsComplete);
    }

    [Theory]
    [InlineData("exams")]
    [InlineData("website/exams")]
    [InlineData("SmnticEdtn-II/src/Apps/WebApp/wwwroot/exams/")]
    public void DeploymentSettings_AllowsSafeRepositoryRelativeFolders(string folder)
    {
        var settings = new DeploymentSettings
        {
            Owner = "owner",
            Repo = "repository",
            Branch = "main",
            Path = folder,
            Token = "token"
        };

        Assert.True(settings.HasSafeRepositoryFolder);
        Assert.True(settings.IsComplete);
    }

    [Fact]
    public void ProviderCapabilities_ReflectActualProviderSupport()
    {
        var github = new GitHubPublisher(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))));
        var azure = new AzureDevOpsPublisher(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))));

        Assert.Equal(new DeploymentCapabilities(true, true, true, true, true), github.Capabilities);
        Assert.Equal(new DeploymentCapabilities(true, false, false, false, false), azure.Capabilities);
    }

    [Fact]
    public void AdvertisingPolicy_BlocksLivePlacementsUntilEditorialInventoryIsApproved()
    {
        Assert.False(AdvertisingPublicationPolicy.CanPublishLivePlacements);
        Assert.Contains("public editorial pages", AdvertisingPublicationPolicy.LivePlacementRestriction, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("consent controls", AdvertisingPublicationPolicy.LivePlacementRestriction, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
