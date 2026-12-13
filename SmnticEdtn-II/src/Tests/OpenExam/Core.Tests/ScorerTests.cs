using OmniAssert;
using System.Collections.Generic;
using Xunit;

namespace OpenExamSuite.Core.Tests;

public class ScorerTests
{
    private readonly Scorer _scorer = new();

    [Fact]
    public void ComputeNormalizedScore_Basic()
    {
        _scorer.ComputeNormalizedScore(7, 10).Must().Be(700);
    }

    [Fact]
    public void ComputeNormalizedScore_ZeroTotal_ReturnsZero()
    {
        _scorer.ComputeNormalizedScore(5, 0).Must().Be(0);
    }

    [Fact]
    public void ComputeNormalizedScore_NegativeTotal_ReturnsZero()
    {
        _scorer.ComputeNormalizedScore(5, -1).Must().Be(0);
    }

    [Fact]
    public void IsPassed_ExactPassmark_ReturnsTrue()
    {
        _scorer.IsPassed(650, 650).Must().BeTrue();
    }

    [Fact]
    public void IsPassed_BelowPassmark_ReturnsFalse()
    {
        _scorer.IsPassed(649, 650).Must().BeFalse();
    }

    [Fact]
    public void Grade_DelegatesToGrader()
    {
        var questions = new List<Question> { new() { No = 1, Answer = 'A' } };
        var sections = new List<Section> { new() { Title = "S", Questions = questions } };

        var result = _scorer.Grade(new object?[] { 'A' }, questions, sections);

        result.NumberOfCorrectAnswers.Must().Be(1);
    }
    [Fact]
    public void ComputeNormalizedScore_UsesFractionalEarnedMarks()
    {
        _scorer.ComputeNormalizedScore(2.5, 5).Must().Be(500);
    }

    [Fact]
    public void ComputeNormalizedScore_ClampsEarnedMarksToMaximum()
    {
        _scorer.ComputeNormalizedScore(6, 5).Must().Be(1000);
    }

    [Fact]
    public void Grade_AppliesQuestionMarksAndNegativeMarking()
    {
        var questions = new List<Question>
        {
            new() { No = 1, Answer = 'A', Marks = 2.5, NegativeMarks = 0.5 },
            new() { No = 2, Answer = 'B', Marks = 3, NegativeMarks = 1.25 },
            new() { No = 3, Answer = 'C', Marks = 1.5, NegativeMarks = 0.25 }
        };
        var sections = new List<Section> { new() { Title = "S", Questions = questions } };

        var result = _scorer.Grade(new object?[] { 'A', 'A', null }, questions, sections);

        result.NumberOfCorrectAnswers.Must().Be(1);
        result.MaximumMarks.Must().Be(7);
        result.EarnedMarks.Must().Be(1.25);
        result.NegativeMarksDeducted.Must().Be(1.25);
    }

    [Fact]
    public void Grade_NegativeDeductionsCannotProduceNegativeFinalMarks()
    {
        var questions = new List<Question>
        {
            new() { No = 1, Answer = 'A', Marks = 1, NegativeMarks = 3 }
        };
        var sections = new List<Section> { new() { Title = "S", Questions = questions } };

        var result = _scorer.Grade(new object?[] { 'B' }, questions, sections);

        result.EarnedMarks.Must().Be(0);
        result.NegativeMarksDeducted.Must().Be(3);
    }

    [Fact]
    public void Grade_MissingAnswerSlotsAreTreatedAsUnanswered()
    {
        var questions = new List<Question>
        {
            new() { No = 1, Answer = 'A', Marks = 2, NegativeMarks = 1 }
        };
        var sections = new List<Section> { new() { Title = "S", Questions = questions } };

        var result = _scorer.Grade([], questions, sections);

        result.NumberOfCorrectAnswers.Must().Be(0);
        result.EarnedMarks.Must().Be(0);
        result.NegativeMarksDeducted.Must().Be(0);
        result.MaximumMarks.Must().Be(2);
    }

}
