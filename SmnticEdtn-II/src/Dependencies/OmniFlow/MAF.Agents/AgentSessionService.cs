using Microsoft.Agents.AI;
using System.Text.Json;

namespace OmniFlow.MAF.Agents;

public sealed class AgentSessionService(
    IAgentRuntime runtime,
    IAgentSessionStore store)
{
    public async Task SaveAsync(
        string sessionId,
        AgentSession session,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentNullException.ThrowIfNull(session);

        cancellationToken.ThrowIfCancellationRequested();

        JsonElement serialized =
            await runtime.SerializeSessionAsync(
                session,
                cancellationToken);

        await store.SaveAsync(
            sessionId,
            serialized,
            cancellationToken);
    }

    public async Task<AgentSession?> RestoreAsync(
        string sessionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        cancellationToken.ThrowIfCancellationRequested();

        JsonElement? serialized = await store.LoadAsync(
            sessionId,
            cancellationToken);

        if (!serialized.HasValue)
        {
            return null;
        }

        return await runtime.DeserializeSessionAsync(
            serialized.Value,
            cancellationToken);
    }

    public Task DeleteAsync(
        string sessionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        cancellationToken.ThrowIfCancellationRequested();

        return store.DeleteAsync(sessionId, cancellationToken);
    }
}