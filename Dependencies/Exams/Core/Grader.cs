using OpenExamSuite.Shared.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenExamSuite.Shared;

/// <summary>
/// Represents the outcome of grading an exam attempt.
/// EarnedMarks is floored at zero after negative-mark deductions.
/// MaximumMarks is the sum of marks available on the presented questions.
/// </summary>
public record GradingResult(
    int NumberOfCorrectAnswers,
    List<SectionResult> ResultSpread,
    double EarnedMarks = 0,
    double MaximumMarks = 0,
    double NegativeMarksDeducted = 0);

/// <summary>
/// Computes exam results from a candidate's answers. Answers may be
/// <see langword="null"/> for questions the candidate never reached.
/// </summary>
public static class Grader
{
    public static GradingResult Grade(object?[] userAnswers, List<Question> questions, List<Section> sections)
    {
        ArgumentNullException.ThrowIfNull(userAnswers);
        ArgumentNullException.ThrowIfNull(questions);
        ArgumentNullException.ThrowIfNull(sections);

        var correctCount = 0;
        var maximumMarks = 0d;
        var earnedBeforeFloor = 0d;
        var negativeMarksDeducted = 0d;

        for (var i = 0; i < questions.Count; i++)
        {
            var question = questions[i];
            var answer = i < userAnswers.Length ? userAnswers[i] : null;
            var marks = IsValidMark(question.Marks) ? question.Marks : 0d;
            var penalty = IsValidMark(question.NegativeMarks) ? question.NegativeMarks : 0d;

            maximumMarks += marks;
            if (IsCorrect(answer, question))
            {
                correctCount++;
                earnedBeforeFloor += marks;
            }
            else if (answer != null)
            {
                earnedBeforeFloor -= penalty;
                negativeMarksDeducted += penalty;
            }
        }

        var sectionMembership = new Dictionary<Question, HashSet<int>>();
        for (var sectionIndex = 0; sectionIndex < sections.Count; sectionIndex++)
        {
            foreach (var question in sections[sectionIndex].Questions)
            {
                if (!sectionMembership.TryGetValue(question, out var memberships))
                {
                    memberships = [];
                    sectionMembership.Add(question, memberships);
                }
                memberships.Add(sectionIndex);
            }
        }

        var sectionTotals = new int[sections.Count];
        var sectionCorrectCounts = new int[sections.Count];
        for (var questionIndex = 0; questionIndex < questions.Count; questionIndex++)
        {
            var question = questions[questionIndex];
            if (!sectionMembership.TryGetValue(question, out var memberships))
                continue;

            foreach (var sectionIndex in memberships)
            {
                sectionTotals[sectionIndex]++;
                if (questionIndex < userAnswers.Length && IsCorrect(userAnswers[questionIndex], question))
                    sectionCorrectCounts[sectionIndex]++;
            }
        }

        var resultSpread = new List<SectionResult>(sections.Count);
        for (var sectionIndex = 0; sectionIndex < sections.Count; sectionIndex++)
            resultSpread.Add(new SectionResult(sections[sectionIndex].Title, sectionTotals[sectionIndex], sectionCorrectCounts[sectionIndex]));

        // A candidate cannot finish with a negative score, even when penalties exceed awards.
        var earnedMarks = Math.Max(0d, earnedBeforeFloor);
        return new GradingResult(
            correctCount,
            resultSpread,
            Math.Round(earnedMarks, 4, MidpointRounding.AwayFromZero),
            Math.Round(maximumMarks, 4, MidpointRounding.AwayFromZero),
            Math.Round(negativeMarksDeducted, 4, MidpointRounding.AwayFromZero));
    }

    private static bool IsValidMark(double value) =>
        !double.IsNaN(value) && !double.IsInfinity(value) && value >= 0;

    private static bool IsCorrect(object? userAnswer, Question question)
    {
        switch (userAnswer)
        {
            case null:
                return false;
            case char[] answers:
                return answers.OrderBy(c => c).SequenceEqual((question.Answers ?? []).OrderBy(c => c));
            case char answer:
                return answer == question.Answer;
            default:
                return false;
        }
    }
}