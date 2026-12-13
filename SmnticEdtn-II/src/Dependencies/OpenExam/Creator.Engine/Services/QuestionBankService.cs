using OpenExamSuite.Shared;

namespace OpenExamSuite.Creator.Engine.Services;

/// <summary>
/// Reads the one canonical question collection owned by an exam. Questions are stored once
/// under their section and classified into exactly one pool; attempts must select from this
/// service rather than copying questions into separate practice and real-exam collections.
/// </summary>
public sealed class QuestionBankService
{
    public const string PracticePool = "Practice";
    public const string RealExamPool = "Real Exam";
    public const string UnassignedPool = "Unassigned";

    private static readonly HashSet<string> AllowedPools =
        new(StringComparer.OrdinalIgnoreCase) { PracticePool, RealExamPool, UnassignedPool };

    public IReadOnlyList<QuestionBankEntry> GetQuestions(Exam exam, string pool, bool activeOnly = true)
    {
        ArgumentNullException.ThrowIfNull(exam);
        ArgumentException.ThrowIfNullOrWhiteSpace(pool);

        return exam.Sections
            .SelectMany(section => section.Questions.Select(question => new QuestionBankEntry(section, question)))
            .Where(entry => string.Equals(entry.Question.Pool, pool, StringComparison.OrdinalIgnoreCase))
            .Where(entry => !activeOnly || entry.Question.IsActive)
            .ToArray();
    }

    public QuestionBankSummary GetSummary(Exam exam)
    {
        ArgumentNullException.ThrowIfNull(exam);
        var all = exam.Sections.SelectMany(section => section.Questions).ToArray();
        return new QuestionBankSummary(
            exam.Properties.ExamId,
            exam.Properties.QuestionBankId,
            exam.Properties.QuestionBankVersion,
            all.Length,
            all.Count(q => q.IsActive && string.Equals(q.Pool, PracticePool, StringComparison.OrdinalIgnoreCase)),
            all.Count(q => q.IsActive && string.Equals(q.Pool, RealExamPool, StringComparison.OrdinalIgnoreCase)),
            all.Count(q => q.IsActive && string.Equals(q.Pool, UnassignedPool, StringComparison.OrdinalIgnoreCase)),
            all.Count(q => !q.IsActive));
    }

    public IReadOnlyList<QuestionBankIssue> Validate(Exam exam)
    {
        ArgumentNullException.ThrowIfNull(exam);
        var issues = new List<QuestionBankIssue>();

        if (string.IsNullOrWhiteSpace(exam.Properties.ExamId))
            issues.Add(new QuestionBankIssue(string.Empty, "MissingExamId", "The exam has no stable identity."));
        if (string.IsNullOrWhiteSpace(exam.Properties.QuestionBankId))
            issues.Add(new QuestionBankIssue(string.Empty, "MissingBankId", "The exam has no question-bank identity."));
        if (exam.Properties.QuestionBankVersion < 1)
            issues.Add(new QuestionBankIssue(string.Empty, "InvalidBankVersion", "Question-bank version must be at least 1."));

        var allNodeIds = new HashSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(exam.Properties.ExamId))
            allNodeIds.Add(exam.Properties.ExamId);

        foreach (var section in exam.Sections)
        {
            if (string.IsNullOrWhiteSpace(section.Id) || !allNodeIds.Add(section.Id))
                issues.Add(new QuestionBankIssue(section.Id, "DuplicateSectionId", "Section identity is missing or duplicated."));

            foreach (var question in section.Questions)
            {
                if (string.IsNullOrWhiteSpace(question.Id) || !allNodeIds.Add(question.Id))
                    issues.Add(new QuestionBankIssue(question.Id, "DuplicateQuestionId", "Question identity is missing or duplicated."));

                if (!AllowedPools.Contains(question.Pool))
                    issues.Add(new QuestionBankIssue(question.Id, "InvalidPool", $"Question '{question.No}' has an unknown pool."));

                if (question.IsActive && string.Equals(question.Pool, UnassignedPool, StringComparison.OrdinalIgnoreCase))
                    issues.Add(new QuestionBankIssue(question.Id, "UnassignedQuestion", $"Question '{question.No}' must be assigned to Practice or Real Exam before exam delivery can use it."));

                if (question.Marks < 0)
                    issues.Add(new QuestionBankIssue(question.Id, "InvalidMarks", $"Question '{question.No}' cannot have negative marks."));

                if (string.IsNullOrWhiteSpace(question.QuestionType))
                    issues.Add(new QuestionBankIssue(question.Id, "MissingQuestionType", $"Question '{question.No}' has no question type."));
            }
        }

        return issues;
    }
}

public sealed record QuestionBankEntry(Section Section, Question Question);

public sealed record QuestionBankSummary(
    string ExamId,
    string QuestionBankId,
    int Version,
    int TotalQuestions,
    int ActivePracticeQuestions,
    int ActiveRealExamQuestions,
    int ActiveUnassignedQuestions,
    int InactiveQuestions);

public sealed record QuestionBankIssue(string NodeId, string Code, string Message);
