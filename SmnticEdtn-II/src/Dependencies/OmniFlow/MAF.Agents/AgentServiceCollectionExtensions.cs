
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OmniFlow.MAF.Agents.Embeddings;
using OmniFlow.MAF.Agents.ExamAuthoring;
using OmniFlow.MAF.Agents.Retrieval;
using OllamaSharp;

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
                "Agents:Model must not be empty.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.EmbeddingModel),
                "Agents:EmbeddingModel must not be empty.");

        services.AddSingleton<IAgentFactory, OllamaAgentFactory>();
        services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(serviceProvider =>
        {
            AgentOptions options = serviceProvider
                .GetRequiredService<IOptions<AgentOptions>>()
                .Value;

            return new OllamaApiClient(new Uri(options.Endpoint), options.EmbeddingModel);
        });
        services.AddSingleton<ITextEmbeddingService, OllamaTextEmbeddingService>();
        services.AddSingleton<IEmbeddingIndex, InMemoryEmbeddingIndex>();
        services.AddSingleton<IRetrievalService, EmbeddingRetrievalService>();
        services.AddSingleton<RagPromptBuilder>();
        services.AddSingleton<IRagAnswerService, RagAnswerService>();
        services.AddSingleton<IExamQuestionAuthoringService, ExamQuestionAuthoringService>();
        services.AddSingleton<IAgentToolProvider, ProjectToolProvider>();
        services.AddSingleton<IAgentSessionStore, InMemoryAgentSessionStore>();
        services.AddSingleton<AgentSessionService>();
        return services;
    }
}
