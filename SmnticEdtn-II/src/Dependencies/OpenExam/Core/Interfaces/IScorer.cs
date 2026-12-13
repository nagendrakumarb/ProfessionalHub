using System.Collections.Generic;

namespace OpenExamSuite.Shared.Interfaces;

public interface IScorer
{
    GradingResult Grade(object?[] answers, List<Question> questions, List<Section> sections);

    int ComputeNormalizedScore(double earnedMarks, double maximumMarks);

    bool IsPassed(int normalizedScore, double passmark);
}