using Microsoft.Agents.AI;

namespace OmniFlow.MAF.Agents.ExamAuthoring;

/// <summary>Generates evidence-linked question drafts from retrieved document passages.</summary>
public interface IExamQuestionAuthoringService
{
    Task<AuthoredExamQuestionSet> GenerateAsync(
        string topic,
        int questionCount,
        AgentSession session,
        int topK = 8,
        int maxContextCharacters = 14_000,
        CancellationToken cancellationToken = default);
}
