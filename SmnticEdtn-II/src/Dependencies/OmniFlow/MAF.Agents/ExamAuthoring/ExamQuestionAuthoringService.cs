using Microsoft.Agents.AI;
using OmniFlow.MAF.Agents.Retrieval;

namespace OmniFlow.MAF.Agents.ExamAuthoring;

/// <summary>Uses retrieval-augmented structured output to draft multiple-choice questions.</summary>
public sealed class ExamQuestionAuthoringService(
    IRetrievalService retrieval,
    IAgentRuntime runtime,
    RagPromptBuilder promptBuilder) : IExamQuestionAuthoringService
{
    private const string AuthoringInstructions = """
        Create the requested number of clear, fair, single-answer multiple-choice exam questions.
        Every question must be answerable from the supplied sources, test a meaningful learning objective,
        and include exactly four plausible options labeled A, B, C, and D. Avoid trick wording, unsupported facts,
        duplicate options, and questions whose answer is ambiguous. Provide one correct option, a concise rationale,
        a difficulty label (Easy, Medium, or Hard), and one or more supporting source citation IDs from the context.
        Return only the requested structured output. These questions are drafts for human review, not validated exam items.
        """;

    public async Task<AuthoredExamQuestionSet> GenerateAsync(
        string topic,
        int questionCount,
        AgentSession session,
        int topK = 8,
        int maxContextCharacters = 14_000,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(session);
        if (questionCount is < 1 or > 20)
            throw new ArgumentOutOfRangeException(nameof(questionCount), "Question count must be between 1 and 20.");
        if (topK <= 0) throw new ArgumentOutOfRangeException(nameof(topK));
        if (maxContextCharacters <= 0) throw new ArgumentOutOfRangeException(nameof(maxContextCharacters));

        IReadOnlyList<RetrievalResult> matches =
            await retrieval.SearchAsync(topic, topK, cancellationToken).ConfigureAwait(false);
        RagPrompt prompt = promptBuilder.BuildForTask(
            $"{AuthoringInstructions}\nRequested question count: {questionCount}.",
            topic,
            matches,
            maxContextCharacters);
        if (prompt.Sources.Count == 0)
            throw new InvalidOperationException("No supporting passages were retrieved; refusing to draft questions without evidence.");

        AgentResponse<ExamQuestionSetDraft> response = await runtime
            .RunAsync<ExamQuestionSetDraft>(prompt.Text, session, cancellationToken)
            .ConfigureAwait(false);
        ExamQuestionSetDraft draft = response.Result
            ?? throw new InvalidDataException("The agent returned no structured question set.");
        ExamQuestionSetDraftValidator.Validate(draft, questionCount, prompt.Sources);
        return new AuthoredExamQuestionSet(draft, prompt.Sources);
    }
}
