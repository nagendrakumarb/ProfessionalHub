namespace OmniFlow.MAF.Agents.Razor.Contracts;

/// <summary>Per-user model connection settings supplied by the consuming application.</summary>
public sealed class AgentConnectionSettings
{
    public bool Enabled { get; set; } = true;
    public string Mode { get; set; } = "local";
    public string Endpoint { get; set; } = "http://127.0.0.1:11434";
    public string Model { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>Allows a host app to load the signed-in user's saved assistant connection.</summary>
public interface IAgentConnectionSettingsProvider
{
    Task<AgentConnectionSettings?> LoadAsync(CancellationToken cancellationToken = default);
}
