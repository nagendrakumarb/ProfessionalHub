using Microsoft.Agents.AI;

namespace OmniFlow.MAF.Agents.Retrieval;

/// <summary>Answers a question using retrieved document passages as grounded context.</summary>
public interface IRagAnswerService
{
    Task<RagAnswer> AnswerAsync(
        string question,
        AgentSession session,
        int topK = 5,
        int maxContextCharacters = 12_000,
        CancellationToken cancellationToken = default);
}
