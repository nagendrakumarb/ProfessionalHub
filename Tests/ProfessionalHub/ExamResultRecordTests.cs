using System.Text.Json;
using ProfessionalHub.Services;
using Xunit;

namespace ProfessionalHub.Import.Tests;

public sealed class ExamResultRecordTests
{
    [Fact]
    public void LegacyAttemptWithoutSectionBreakdown_RemainsReadable()
    {
        const string legacyJson = """
            {
              "Id": "attempt-legacy",
              "OwnerId": "candidate-1",
              "ExamId": "exam-1",
              "ExamTitle": "Sample examination",
              "Total": 10,
              "Correct": 7,
              "Percent": 70,
              "Passed": true
            }
            """;

        var attempt = JsonSerializer.Deserialize<StoredAttempt>(legacyJson);

        Assert.NotNull(attempt);
        Assert.Equal("attempt-legacy", attempt.Id);
        Assert.Empty(attempt.Sections);
    }

    [Fact]
    public void SectionResult_Percent_IsZeroWhenMaximumMarksAreZero()
    {
        var section = new StoredAttemptSectionScore
        {
            Title = "Unscored section",
            EarnedMarks = 0,
            MaximumMarks = 0
        };

        Assert.Equal(0, section.Percent);
    }

    [Theory]
    [InlineData(-2, 4, 0)]
    [InlineData(2, 4, 50)]
    [InlineData(8, 4, 100)]
    public void SectionResult_Percent_IsClampedToDisplayRange(double earned, double maximum, double expected)
    {
        var section = new StoredAttemptSectionScore
        {
            Title = "Scored section",
            EarnedMarks = earned,
            MaximumMarks = maximum
        };

        Assert.Equal(expected, section.Percent);
    }
}
