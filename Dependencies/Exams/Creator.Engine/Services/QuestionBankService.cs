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

    public IReadOnlyList<QuestionBankIssue> ValidateForPublishing(Exam exam)
    {
        ArgumentNullException.ThrowIfNull(exam);
        var issues = Validate(exam).ToList();
        issues.AddRange(new ExamBlueprintService().Validate(exam));
        var activeQuestions = exam.Sections
            .SelectMany(section => section.Questions)
            .Where(question => question.IsActive)
            .ToArray();

        if (!double.IsFinite(exam.Properties.Passmark)
            || exam.Properties.Passmark < 0
            || exam.Properties.Passmark > 1000)
        {
            issues.Add(new QuestionBankIssue(exam.Properties.ExamId,
                "InvalidPassMark", "The exam pass mark must be a finite value between 0 and 1000."));
        }

        var activeRealExamQuestions = activeQuestions
            .Where(question => string.Equals(question.Pool, RealExamPool, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (activeRealExamQuestions.Any(question => question.Marks <= 0))
        {
            issues.Add(new QuestionBankIssue(exam.Properties.QuestionBankId,
                "NonPositiveRealExamMarks", "Every active Real Exam question must award more than zero marks."));
        }

        if (!activeQuestions.Any(question =>
            string.Equals(question.Pool, RealExamPool, StringComparison.OrdinalIgnoreCase)))
        {
            issues.Add(new QuestionBankIssue(exam.Properties.QuestionBankId,
                "MissingRealExamQuestions", "Assign at least one active question to the Real Exam pool before publishing."));
        }

        if (exam.Properties.RequiredPracticeAttempts > 0
            && !activeQuestions.Any(question =>
                string.Equals(question.Pool, PracticePool, StringComparison.OrdinalIgnoreCase)))
        {
            issues.Add(new QuestionBankIssue(exam.Properties.QuestionBankId,
                "MissingPracticeQuestions", "Practice attempts are required, but the Practice pool has no active questions."));
        }

        foreach (var section in exam.Sections)
        {
            foreach (var question in section.Questions.Where(question => question.IsActive))
            {
                if (string.IsNullOrWhiteSpace(question.Text))
                    issues.Add(new QuestionBankIssue(question.Id, "EmptyQuestionText", "An active question has no question text."));
                if (question.Options.Count < 2)
                    issues.Add(new QuestionBankIssue(question.Id, "InsufficientOptions", "An active question must have at least two answer options."));
                if (question.Answers.Length == 0
                    || question.Answers.All(answer => answer == '\0')
                    || question.Answers.Any(answer => !question.Options.Any(option => option.Alphabet == answer)))
                    issues.Add(new QuestionBankIssue(question.Id, "InvalidCorrectAnswer", "An active question must have a correct answer that matches one of its options."));
                if (!question.IsMultipleChoice && question.Answers.Where(answer => answer != '\0').Distinct().Count() > 1)
                    issues.Add(new QuestionBankIssue(question.Id, "MultipleAnswersForSingleChoice", "A single-choice question can have only one correct answer."));
            }
        }

        return issues;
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

                if (!double.IsFinite(question.Marks) || question.Marks < 0 || question.Marks > 100)
                    issues.Add(new QuestionBankIssue(question.Id, "InvalidMarks", $"Question '{question.No}' marks must be finite and between 0 and 100."));
                if (!double.IsFinite(question.NegativeMarks) || question.NegativeMarks < 0 || question.NegativeMarks > 100)
                    issues.Add(new QuestionBankIssue(question.Id, "InvalidNegativeMarks", $"Question '{question.No}' negative-mark deduction must be finite and between 0 and 100."));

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
