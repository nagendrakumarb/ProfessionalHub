using Microsoft.Agents.AI;
using OmniFlow.MAF.Agents;
using System.Text.Json;

internal sealed class AgentRuntime(
    AIAgent agent) : IAgentRuntime
{
    public async Task<AgentSession> CreateSessionAsync(
    CancellationToken cancellationToken = default)    {
       
        cancellationToken.ThrowIfCancellationRequested();

        return await agent.CreateSessionAsync()
            .ConfigureAwait(false);
    }

    public async Task<AgentResponse> RunAsync(
        string prompt,
        AgentSession session,
        CancellationToken cancellationToken = default)
    {
        return await agent.RunAsync(
            prompt,
            session,
            cancellationToken: cancellationToken);
    }

    public async IAsyncEnumerable<AgentResponseUpdate>
        RunStreamingAsync(
            string prompt,
            AgentSession session,
            [System.Runtime.CompilerServices.EnumeratorCancellation]
            CancellationToken cancellationToken = default)
    {
        await foreach (
            AgentResponseUpdate update in
            agent.RunStreamingAsync(
                prompt,
                session,
                cancellationToken: cancellationToken))
        {
            yield return update;
        }
    }

    public async Task<AgentResponse<T>> RunAsync<T>(
        string prompt,
        AgentSession session,
        CancellationToken cancellationToken = default)
    {
        return await agent.RunAsync<T>(
            prompt,
            session,
            cancellationToken: cancellationToken);
    }

    public async Task<JsonElement> SerializeSessionAsync(
    AgentSession session,
    CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        cancellationToken.ThrowIfCancellationRequested();

        return await agent.SerializeSessionAsync(session)
            .ConfigureAwait(false);
    }

    public async Task<AgentSession> DeserializeSessionAsync(
        JsonElement serializedSession,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return await agent.DeserializeSessionAsync(serializedSession)
            .ConfigureAwait(false);
    }
}