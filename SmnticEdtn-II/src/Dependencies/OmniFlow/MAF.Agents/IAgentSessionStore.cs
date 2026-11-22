using System.Text.Json;

namespace OmniFlow.MAF.Agents;

public interface IAgentSessionStore
{
    Task SaveAsync(
        string sessionId,
        JsonElement serializedSession,
        CancellationToken cancellationToken = default);

    Task<JsonElement?> LoadAsync(
        string sessionId,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string sessionId,
        CancellationToken cancellationToken = default);
}
