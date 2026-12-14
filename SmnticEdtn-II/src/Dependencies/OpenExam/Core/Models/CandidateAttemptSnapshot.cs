using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenExamSuite.Shared;

/// <summary>Browser-persisted candidate attempt state shared by the WebApp and recovery tests.</summary>
public sealed class CandidateAttemptSnapshot
{
    public string OwnerId { get; set; } = "";
    /// <summary>Stable idempotency key reused if a submitted attempt must be recovered after refresh.</summary>
    public string AttemptId { get; set; } = Guid.NewGuid().ToString("N");
    public string ExamId { get; set; } = "";
    public string ExamTitle { get; set; } = "";
    public int ExamVersion { get; set; }
    public bool PracticeMode { get; set; }
    public bool PracticeTimed { get; set; }
    public int TimerOverride { get; set; }
    public string CandidateName { get; set; } = "";
    public List<Section> Sections { get; set; } = [];
    public List<CandidateQuestionPosition> QuestionOrder { get; set; } = [];
    public List<string> Answers { get; set; } = [];
    public List<int> Flagged { get; set; } = [];
    public List<int> Checked { get; set; } = [];
    public List<int> Locked { get; set; } = [];
    public int CurrentIndex { get; set; }
    public DateTimeOffset StartedUtc { get; set; }
    public DateTimeOffset? DeadlineUtc { get; set; }
    public double RemainingSeconds { get; set; }
    public DateTimeOffset SavedUtc { get; set; }

    /// <summary>Returns the remaining duration using the original absolute deadline when one exists.</summary>
    /// <remarks>Real exams cannot gain time while the browser is closed. Untimed practice resumes from its last saved duration.</remarks>
    public TimeSpan GetTimeRemaining(DateTimeOffset now)
    {
        var seconds = DeadlineUtc is { } deadline
            ? (deadline - now).TotalSeconds
            : RemainingSeconds;
        return TimeSpan.FromSeconds(Math.Max(0, seconds));
    }

    /// <summary>Validates the snapshot before restoration. Real exams must retain their original deadline.</summary>
    public bool IsValidFor(string ownerId, string examId, int examVersion, int realExamTimeLimitMinutes)
    {
        if (string.IsNullOrWhiteSpace(ownerId) || OwnerId != ownerId
            || !Guid.TryParseExact(AttemptId, "N", out _)
            || string.IsNullOrWhiteSpace(examId) || ExamId != examId
            || ExamVersion != examVersion
            || Sections is null || Sections.Count == 0
            || QuestionOrder is null || QuestionOrder.Count == 0
            || Answers is null || Answers.Count != QuestionOrder.Count
            || Flagged is null || Checked is null || Locked is null
            || CurrentIndex < 0 || CurrentIndex >= QuestionOrder.Count
            || StartedUtc == default
            || !double.IsFinite(RemainingSeconds) || RemainingSeconds < 0)
            return false;

        if (!PracticeMode)
        {
            if (realExamTimeLimitMinutes <= 0 || DeadlineUtc is null
                || DeadlineUtc.Value - StartedUtc != TimeSpan.FromMinutes(realExamTimeLimitMinutes))
                return false;
        }
        else if (DeadlineUtc is not null && DeadlineUtc.Value < StartedUtc)
        {
            return false;
        }

        var seenPositions = new HashSet<(int Section, int Question)>();
        for (var i = 0; i < QuestionOrder.Count; i++)
        {
            var position = QuestionOrder[i];
            if (position is null || position.SectionIndex < 0 || position.SectionIndex >= Sections.Count)
                return false;

            var section = Sections[position.SectionIndex];
            if (section?.Questions is null || position.QuestionIndex < 0
                || position.QuestionIndex >= section.Questions.Count
                || !seenPositions.Add((position.SectionIndex, position.QuestionIndex)))
                return false;

            var question = section.Questions[position.QuestionIndex];
            var answer = Answers[i];
            if (question is null || answer is null || answer.Distinct().Count() != answer.Length)
                return false;

            var validOptions = question.Options?.Where(option => option is not null)
                .Select(option => option.Alphabet).ToHashSet() ?? [];
            if (answer.Any(letter => !validOptions.Contains(letter))
                || (!question.IsMultipleChoice && answer.Length > 1))
                return false;
        }

        return IsValidIndices(Flagged, QuestionOrder.Count)
            && IsValidIndices(Checked, QuestionOrder.Count)
            && IsValidIndices(Locked, QuestionOrder.Count);
    }

    private static bool IsValidIndices(IEnumerable<int> values, int count) =>
        values.All(index => index >= 0 && index < count);
}

/// <summary>A question's stable location in the serialized section graph.</summary>
public sealed class CandidateQuestionPosition
{
    public int SectionIndex { get; set; }
    public int QuestionIndex { get; set; }
}
