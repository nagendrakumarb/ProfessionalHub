using OpenExamSuite.Shared;

namespace ProfessionalHub.Services;

public sealed record ExamReadinessIssue(int? QuestionNumber, string Code, string Message);

/// <summary>Readiness rules for real examinations. Practice is deliberately not gated by this validator.</summary>
public static class ExamReadinessValidator
{
    public static IReadOnlyList<ExamReadinessIssue> Validate(Exam exam)
    {
        var issues = new List<ExamReadinessIssue>();
        if (string.IsNullOrWhiteSpace(exam.Properties.Title))
            issues.Add(new(null, "exam-title", "The examination title is missing."));
        if (exam.Sections.Count == 0 || exam.NumberOfQuestions == 0)
            issues.Add(new(null, "empty-exam", "The examination contains no questions."));
        foreach (var section in exam.Sections)
        foreach (var question in section.Questions)
        {
            var number = question.No > 0 ? question.No : (int?)null;
            if (string.IsNullOrWhiteSpace(question.Text) && question.ImageData is not { Length: > 0 })
                issues.Add(new(number, "question-content", "Question has neither text nor an image."));
            if (question.Options.Count < 2 || question.Options.Any(option =>
                    string.IsNullOrWhiteSpace(option.Text) && option.ImageData is not { Length: > 0 }))
                issues.Add(new(number, "question-options", "Question must have at least two usable answer options."));
            if (question.Answers is not { Length: > 0 } || question.Answers.All(answer => answer == '\\0'))
                issues.Add(new(number, "correct-answer", "No correct answer has been configured; automatic grading is not possible."));
        }
        return issues;
    }

    public static string Format(IReadOnlyList<ExamReadinessIssue> issues)
    {
        var lines = issues.Select(issue => issue.QuestionNumber is { } number
            ? $"Question {number}: {issue.Message}"
            : issue.Message);
        return "This examination is not ready for a real exam:\n" + string.Join("\n", lines);
    }
}