using System.Net; using OpenExamSuite.Creator.Services;
namespace OpenExamSuite.Creator.Deployment.Tests;
public sealed class DeploymentProviderTests {
sealed class Handler:HttpMessageHandler{protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{}")});}
[Fact] public void Factory_SelectsAzureDevOpsWhenConfigured(){var factory=new DeploymentProviderFactory(new GitHubPublisher(new HttpClient(new Handler())),new AzureDevOpsPublisher(new HttpClient(new Handler())));Assert.Equal("AzureDevOps",factory.Create(new GitHubPublishSettings{DeploymentProvider="AzureDevOps"}).ProviderId);}
[Fact] public void Factory_UsesGitHubForLegacySettings(){var factory=new DeploymentProviderFactory(new GitHubPublisher(new HttpClient(new Handler())),new AzureDevOpsPublisher(new HttpClient(new Handler())));Assert.Equal("GitHub",factory.Create(new GitHubPublishSettings()).ProviderId);}
}