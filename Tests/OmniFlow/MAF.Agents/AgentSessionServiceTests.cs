
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OmniFlow.MAF.Agents.Extensions;
using OmniFlow.MAF.Agents;
using Xunit;

namespace OmniFlow.MAF.Agents.Tests;

public sealed class AgentSessionServiceTests
{
    [Fact]
    public async Task SaveAsync_ValidSession_StoresSerializedSession()
    {
        var (service, runtime, store) = CreateTestContext();
        AgentSession session = await runtime.CreateSessionAsync();

        await service.SaveAsync("session-1", session);

        JsonElement? saved = await store.LoadAsync("session-1");

        Assert.True(saved.HasValue);
    }

    [Fact]
    public async Task RestoreAsync_MissingSession_ReturnsNull()
    {
        var (service, _, _) = CreateTestContext();

        AgentSession? result = await service.RestoreAsync("missing-session");

        Assert.Null(result);
    }

    [Fact]
    public async Task DeleteAsync_ExistingSession_RemovesStoredSession()
    {
        var (service, runtime, store) = CreateTestContext();
        AgentSession session = await runtime.CreateSessionAsync();

        await service.SaveAsync("session-1", session);
        await service.DeleteAsync("session-1");

        Assert.Null(await store.LoadAsync("session-1"));
    }

    [Fact]
    public async Task SaveAsync_EmptySessionId_ThrowsArgumentException()
    {
        var (service, runtime, _) = CreateTestContext();
        AgentSession session = await runtime.CreateSessionAsync();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SaveAsync(" ", session));
    }

    [Fact]
    public async Task SaveAsync_NullSession_ThrowsArgumentNullException()
    {
        var (service, _, _) = CreateTestContext();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => service.SaveAsync("session-1", null!));
    }

    [Fact]
    public async Task RestoreAsync_EmptySessionId_ThrowsArgumentException()
    {
        var (service, _, _) = CreateTestContext();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.RestoreAsync(""));
    }

    [Fact]
    public async Task DeleteAsync_EmptySessionId_ThrowsArgumentException()
    {
        var (service, _, _) = CreateTestContext();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.DeleteAsync(""));
    }

    [Fact]
    public async Task SaveAsync_CancelledToken_ThrowsOperationCanceledException()
    {
        var (service, runtime, _) = CreateTestContext();
        AgentSession session = await runtime.CreateSessionAsync();

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.SaveAsync("session-1", session, cts.Token));
    }

    [Fact]
    public async Task RestoreAsync_CancelledToken_ThrowsOperationCanceledException()
    {
        var (service, _, _) = CreateTestContext();

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.RestoreAsync("session-1", cts.Token));
    }

    [Fact]
    public async Task DeleteAsync_CancelledToken_ThrowsOperationCanceledException()
    {
        var (service, _, _) = CreateTestContext();

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.DeleteAsync("session-1", cts.Token));
    }

    private static (
        AgentSessionService Service,
        IAgentRuntime Runtime,
        InMemoryAgentSessionStore Store)
        CreateTestContext()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Agents:Provider"] = "Ollama",
                ["Agents:Model"] = "llama3.2:3b",
                ["Agents:Endpoint"] = "http://localhost:11434",
                ["Agents:SystemPrompt"] = "You are a test OmniFlow.MAF AI agent."
            })
            .Build();

        var services = new ServiceCollection();
        services.AddOmniFlowMAFAgents(configuration);
        using var provider = services.BuildServiceProvider();

        var factory = provider.GetRequiredService<IAgentFactory>();
        IAgentRuntime runtime = factory.CreateRuntime(
            "AgentSessionServiceTests",
            "You are a deterministic session serialization test agent.");

        var store = new InMemoryAgentSessionStore();
        var service = new AgentSessionService(runtime, store);
        return (service, runtime, store);
    }
}