using System.Collections.Concurrent;
using System.Text.Json;

namespace OmniFlow.MAF.Agents;

public sealed class InMemoryAgentSessionStore : IAgentSessionStore
{
    private readonly ConcurrentDictionary<string, JsonElement> sessions = new();

    public Task SaveAsync(
        string sessionId,
        JsonElement serializedSession,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        cancellationToken.ThrowIfCancellationRequested();

        sessions[sessionId] = serializedSession.Clone();

        return Task.CompletedTask;
    }

    public Task<JsonElement?> LoadAsync(
        string sessionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        cancellationToken.ThrowIfCancellationRequested();

        JsonElement? session = sessions.TryGetValue(
            sessionId,
            out JsonElement saved)
                ? saved.Clone()
                : null;

        return Task.FromResult(session);
    }

    public Task DeleteAsync(
        string sessionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        cancellationToken.ThrowIfCancellationRequested();

        sessions.TryRemove(sessionId, out _);

        return Task.CompletedTask;
    }
}
