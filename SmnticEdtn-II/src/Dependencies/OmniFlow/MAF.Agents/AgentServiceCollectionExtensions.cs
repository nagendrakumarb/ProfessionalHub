
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace OmniFlow.MAF.Agents.Extensions;

public static class AgentServiceCollectionExtensions
{
    public static IServiceCollection AddOmniFlowMAFAgents(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services
            .AddOptions<AgentOptions>()
            .Bind(configuration.GetSection("Agents"))
            .Validate(
                options => string.Equals(
                    options.Provider,
                    "Ollama",
                    StringComparison.OrdinalIgnoreCase),
                "Only the Ollama provider is currently supported.")
            .Validate(
                options => Uri.TryCreate(
                    options.Endpoint,
                    UriKind.Absolute,
                    out Uri? endpoint)
                    && (endpoint.Scheme == Uri.UriSchemeHttp
                        || endpoint.Scheme == Uri.UriSchemeHttps),
                "Agents:Endpoint must be an absolute HTTP or HTTPS URL.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Model),
                "Agents:Model must not be empty.");

        services.AddSingleton<IAgentFactory, OllamaAgentFactory>();
        services.AddSingleton<IAgentToolProvider, ProjectToolProvider>();
        services.AddSingleton<IAgentSessionStore, InMemoryAgentSessionStore>();
        services.AddSingleton<AgentSessionService>();
        return services;
    }
}
