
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
        IEnumerable<AITool>? tools = null) => CreateAgent(name, instructions, options, tools);

    private static AIAgent CreateAgent(
        string name,
        string instructions,
        AgentOptions connection,
        IEnumerable<AITool>? tools)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(instructions);

        if (!string.Equals(
                connection.Provider,
                "Ollama",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Unsupported agent provider: '{connection.Provider}'.");
        }

        if (!Uri.TryCreate(
                connection.Endpoint,
                UriKind.Absolute,
                out Uri? endpoint)
            || (endpoint.Scheme != Uri.UriSchemeHttp
                && endpoint.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                $"Invalid model endpoint: '{connection.Endpoint}'.");
        }

        if (string.IsNullOrWhiteSpace(connection.Model))
        {
            throw new InvalidOperationException(
                "Agent model is not configured.");
        }

        var httpClient = new HttpClient { BaseAddress = EnsureTrailingSlash(endpoint) };
        if (!string.IsNullOrWhiteSpace(connection.ApiKey))
            httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", connection.ApiKey.Trim());

        IChatClient chatClient =
            new ChatClientBuilder(
                new OllamaApiClient(httpClient, connection.Model))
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

    public IAgentRuntime CreateRuntime(
        string name,
        string instructions,
        AgentOptions connection,
        IEnumerable<AITool>? tools = null)
    {
        ArgumentNullException.ThrowIfNull(connection);
        AIAgent agent = CreateAgent(name, instructions, connection, tools);
        return new AgentRuntime(agent);
    }

    private static Uri EnsureTrailingSlash(Uri endpoint) =>
        endpoint.AbsoluteUri.EndsWith('/', StringComparison.Ordinal) ? endpoint : new Uri(endpoint.AbsoluteUri + "/");
}
