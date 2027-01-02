using OpenExamSuite.Shared;

namespace OpenExamSuite.Creator.Engine.Services;

/// <summary>Controls whether supplied values may replace already assigned metadata.</summary>
public enum BulkMetadataAssignmentMode
{
    Replace,
    FillUnassigned
}

/// <summary>
/// Nullable patch: null means leave that property untouched. Existing question schema remains
/// canonical; Provider is deliberately excluded because it belongs to Exam.Properties.
/// </summary>
public sealed record BulkQuestionMetadataUpdate
{
    public BulkMetadataAssignmentMode Mode { get; init; } = BulkMetadataAssignmentMode.Replace;
    public string? Pool { get; init; }
    public string? Difficulty { get; init; }
    public string? QuestionType { get; init; }
    public string? Objective { get; init; }
    public string? Tags { get; init; }
    public double? Marks { get; init; }
    public double? NegativeMarks { get; init; }
    public bool? IsActive { get; init; }
}

public sealed record BulkQuestionMetadataSnapshot(
    string Pool, string Difficulty, string QuestionType, string Objective,
    string Tags, double Marks, double NegativeMarks, bool IsActive);

public sealed record BulkQuestionMetadataUpdateResult(
    int SelectedCount, int UpdatedCount, IReadOnlyList<string> Errors)
{
    public bool Success => Errors.Count == 0;
}

public static class BulkQuestionMetadataUpdateService
{
    private static readonly HashSet<string> Pools = new(StringComparer.OrdinalIgnoreCase)
        { QuestionBankService.PracticePool, QuestionBankService.RealExamPool, QuestionBankService.UnassignedPool };
    private static readonly HashSet<string> Difficulties = new(StringComparer.OrdinalIgnoreCase)
        { "Foundational", "Intermediate", "Advanced" };
    private static readonly HashSet<string> Types = new(StringComparer.OrdinalIgnoreCase)
        { "SingleChoice", "MultipleChoice" };

    public static IReadOnlyList<string> Validate(BulkQuestionMetadataUpdate update)
    {
        var errors = new List<string>();
        if (update.Pool is not null && !Pools.Contains(update.Pool.Trim()))
            errors.Add("Pool must be Practice, Real Exam, or Unassigned.");
        if (update.Difficulty is not null && !Difficulties.Contains(update.Difficulty.Trim()))
            errors.Add("Difficulty must be Foundational, Intermediate, or Advanced.");
        if (update.QuestionType is not null && !Types.Contains(update.QuestionType.Trim()))
            errors.Add("Question type must be SingleChoice or MultipleChoice.");
        if (update.Marks is double marks && (!double.IsFinite(marks) || marks < 0 || marks > 100))
            errors.Add("Marks must be between 0 and 100.");
        if (update.NegativeMarks is double negative && (!double.IsFinite(negative) || negative < 0 || negative > 100))
            errors.Add("Negative marks must be between 0 and 100.");
        return errors;
    }

    public static BulkQuestionMetadataSnapshot Snapshot(Question q) =>
        new(q.Pool, q.Difficulty, q.QuestionType, q.Objective, q.Tags, q.Marks, q.NegativeMarks, q.IsActive);

    public static BulkQuestionMetadataSnapshot Apply(Question q, BulkQuestionMetadataUpdate patch)
    {
        var fill = patch.Mode == BulkMetadataAssignmentMode.FillUnassigned;
        bool Missing(string? value) => string.IsNullOrWhiteSpace(value);
        return new BulkQuestionMetadataSnapshot(
            patch.Pool is not null && (!fill || string.Equals(q.Pool?.Trim(), QuestionBankService.UnassignedPool, StringComparison.OrdinalIgnoreCase)) ? patch.Pool.Trim() : q.Pool,
            patch.Difficulty is not null && (!fill || Missing(q.Difficulty)) ? patch.Difficulty.Trim() : q.Difficulty,
            patch.QuestionType is not null && (!fill || Missing(q.QuestionType)) ? patch.QuestionType.Trim() : q.QuestionType,
            patch.Objective is not null && (!fill || Missing(q.Objective)) ? patch.Objective.Trim() : q.Objective,
            patch.Tags is not null && (!fill || Missing(q.Tags)) ? patch.Tags.Trim() : q.Tags,
            patch.Marks is not null && !fill ? patch.Marks.Value : q.Marks,
            patch.NegativeMarks is not null && !fill ? patch.NegativeMarks.Value : q.NegativeMarks,
            patch.IsActive is not null && !fill ? patch.IsActive.Value : q.IsActive);
    }

    public static void Restore(Question q, BulkQuestionMetadataSnapshot value)
    {
        q.Pool = value.Pool;
        q.Difficulty = value.Difficulty;
        q.QuestionType = value.QuestionType;
        q.Objective = value.Objective;
        q.Tags = value.Tags;
        q.Marks = value.Marks;
        q.NegativeMarks = value.NegativeMarks;
        q.IsActive = value.IsActive;
    }
}
