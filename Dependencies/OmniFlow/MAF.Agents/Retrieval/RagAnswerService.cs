using Microsoft.Agents.AI;

namespace OmniFlow.MAF.Agents.Retrieval;

/// <summary>Retrieves bounded source context and asks the configured agent for a grounded response.</summary>
public sealed class RagAnswerService(
    IRetrievalService retrieval,
    IAgentRuntime runtime,
    RagPromptBuilder promptBuilder) : IRagAnswerService
{
    public async Task<RagAnswer> AnswerAsync(
        string question,
        AgentSession session,
        int topK = 5,
        int maxContextCharacters = 12_000,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(question);
        ArgumentNullException.ThrowIfNull(session);
        if (maxContextCharacters <= 0) throw new ArgumentOutOfRangeException(nameof(maxContextCharacters));

        IReadOnlyList<RetrievalResult> matches =
            await retrieval.SearchAsync(question, topK, cancellationToken).ConfigureAwait(false);
        RagPrompt prompt = promptBuilder.Build(question, matches, maxContextCharacters);
        if (prompt.Sources.Count == 0)
        {
            return new RagAnswer(
                "I could not find supporting passages in the indexed documents.",
                Array.Empty<RagCitation>(),
                0);
        }

        AgentResponse response = await runtime.RunAsync(prompt.Text, session, cancellationToken)
            .ConfigureAwait(false);
        return new RagAnswer(response.Text, prompt.Sources, prompt.ContextCharacters);
    }
}
