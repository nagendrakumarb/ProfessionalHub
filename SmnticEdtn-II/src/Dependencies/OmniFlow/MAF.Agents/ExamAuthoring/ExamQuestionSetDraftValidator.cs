using OmniFlow.MAF.Agents.Retrieval;

namespace OmniFlow.MAF.Agents.ExamAuthoring;

/// <summary>Checks model output before it can be mapped into a publishable exam format.</summary>
public static class ExamQuestionSetDraftValidator
{
    private static readonly string[] RequiredOptionKeys = ["A", "B", "C", "D"];

    public static void Validate(
        ExamQuestionSetDraft draft,
        int expectedQuestionCount,
        IReadOnlyList<RagCitation> allowedSources)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(allowedSources);
        if (string.IsNullOrWhiteSpace(draft.Title)) throw new InvalidDataException("Question set title is required.");
        if (string.IsNullOrWhiteSpace(draft.Section)) throw new InvalidDataException("Question section is required.");
        if (draft.Questions is null || draft.Questions.Count != expectedQuestionCount)
            throw new InvalidDataException($"Expected exactly {expectedQuestionCount} questions.");

        var allowedIds = allowedSources.Select(source => source.CitationId).ToHashSet(StringComparer.Ordinal);
        for (int index = 0; index < draft.Questions.Count; index++)
        {
            ExamQuestionDraft question = draft.Questions[index]
                ?? throw new InvalidDataException($"Question {index + 1} is null.");
            if (string.IsNullOrWhiteSpace(question.Text)) throw new InvalidDataException($"Question {index + 1} needs text.");
            if (string.IsNullOrWhiteSpace(question.LearningObjective)) throw new InvalidDataException($"Question {index + 1} needs a learning objective.");
            if (string.IsNullOrWhiteSpace(question.Difficulty)) throw new InvalidDataException($"Question {index + 1} needs a difficulty label.");
            if (string.IsNullOrWhiteSpace(question.Explanation)) throw new InvalidDataException($"Question {index + 1} needs an explanation.");
            if (question.Options is null || question.Options.Count != RequiredOptionKeys.Length)
                throw new InvalidDataException($"Question {index + 1} must have exactly four options.");

            var optionKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (ExamOptionDraft option in question.Options)
            {
                if (option is null || string.IsNullOrWhiteSpace(option.Key) || string.IsNullOrWhiteSpace(option.Text))
                    throw new InvalidDataException($"Question {index + 1} has an incomplete option.");
                if (!optionKeys.Add(option.Key.Trim()))
                    throw new InvalidDataException($"Question {index + 1} has duplicate option labels.");
            }
            if (!optionKeys.SetEquals(RequiredOptionKeys))
                throw new InvalidDataException($"Question {index + 1} options must use A, B, C, and D exactly once.");
            if (!optionKeys.Contains(question.CorrectOption?.Trim() ?? string.Empty))
                throw new InvalidDataException($"Question {index + 1} correct option must match one of A, B, C, or D.");
            if (question.SourceCitationIds is null || question.SourceCitationIds.Count == 0)
                throw new InvalidDataException($"Question {index + 1} needs at least one supporting source citation.");
            if (question.SourceCitationIds.Any(id => !allowedIds.Contains(id)))
                throw new InvalidDataException($"Question {index + 1} cites a source ID that was not supplied to the model.");
            if (question.SourceCitationIds.Distinct(StringComparer.Ordinal).Count() != question.SourceCitationIds.Count)
                throw new InvalidDataException($"Question {index + 1} has duplicate source citation IDs.");
        }
    }
}
