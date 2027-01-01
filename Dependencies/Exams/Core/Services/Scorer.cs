using OpenExamSuite.Shared.Interfaces;
using System;
using System.Collections.Generic;

namespace OpenExamSuite.Shared.Services;

public class Scorer : IScorer
{
    public GradingResult Grade(object?[] answers, List<Question> questions, List<Section> sections)
    {
        return Grader.Grade(answers, questions, sections);
    }

    public int ComputeNormalizedScore(double earnedMarks, double maximumMarks)
    {
        if (!double.IsFinite(earnedMarks) || !double.IsFinite(maximumMarks) || maximumMarks <= 0)
            return 0;

        var ratio = Math.Clamp(earnedMarks / maximumMarks, 0d, 1d);
        return (int)(ratio * 1000d);
    }

    public bool IsPassed(int normalizedScore, double passmark)
    {
        return normalizedScore >= passmark;
    }
}