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


    [Fact]
    public async Task GitHubConnection_RequiresConfirmedPushPermission()
    {
        var handler = new StubHandler(request =>
        {
            var body = request.RequestUri!.AbsolutePath.EndsWith("/git/ref/heads/main", StringComparison.Ordinal)
                ? "{}"
                : """{"html_url":"https://github.com/owner/repository","permissions":{"push":false}}""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        });
        var publisher = new GitHubPublisher(new HttpClient(handler));
        var settings = new DeploymentSettings
        {
            Owner = "owner",
            Repo = "repository",
            Branch = "main",
            Path = "exams",
            Token = "read-only-token"
        };

        var result = await publisher.TestConnectionAsync(settings);

        Assert.False(result.Success);
        Assert.Contains("does not have confirmed push permission", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GitHubConnection_ConfirmsRepositoryPushPermissionAndBranch()
    {
        var calls = 0;
        var handler = new StubHandler(request =>
        {
            calls++;
            var body = request.RequestUri!.AbsolutePath.EndsWith("/git/ref/heads/main", StringComparison.Ordinal)
                ? "{}"
                : """{"html_url":"https://github.com/owner/repository","permissions":{"push":true}}""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        });
        var publisher = new GitHubPublisher(new HttpClient(handler));
        var settings = new DeploymentSettings
        {
            Owner = "owner",
            Repo = "repository",
            Branch = "main",
            Path = "exams",
            Token = "write-token"
        };

        var result = await publisher.TestConnectionAsync(settings);

        Assert.True(result.Success, result.Message);
        Assert.Equal(2, calls);
        Assert.Equal("https://github.com/owner/repository", result.Url);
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

    [Fact]
    public void DeploymentHistory_StoresRecentActionsWithoutCredentials()
    {
        var file = Path.Combine(Path.GetTempPath(), $"deployment-history-{Guid.NewGuid():N}.json");
        try
        {
            var store = new DeploymentHistoryStore(file);
            var settings = new DeploymentSettings
            {
                DeploymentProvider = "GitHub",
                Owner = "owner",
                Repo = "repository",
                Branch = "release",
                Token = "do-not-store-this-token"
            };

            store.Record(settings, "Publish exam", true, "Published successfully", "https://github.com/owner/repository");

            var persisted = File.ReadAllText(file);
            var entries = store.Load();

            Assert.DoesNotContain("do-not-store-this-token", persisted, StringComparison.Ordinal);
            Assert.Single(entries);
            Assert.Equal("GitHub", entries[0].Provider);
            Assert.Equal("owner/repository", entries[0].Target);
            Assert.Equal("release", entries[0].Branch);
            Assert.Equal("Publish exam", entries[0].Action);
            Assert.True(entries[0].Success);
            Assert.Equal("https://github.com/owner/repository", entries[0].Url);
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }

    [Fact]
    public void DeploymentHistory_KeepsOnlyTheLatestOneHundredEntries()
    {
        var file = Path.Combine(Path.GetTempPath(), $"deployment-history-{Guid.NewGuid():N}.json");
        try
        {
            var store = new DeploymentHistoryStore(file);
            var settings = new DeploymentSettings { Owner = "owner", Repo = "repository", Branch = "main" };

            for (var index = 0; index < 105; index++)
                store.Record(settings, $"Action {index}", true, "Completed");

            var entries = store.Load();

            Assert.Equal(100, entries.Count);
            Assert.Equal("Action 104", entries[0].Action);
            Assert.Equal("Action 5", entries[^1].Action);
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }

    [Fact]
    public void DeploymentHistory_RedactsBearerAndNamedCredentialsAndRemovesUrlQuery()
    {
        var file = Path.Combine(Path.GetTempPath(), $"deployment-history-{Guid.NewGuid():N}.json");
        try
        {
            var store = new DeploymentHistoryStore(file);
            var settings = new DeploymentSettings { Owner = "owner", Repo = "repository", Branch = "main" };

            store.Record(settings, "Publish", false,
                "Request failed: Bearer ghp_sensitivevalue token=another-secret password:third-secret",
                "https://github.com/owner/repository/actions?access_token=private#details");

            var persisted = File.ReadAllText(file);
            var entry = Assert.Single(store.Load());
            Assert.DoesNotContain("ghp_sensitivevalue", persisted, StringComparison.Ordinal);
            Assert.DoesNotContain("_sensitivevalue", persisted, StringComparison.Ordinal);
            Assert.DoesNotContain("another-secret", persisted, StringComparison.Ordinal);
            Assert.DoesNotContain("third-secret", persisted, StringComparison.Ordinal);
            Assert.DoesNotContain("access_token", persisted, StringComparison.Ordinal);
            Assert.Contains("Bearer [redacted]", entry.Message, StringComparison.Ordinal);
            Assert.Contains("token=[redacted]", entry.Message, StringComparison.Ordinal);
            Assert.Contains("password=[redacted]", entry.Message, StringComparison.Ordinal);
            Assert.Equal("https://github.com/owner/repository/actions", entry.Url);
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }


    [Fact]
    public void DeploymentHistory_PreservesPartialOutcomeSeparatelyFromSuccess()
    {
        var file = Path.Combine(Path.GetTempPath(), $"deployment-history-{Guid.NewGuid():N}.json");
        try
        {
            var store = new DeploymentHistoryStore(file);
            store.Record(new DeploymentSettings { Owner = "owner", Repo = "repository" },
                "Publish exam", true, "Exam file saved but manifest update failed.", partial: true);

            var entry = Assert.Single(store.Load());
            Assert.True(entry.Success);
            Assert.True(entry.Partial);
            Assert.Contains("PARTIAL", entry.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }

    [Fact]
    public void DeploymentHistory_SupportsAFileNameWithoutAParentDirectory()
    {
        var file = $"deployment-history-{Guid.NewGuid():N}.json";
        try
        {
            var store = new DeploymentHistoryStore(file);
            store.Record(new DeploymentSettings { Owner = "owner", Repo = "repository" },
                "Publish", true, "Completed");

            Assert.Single(store.Load());
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
