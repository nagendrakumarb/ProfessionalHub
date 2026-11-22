
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OllamaSharp;

namespace OmniFlow.MAF.Agents;

internal sealed class OllamaAgentFactory(
    IOptions<AgentOptions> configuredOptions) : IAgentFactory
{
    private readonly AgentOptions options = configuredOptions.Value;

    public AIAgent CreateAgent(
        string name,
        string instructions,
        IEnumerable<AITool>? tools = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(instructions);

        if (!string.Equals(
                options.Provider,
                "Ollama",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Unsupported agent provider: '{options.Provider}'.");
        }

        if (!Uri.TryCreate(
                options.Endpoint,
                UriKind.Absolute,
                out Uri? endpoint)
            || (endpoint.Scheme != Uri.UriSchemeHttp
                && endpoint.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                $"Invalid Ollama endpoint: '{options.Endpoint}'.");
        }

        if (string.IsNullOrWhiteSpace(options.Model))
        {
            throw new InvalidOperationException(
                "Agent model is not configured.");
        }

        IChatClient chatClient =
            new ChatClientBuilder(
                new OllamaApiClient(endpoint, options.Model))
            .UseFunctionInvocation()
            .Build();

        return chatClient.AsAIAgent(
            instructions: instructions,
            name: name,
            tools: tools?.ToList());
    }

    public IAgentRuntime CreateRuntime(
        string name,
        string instructions,
        IEnumerable<AITool>? tools = null)
    {
        AIAgent agent = CreateAgent(
            name,
            instructions,
            tools);

        return new AgentRuntime(agent);
    }
}
