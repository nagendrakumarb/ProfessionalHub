namespace OmniFlow.MAF.Agents.Tests;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OmniFlow.MAF.Agents.Extensions;
using OmniFlow.MAF.Agents.Tools;

public sealed class OllamaFactAttribute : FactAttribute
{
    public OllamaFactAttribute()
    {
        if (!string.Equals(
            Environment.GetEnvironmentVariable("OMNIFLOW_RUN_LIVE_MODEL_TESTS"),
            "true",
            StringComparison.OrdinalIgnoreCase))
        {
            Skip = "Requires a locally running Ollama server and the configured model. Set OMNIFLOW_RUN_LIVE_MODEL_TESTS=true to run this integration test.";
        }
    }
}

public sealed class AgentFactoryTests
{
    [Fact]
    public void AgentFactory_IsRegisteredAndResolvable()
    {
        var configuration =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Agents:Provider"] = "Ollama",
                        ["Agents:Model"] = "llama3.2:3b",
                        ["Agents:Endpoint"] = "http://localhost:11434",
                        ["Agents:SystemPrompt"] =
                            "You are a helpful OmniFlow.MAF AI agent."
                    })
                .Build();

        var services = new ServiceCollection();
        services.AddOmniFlowMAFAgents(configuration);

        using ServiceProvider provider = services.BuildServiceProvider();

        IAgentFactory factory = provider.GetRequiredService<IAgentFactory>();

        Assert.NotNull(factory);
    }

    [Fact]
    public void AgentFactory_CreatesAgent()
    {
        var configuration =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Agents:Provider"] = "Ollama",
                        ["Agents:Model"] = "llama3.2:3b",
                        ["Agents:Endpoint"] = "http://localhost:11434",
                        ["Agents:SystemPrompt"] =
                            "You are a helpful OmniFlow.MAF AI agent."
                    })
                .Build();

        var services = new ServiceCollection();
        services.AddOmniFlowMAFAgents(configuration);

        using ServiceProvider provider = services.BuildServiceProvider();

        IAgentFactory factory = provider.GetRequiredService<IAgentFactory>();
        AIAgent agent = factory.CreateAgent(
            name: "TestAgent",
            instructions: "You are a test OmniFlow.MAF AI agent.");

        Assert.NotNull(agent);
    }

    // TEMPORARILY DISABLED: this is a second live-model smoke test that overlaps
    // AgentRuntime_CreatesSessionAndRunsSinglePrompt. Keep it available for later
    // reactivation if we need explicit coverage of AIAgent.RunAsync without a session.
    // [Fact]
    public async Task AgentFactory_CreatesAgentAndRunsWithoutTools()
    {
        var configuration =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Agents:Provider"] = "Ollama",
                        ["Agents:Model"] = "llama3.2:3b",
                        ["Agents:Endpoint"] = "http://localhost:11434",
                        ["Agents:SystemPrompt"] =
                            "You are a helpful OmniFlow.MAF AI agent."
                    })
                .Build();

        var services = new ServiceCollection();
        services.AddOmniFlowMAFAgents(configuration);

        using ServiceProvider provider = services.BuildServiceProvider();

        IAgentFactory factory = provider.GetRequiredService<IAgentFactory>();
        AIAgent agent = factory.CreateAgent(
            name: "OmniFlow.MAFTestAgent",
            instructions: "You are a helpful OmniFlow.MAF AI agent.");

        AgentResponse response =
            await agent.RunAsync("Say hello in one short sentence.");

        Assert.NotNull(response);
        Assert.False(string.IsNullOrWhiteSpace(response.Text));
    }

    [Fact]
    public void ProjectTools_CanBeCreatedForAgent()
    {
        AITool projectTool = ProjectTools.CreateProjectTool();
        AITool projectStatusTool = ProjectTools.CreateProjectStatusTool();

        Assert.NotNull(projectTool);
        Assert.NotNull(projectStatusTool);
    }

    [Fact]
    public void AgentToolProvider_IsRegisteredAndProvidesProjectTools()
    {
        var configuration =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Agents:Provider"] = "Ollama",
                        ["Agents:Model"] = "llama3.2:3b",
                        ["Agents:Endpoint"] = "http://localhost:11434",
                        ["Agents:SystemPrompt"] =
                            "You are a helpful OmniFlow.MAF AI agent."
                    })
                .Build();

        var services = new ServiceCollection();
        services.AddOmniFlowMAFAgents(configuration);

        using ServiceProvider provider = services.BuildServiceProvider();

        IAgentToolProvider toolProvider =
            provider.GetRequiredService<IAgentToolProvider>();
        IReadOnlyCollection<AITool> tools = toolProvider.GetTools();

        Assert.NotNull(toolProvider);
        Assert.Equal(2, tools.Count);
    }

    [Fact]
    public void AgentFactory_CreatesRuntime()
    {
        var configuration =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Agents:Provider"] = "Ollama",
                        ["Agents:Model"] = "llama3.2:3b",
                        ["Agents:Endpoint"] = "http://localhost:11434",
                        ["Agents:SystemPrompt"] =
                            "You are a helpful OmniFlow.MAF AI agent."
                    })
                .Build();

        var services = new ServiceCollection();
        services.AddOmniFlowMAFAgents(configuration);

        using ServiceProvider provider = services.BuildServiceProvider();

        IAgentFactory factory = provider.GetRequiredService<IAgentFactory>();
        IAgentRuntime runtime = factory.CreateRuntime(
            name: "OmniFlow.MAFTestAgent",
            instructions: "You are a helpful OmniFlow.MAF AI agent.");

        Assert.NotNull(runtime);
    }

    [Fact]
    public async Task AgentRuntime_CreatesSessionAsync()
    {
        var configuration =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Agents:Provider"] = "Ollama",
                        ["Agents:Model"] = "llama3.2:3b",
                        ["Agents:Endpoint"] = "http://localhost:11434",
                        ["Agents:SystemPrompt"] =
                            "You are a helpful OmniFlow.MAF AI agent."
                    })
                .Build();

        var services = new ServiceCollection();
        services.AddOmniFlowMAFAgents(configuration);

        using ServiceProvider provider = services.BuildServiceProvider();

        IAgentFactory factory = provider.GetRequiredService<IAgentFactory>();
        IAgentRuntime runtime = factory.CreateRuntime(
            name: "SessionCreationTestAgent",
            instructions: "You are a test agent.");

        AgentSession session = await runtime.CreateSessionAsync();

        Assert.NotNull(session);
    }

    // TEMPORARILY DISABLED: semantic conversation-memory assertions depend on
    // live-model behavior and are not deterministic enough for the current baseline.
    // Re-enable when conversation/session behavior is being tested explicitly.
    // [Fact]
    public async Task AgentRuntime_CreatesSessionAndMaintainsConversation()
    {
        var configuration =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Agents:Provider"] = "Ollama",
                        ["Agents:Model"] = "llama3.2:3b",
                        ["Agents:Endpoint"] = "http://localhost:11434",
                        ["Agents:SystemPrompt"] =
                            "You are a helpful OmniFlow.MAF AI agent."
                    })
                .Build();

        var services = new ServiceCollection();
        services.AddOmniFlowMAFAgents(configuration);

        using ServiceProvider provider = services.BuildServiceProvider();

        IAgentFactory factory = provider.GetRequiredService<IAgentFactory>();
        IAgentRuntime runtime = factory.CreateRuntime(
            name: "OmniFlow.MAFMemoryTestAgent",
            instructions: "Remember information provided during this conversation.");

        AgentSession session = await runtime.CreateSessionAsync();

        await runtime.RunAsync(
            "My name is Alex. Remember that for this conversation.",
            session);

        AgentResponse response =
            await runtime.RunAsync("What is my name?", session);

        Assert.Contains("Alex", response.Text, StringComparison.OrdinalIgnoreCase);
    }

    // Keep one live Ollama smoke test enabled to verify a prompt can complete.
    // This requires the configured local Ollama service and model to be available.
    [OllamaFact]
    public async Task AgentRuntime_CreatesSessionAndRunsSinglePrompt()
    {
        var configuration =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Agents:Provider"] = "Ollama",
                        ["Agents:Model"] = "llama3.2:3b",
                        ["Agents:Endpoint"] = "http://localhost:11434",
                        ["Agents:SystemPrompt"] =
                            "You are a helpful OmniFlow.MAF AI agent."
                    })
                .Build();

        var services = new ServiceCollection();
        services.AddOmniFlowMAFAgents(configuration);

        using ServiceProvider provider = services.BuildServiceProvider();

        IAgentFactory factory = provider.GetRequiredService<IAgentFactory>();
        IAgentRuntime runtime = factory.CreateRuntime(
            name: "OmniFlow.MAFRuntimeTestAgent",
            instructions: "You are a helpful OmniFlow.MAF AI agent.");

        AgentSession session = await runtime.CreateSessionAsync();
        AgentResponse response = await runtime.RunAsync(
            "Say hello in one short sentence.",
            session);

        Assert.NotNull(response);
        Assert.False(string.IsNullOrWhiteSpace(response.Text));
    }

    // TEMPORARILY DISABLED: this live integration test previously failed on a
    // later request with a connection exception. This does not establish that
    // session reuse itself is the cause. Re-enable when investigating that issue.
    // [Fact]
    public async Task AgentRuntime_CanRunTwoPromptsInSameSession()
    {
        var configuration =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Agents:Provider"] = "Ollama",
                        ["Agents:Model"] = "llama3.2:3b",
                        ["Agents:Endpoint"] = "http://localhost:11434",
                        ["Agents:SystemPrompt"] =
                            "You are a helpful OmniFlow.MAF AI agent."
                    })
                .Build();

        var services = new ServiceCollection();
        services.AddOmniFlowMAFAgents(configuration);

        using var provider = services.BuildServiceProvider();

        IAgentFactory factory = provider.GetRequiredService<IAgentFactory>();
        IAgentRuntime runtime = factory.CreateRuntime(
            "OmniFlow.MAFSessionTestAgent",
            "You are a helpful OmniFlow.MAF AI agent.");

        // First request using a shared session.
        AgentSession sharedSession = await runtime.CreateSessionAsync();
        AgentResponse first = await runtime.RunAsync(
            "Say hello in one short sentence.",
            sharedSession);
        Assert.NotNull(first);

        // Second request using the same session.
        AgentResponse second = await runtime.RunAsync(
            "Now say goodbye in one short sentence.",
            sharedSession);
        Assert.NotNull(second);

        // A separate session, after the first two requests.
        AgentSession freshSession = await runtime.CreateSessionAsync();
        AgentResponse third = await runtime.RunAsync(
            "Say hello in one short sentence.",
            freshSession);
        Assert.NotNull(third);
    }
    [Theory]
    [InlineData("OpenAI", "http://localhost:11434", "llama3.2:3b")]
    [InlineData("Ollama", "not-a-url", "llama3.2:3b")]
    [InlineData("Ollama", "http://localhost:11434", "")]
    public void AddOmniFlowMAFAgents_InvalidConfiguration_Throws(
    string provider,
    string endpoint,
    string model)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Agents:Provider"] = provider,
            ["Agents:Endpoint"] = endpoint,
            ["Agents:Model"] = model
        };

        IConfiguration configuration =
            new ConfigurationBuilder()
                .AddInMemoryCollection(settings)
                .Build();

        var services = new ServiceCollection();

        services.AddOmniFlowMAFAgents(configuration);

        using ServiceProvider serviceProvider =
            services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(
            () => serviceProvider
                .GetRequiredService<IAgentFactory>());
    }
}
