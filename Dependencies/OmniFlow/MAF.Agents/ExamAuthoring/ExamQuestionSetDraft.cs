namespace OmniFlow.MAF.Agents.ExamAuthoring;

/// <summary>Structured question-set shape returned by the agent and reviewed before publication.</summary>
public sealed class ExamQuestionSetDraft
{
    public string Title { get; set; } = string.Empty;
    public string Section { get; set; } = string.Empty;
    public List<ExamQuestionDraft> Questions { get; set; } = [];
}

/// <summary>A multiple-choice draft question linked to the retrieved evidence used to author it.</summary>
public sealed class ExamQuestionDraft
{
    public string Text { get; set; } = string.Empty;
    public string LearningObjective { get; set; } = string.Empty;
    public string Difficulty { get; set; } = string.Empty;
    public List<ExamOptionDraft> Options { get; set; } = [];
    public string CorrectOption { get; set; } = string.Empty;
    public string Explanation { get; set; } = string.Empty;
    public List<string> SourceCitationIds { get; set; } = [];
}

/// <summary>A labeled answer option.</summary>
public sealed class ExamOptionDraft
{
    public string Key { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
}
