using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OmniFlow.MAF.Agents.Razor.Contracts;

namespace OmniFlow.MAF.Agents.Razor.Extensions;

public static class AgentChatServiceCollectionExtensions
{
    /// <summary>Registers safe default attachment handling. Consumers can replace it with domain readers.</summary>
    public static IServiceCollection AddOmniFlowAgentChat(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddScoped<IAgentAttachmentProcessor, BasicAgentAttachmentProcessor>();
        services.TryAddScoped<IAgentConnectionSettingsProvider, ConfiguredAgentConnectionSettingsProvider>();
        return services;
    }
}
