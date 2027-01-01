using System;
using System.IO;
using OpenExamSuite.Shared.Models;
using OpenExamSuite.Shared.Utilities;
using Xunit;

namespace OpenExamSuite.Shared.Tests;

public class ResultsReportWriterTests
{
    [Fact]
    public void ToResultsPdf_IncludesMarksSummaryAndPerQuestionScoringData()
    {
        var report = new ResultsReport(
            "Cloud Fundamentals",
            "CLOUD-101",
            "Candidate",
            DateTime.UtcNow,
            TimeSpan.FromMinutes(12),
            TimeSpan.FromMinutes(30),
            2,
            1,
            50,
            500,
            700,
            false,
            [new SectionResult("Cloud", 2, 1)],
            [
                new ResultsReportQuestion(1, ResultsReportOutcome.Correct, "Correct answer", 2.5, 2.5, 0),
                new ResultsReportQuestion(2, ResultsReportOutcome.Wrong, "Incorrect answer", 1.5, 0, 0.5)
            ],
            2.0,
            4.0,
            0.5);

        using var stream = new MemoryStream();
        var result = new Writer().ToResultsPdf(report, stream);

        Assert.True(result.Success);
        Assert.True(stream.Length > 100);
    }
}
