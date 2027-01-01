using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OmniFlow.MAF.Agents;
using System.Text.Json;

internal sealed class AgentRuntime(AIAgent agent) : IAgentRuntime
{
    public Task<AgentSession> CreateSessionAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return agent.CreateSessionAsync().AsTask();
    }

    public Task<AgentResponse> RunAsync(string prompt, AgentSession session, CancellationToken cancellationToken = default) =>
        agent.RunAsync(prompt, session, cancellationToken: cancellationToken);

    public Task<AgentResponse> RunAsync(ChatMessage message, AgentSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        return agent.RunAsync(message, session, cancellationToken: cancellationToken);
    }

    public async IAsyncEnumerable<AgentResponseUpdate> RunStreamingAsync(
        string prompt,
        AgentSession session,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (AgentResponseUpdate update in agent.RunStreamingAsync(prompt, session, cancellationToken: cancellationToken))
            yield return update;
    }

    public async IAsyncEnumerable<AgentResponseUpdate> RunStreamingAsync(
        ChatMessage message,
        AgentSession session,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        await foreach (AgentResponseUpdate update in agent.RunStreamingAsync(message, session, cancellationToken: cancellationToken))
            yield return update;
    }

    public Task<AgentResponse<T>> RunAsync<T>(string prompt, AgentSession session, CancellationToken cancellationToken = default) =>
        agent.RunAsync<T>(prompt, session, cancellationToken: cancellationToken);

    public Task<AgentResponse<T>> RunAsync<T>(ChatMessage message, AgentSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        return agent.RunAsync<T>(message, session, cancellationToken: cancellationToken);
    }

    public async Task<JsonElement> SerializeSessionAsync(AgentSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        cancellationToken.ThrowIfCancellationRequested();
        return await agent.SerializeSessionAsync(session).ConfigureAwait(false);
    }

    public Task<AgentSession> DeserializeSessionAsync(JsonElement serializedSession, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return agent.DeserializeSessionAsync(serializedSession).AsTask();
    }
}
