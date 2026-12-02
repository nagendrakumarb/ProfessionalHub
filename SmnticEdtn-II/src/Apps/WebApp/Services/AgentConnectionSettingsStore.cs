using Microsoft.AspNetCore.Components.Authorization;
using OmniFlow.MAF.Agents.Razor.Contracts;

namespace ProfessionalHub.Services;

public sealed class AgentConnectionSettingsStore(
    SessionYamlStore yamlStore,
    AuthenticationStateProvider authenticationState) : IAgentConnectionSettingsProvider
{
    public async Task<AgentConnectionSettings?> LoadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = (await authenticationState.GetAuthenticationStateAsync()).User;
        if (user.Identity?.IsAuthenticated != true) return null;
        var source = await yamlStore.StatusAsync();
        if (!source.Mapped || !source.PermissionGranted) return null;
        var storageConfiguration = await yamlStore.ReadAsync<UserStorageConfiguration>("storage-config.yaml");
        if (storageConfiguration?.Features.TryGetValue("AI assistant connection", out bool enabled) == true && !enabled) return null;
        var settings = await yamlStore.ReadAsync<AgentConnectionSettings>("agent-settings.yaml");
        if (settings is null || !settings.Enabled) return settings;
        if (string.IsNullOrWhiteSpace(settings.Model)
            || !Uri.TryCreate(settings.Endpoint, UriKind.Absolute, out var endpoint)
            || (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
            return null;
        if (settings.Mode.Equals("cloud", StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(settings.ApiKey))
            return null;
        return settings;
    }

    public async Task SaveAsync(AgentConnectionSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var user = (await authenticationState.GetAuthenticationStateAsync()).User;
        if (user.Identity?.IsAuthenticated != true)
            throw new InvalidOperationException("Sign in before saving your AI assistant connection.");
        var source = await yamlStore.StatusAsync();
        if (!source.Mapped || !source.PermissionGranted)
            throw new InvalidOperationException("Connect a Data Source before saving your AI assistant connection.");
        var storageConfiguration = await yamlStore.ReadAsync<UserStorageConfiguration>("storage-config.yaml");
        if (storageConfiguration?.Features.TryGetValue("AI assistant connection", out bool enabled) == true && !enabled)
            throw new InvalidOperationException("Enable AI assistant connection in Data Source Settings before saving it.");
        await yamlStore.WriteAsync("agent-settings.yaml", settings);
    }
}
