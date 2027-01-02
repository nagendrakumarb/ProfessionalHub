using Microsoft.Extensions.Options;
using OmniFlow.MAF.Agents;

namespace OmniFlow.MAF.Agents.Razor.Contracts;

internal sealed class ConfiguredAgentConnectionSettingsProvider(IOptions<AgentOptions> options) : IAgentConnectionSettingsProvider
{
    public Task<AgentConnectionSettings?> LoadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        AgentOptions value = options.Value;
        if (string.IsNullOrWhiteSpace(value.Model) || string.IsNullOrWhiteSpace(value.Endpoint))
            return Task.FromResult<AgentConnectionSettings?>(null);
        return Task.FromResult<AgentConnectionSettings?>(new AgentConnectionSettings
        {
            Mode = "local",
            Endpoint = value.Endpoint,
            Model = value.Model
        });
    }
}
