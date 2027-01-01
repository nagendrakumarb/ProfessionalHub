using OpenExamSuite.Shared;
using ProfessionalHub.Services;

namespace ProfessionalHub.Tests.Web;

public sealed class ExamReadinessValidatorTests
{
    [Fact]
    public void EmptyExam_IsNotReadyForARealExamination()
    {
        var exam = new Exam
        {
            Properties = new Properties { Title = "Practice Draft" }
        };

        var issues = ExamReadinessValidator.Validate(exam);

        Assert.Contains(issues, issue => issue.Code == "empty-exam");
    }

    [Fact]
    public void MissingTitle_IsReportedAsAnExamLevelIssue()
    {
        var exam = new Exam
        {
            Properties = new Properties { Title = string.Empty }
        };

        var issues = ExamReadinessValidator.Validate(exam);

        Assert.Contains(issues, issue =>
            issue.QuestionNumber is null && issue.Code == "exam-title");
    }

    [Fact]
    public void Format_ExplainsTheReadinessFailure()
    {
        var issues = ExamReadinessValidator.Validate(new Exam
        {
            Properties = new Properties { Title = string.Empty }
        });

        var message = ExamReadinessValidator.Format(issues);

        Assert.Contains("not ready for a real exam", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("title", message, StringComparison.OrdinalIgnoreCase);
    }
}