using OmniFlow.MAF.Agents.Retrieval;

namespace OmniFlow.MAF.Agents.ExamAuthoring;

/// <summary>Generated draft paired with trusted source metadata for editorial review.</summary>
public sealed record AuthoredExamQuestionSet(
    ExamQuestionSetDraft Draft,
    IReadOnlyList<RagCitation> Sources);
