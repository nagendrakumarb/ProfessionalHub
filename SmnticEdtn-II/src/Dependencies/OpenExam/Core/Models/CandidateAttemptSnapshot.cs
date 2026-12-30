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
    /// <summary>Compact ordered references into the exact published exam version, used by new recovery drafts.</summary>
    public List<CandidateQuestionSourcePosition> SourceQuestionOrder { get; set; } = [];
    /// <summary>Displayed option-letter order for each compact published question reference.</summary>
    public List<string> OptionOrders { get; set; } = [];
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
        var sourceOrder = SourceQuestionOrder ?? [];
        var legacyOrder = QuestionOrder;
        var optionOrders = OptionOrders ?? [];
        var usesCompactOrder = sourceOrder.Count > 0;
        var questionCount = usesCompactOrder ? sourceOrder.Count : legacyOrder?.Count ?? 0;
        if (string.IsNullOrWhiteSpace(ownerId) || OwnerId != ownerId
            || !Guid.TryParseExact(AttemptId, "N", out _)
            || string.IsNullOrWhiteSpace(examId) || ExamId != examId
            || ExamVersion != examVersion
            || Answers is null || Answers.Count != questionCount
            || Flagged is null || Checked is null || Locked is null
            || questionCount == 0 || CurrentIndex < 0 || CurrentIndex >= questionCount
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

        if (usesCompactOrder)
        {
            if (optionOrders.Count != 0 && optionOrders.Count != questionCount)
                return false;
            if (optionOrders.Any(order => order is null || order.Distinct().Count() != order.Length))
                return false;
            var seenSourcePositions = new HashSet<(int Section, int Question)>();
            foreach (var position in sourceOrder)
            {
                if (position is null || position.SectionIndex < 0 || position.QuestionIndex < 0
                    || !seenSourcePositions.Add((position.SectionIndex, position.QuestionIndex)))
                    return false;
            }
        }
        else
        {
            if (Sections is null || Sections.Count == 0 || legacyOrder is null || legacyOrder.Count == 0)
                return false;

            var seenPositions = new HashSet<(int Section, int Question)>();
            for (var i = 0; i < legacyOrder.Count; i++)
            {
                var position = legacyOrder[i];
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
        }

        return IsValidIndices(Flagged, questionCount)
            && IsValidIndices(Checked, questionCount)
            && IsValidIndices(Locked, questionCount);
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

/// <summary>A compact position in the exact published exam used to rehydrate a new recovery draft.</summary>
public sealed class CandidateQuestionSourcePosition
{
    public int SectionIndex { get; set; }
    public int QuestionIndex { get; set; }
}
