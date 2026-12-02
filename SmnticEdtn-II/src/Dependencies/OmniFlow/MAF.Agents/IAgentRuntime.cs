namespace OmniFlow.MAF.Agents
{
    using Microsoft.Agents.AI;
    using Microsoft.Extensions.AI;
    using System.Text.Json;

    public interface IAgentRuntime
    {
        Task<AgentSession> CreateSessionAsync(
      CancellationToken cancellationToken = default);

        Task<AgentResponse> RunAsync(
            string prompt,
            AgentSession session,
            CancellationToken cancellationToken = default);

        Task<AgentResponse> RunAsync(
            ChatMessage message,
            AgentSession session,
            CancellationToken cancellationToken = default);

        IAsyncEnumerable<AgentResponseUpdate> RunStreamingAsync(
            string prompt,
            AgentSession session,
            CancellationToken cancellationToken = default);

        IAsyncEnumerable<AgentResponseUpdate> RunStreamingAsync(
            ChatMessage message,
            AgentSession session,
            CancellationToken cancellationToken = default);

        Task<AgentResponse<T>> RunAsync<T>(
            string prompt,
            AgentSession session,
            CancellationToken cancellationToken = default);

        Task<AgentResponse<T>> RunAsync<T>(
            ChatMessage message,
            AgentSession session,
            CancellationToken cancellationToken = default);

Task<JsonElement> SerializeSessionAsync(
    AgentSession session,
    CancellationToken cancellationToken = default);

    Task<AgentSession> DeserializeSessionAsync(
        JsonElement serializedSession,
        CancellationToken cancellationToken = default);
}
}
