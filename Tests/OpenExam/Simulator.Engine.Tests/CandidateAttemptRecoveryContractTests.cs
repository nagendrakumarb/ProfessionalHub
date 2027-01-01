using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using OpenExamSuite.Shared;
using Xunit;

namespace OpenExamSuite.Simulator.Engine.Tests;

/// <summary>
/// Exercises the production candidate-attempt snapshot contract used by ExamSimulator.
/// </summary>
public sealed class CandidateAttemptRecoveryContractTests
{
    [Fact]
    public void Snapshot_RoundTripsSectionsQuestionsOptionsAndAnswers()
    {
        var snapshot = CreateSnapshot();
        var restored = JsonSerializer.Deserialize<CandidateAttemptSnapshot>(JsonSerializer.Serialize(snapshot));

        Assert.NotNull(restored);
        Assert.Equal("candidate-17", restored.OwnerId);
        Assert.Equal("exam-42", restored.ExamId);
        Assert.Equal(3, restored.ExamVersion);
        Assert.Equal(new[] { "A", "B" }, restored.Answers);
        Assert.Equal(new[] { 1 }, restored.Flagged);
        Assert.Equal(new[] { 0 }, restored.Checked);
        Assert.Equal(new[] { 1 }, restored.Locked);
        Assert.Equal(1, restored.CurrentIndex);

        var first = restored.Sections[0].Questions[0];
        Assert.Equal("single-1", first.Id);
        Assert.Equal('B', first.Answer);
        Assert.Equal(new[] { new Option { Alphabet = 'A', Text = "Alpha" }, new Option { Alphabet = 'B', Text = "Beta" } },
            first.Options, OptionComparer.Instance);

        var multi = restored.Sections[1].Questions[0];
        Assert.Equal("multi-1", multi.Id);
        Assert.True(multi.IsMultipleChoice);
        Assert.Equal(new[] { 'B', 'C' }, multi.Answers);
    }

    [Fact]
    public void Snapshot_PreservesStableAttemptIdAcrossRefreshSerialization()
    {
        var snapshot = CreateSnapshot();
        var attemptId = snapshot.AttemptId;

        var restored = JsonSerializer.Deserialize<CandidateAttemptSnapshot>(JsonSerializer.Serialize(snapshot));

        Assert.NotNull(restored);
        Assert.Equal(attemptId, restored.AttemptId);
        Assert.True(restored.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void LegacySnapshotWithoutAttemptId_GetsStableIdentityWhenDeserialized()
    {
        var snapshot = CreateSnapshot();
        var legacyJson = JsonSerializer.SerializeToNode(snapshot)!.AsObject();
        legacyJson.Remove(nameof(CandidateAttemptSnapshot.AttemptId));

        var restored = JsonSerializer.Deserialize<CandidateAttemptSnapshot>(legacyJson.ToJsonString());

        Assert.NotNull(restored);
        Assert.NotEqual(snapshot.AttemptId, restored.AttemptId);
        Assert.True(Guid.TryParseExact(restored.AttemptId, "N", out _));
        Assert.True(restored.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void Snapshot_RejectsInvalidAttemptId()
    {
        var snapshot = CreateSnapshot();
        snapshot.AttemptId = "not-a-guid";

        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void Snapshot_RestoresShuffledQuestionOrderBySectionAndQuestionPosition()
    {
        var restored = JsonSerializer.Deserialize<CandidateAttemptSnapshot>(JsonSerializer.Serialize(CreateSnapshot()));
        Assert.NotNull(restored);

        var ordered = restored.QuestionOrder.Select(position =>
            restored.Sections[position.SectionIndex].Questions[position.QuestionIndex]).ToArray();

        Assert.Equal(new[] { "multi-1", "single-1" }, ordered.Select(question => question.Id));
    }

    [Fact]
    public void CompactSnapshot_RoundTripsPublishedQuestionReferencesWithoutQuestionGraph()
    {
        var snapshot = CreateSnapshot();
        snapshot.Sections = [];
        snapshot.QuestionOrder = [];
        snapshot.SourceQuestionOrder =
        [
            new CandidateQuestionSourcePosition { SectionIndex = 1, QuestionIndex = 0 },
            new CandidateQuestionSourcePosition { SectionIndex = 0, QuestionIndex = 0 }
        ];
        snapshot.OptionOrders = ["CBA", "BA"];

        var restored = JsonSerializer.Deserialize<CandidateAttemptSnapshot>(JsonSerializer.Serialize(snapshot));

        Assert.NotNull(restored);
        Assert.Empty(restored.Sections);
        Assert.Empty(restored.QuestionOrder);
        Assert.Equal(2, restored.SourceQuestionOrder.Count);
        Assert.Equal(new[] { 1, 0 }, restored.SourceQuestionOrder.Select(position => position.SectionIndex));
        Assert.Equal(new[] { "CBA", "BA" }, restored.OptionOrders);
        Assert.True(restored.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void CompactSnapshot_RejectsOptionOrderCountThatDoesNotMatchQuestionOrder()
    {
        var snapshot = CreateSnapshot();
        snapshot.Sections = [];
        snapshot.QuestionOrder = [];
        snapshot.SourceQuestionOrder =
        [
            new CandidateQuestionSourcePosition { SectionIndex = 1, QuestionIndex = 0 },
            new CandidateQuestionSourcePosition { SectionIndex = 0, QuestionIndex = 0 }
        ];
        snapshot.OptionOrders = ["CBA"];

        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void CompactSnapshot_RejectsDuplicateOrNegativePublishedQuestionReferences()
    {
        var snapshot = CreateSnapshot();
        snapshot.Sections = [];
        snapshot.QuestionOrder = [];
        snapshot.SourceQuestionOrder =
        [
            new CandidateQuestionSourcePosition { SectionIndex = 1, QuestionIndex = 0 },
            new CandidateQuestionSourcePosition { SectionIndex = 1, QuestionIndex = 0 }
        ];
        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));

        snapshot.SourceQuestionOrder[1] = new CandidateQuestionSourcePosition { SectionIndex = -1, QuestionIndex = 0 };
        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void ValidSnapshot_IsAcceptedForItsOwnerExamAndVersion()
    {
        var snapshot = CreateSnapshot();
        Assert.True(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void PracticeSnapshot_IsAcceptedWithoutAnAbsoluteDeadline()
    {
        var snapshot = CreateSnapshot();
        snapshot.PracticeMode = true;
        snapshot.DeadlineUtc = null;
        snapshot.RemainingSeconds = 600;
        Assert.True(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void RealExamDeadline_RemainsAbsoluteWhenSnapshotIsResumedLater()
    {
        var snapshot = CreateSnapshot();
        var originalDeadline = snapshot.DeadlineUtc!.Value;
        var resumedAt = snapshot.StartedUtc.AddMinutes(31);

        var remaining = snapshot.GetTimeRemaining(resumedAt);

        Assert.Equal(snapshot.StartedUtc.AddMinutes(45), originalDeadline);
        Assert.Equal(TimeSpan.FromMinutes(14), remaining);
        Assert.Equal(originalDeadline, snapshot.DeadlineUtc);
    }

    [Fact]
    public void ExpiredRealExamDeadline_ProducesZeroRemainingTime()
    {
        var snapshot = CreateSnapshot();
        var resumedAt = snapshot.StartedUtc.AddMinutes(46);

        var remaining = snapshot.GetTimeRemaining(resumedAt);

        Assert.Equal(TimeSpan.Zero, remaining);
        Assert.Equal(snapshot.StartedUtc.AddMinutes(45), snapshot.DeadlineUtc);
    }

    [Fact]
    public void UntimedPractice_ResumesFromLastSavedRemainingDuration()
    {
        var snapshot = CreateSnapshot();
        snapshot.PracticeMode = true;
        snapshot.DeadlineUtc = null;
        snapshot.RemainingSeconds = 1234.5;

        Assert.Equal(TimeSpan.FromSeconds(1234.5), snapshot.GetTimeRemaining(snapshot.StartedUtc.AddHours(2)));
    }

    [Fact]
    public void TimedPractice_UsesAbsoluteDeadlineAfterRefresh()
    {
        var snapshot = CreateSnapshot();
        snapshot.PracticeMode = true;
        snapshot.DeadlineUtc = snapshot.StartedUtc.AddMinutes(30);
        snapshot.RemainingSeconds = 1800;

        Assert.Equal(TimeSpan.FromMinutes(10), snapshot.GetTimeRemaining(snapshot.StartedUtc.AddMinutes(20)));
    }

    [Fact]
    public void ExpiredTimedPractice_ResumesWithZeroTime()
    {
        var snapshot = CreateSnapshot();
        snapshot.PracticeMode = true;
        snapshot.DeadlineUtc = snapshot.StartedUtc.AddMinutes(30);

        Assert.Equal(TimeSpan.Zero, snapshot.GetTimeRemaining(snapshot.StartedUtc.AddMinutes(31)));
    }

    [Fact]
    public void PracticeSnapshot_RejectsDeadlineBeforeAttemptStart()
    {
        var snapshot = CreateSnapshot();
        snapshot.PracticeMode = true;
        snapshot.DeadlineUtc = snapshot.StartedUtc.AddSeconds(-1);

        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void Snapshot_RejectsDuplicateAnswerOptions()
    {
        var snapshot = CreateSnapshot();
        snapshot.Answers[0] = "AA";

        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void Snapshot_RejectsAnswerOptionNotPresentInQuestion()
    {
        var snapshot = CreateSnapshot();
        snapshot.Answers[0] = "Z";

        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void Snapshot_RejectsOutOfRangeFlaggedCheckedAndLockedIndices()
    {
        var snapshot = CreateSnapshot();
        snapshot.Flagged.Add(snapshot.QuestionOrder.Count);
        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));

        snapshot = CreateSnapshot();
        snapshot.Checked.Add(-1);
        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));

        snapshot = CreateSnapshot();
        snapshot.Locked.Add(snapshot.QuestionOrder.Count);
        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void Snapshot_RejectsInvalidRemainingDurationAndQuestionIndex()
    {
        var snapshot = CreateSnapshot();
        snapshot.RemainingSeconds = double.NaN;
        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));

        snapshot = CreateSnapshot();
        snapshot.QuestionOrder[0].QuestionIndex = 99;
        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void Snapshot_RejectsOutOfRangeQuestionPositions()
    {
        var snapshot = CreateSnapshot();
        snapshot.QuestionOrder[0].SectionIndex = 99;
        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void Snapshot_RejectsDuplicateQuestionPositions()
    {
        var snapshot = CreateSnapshot();
        snapshot.QuestionOrder[1] = new CandidateQuestionPosition
        {
            SectionIndex = snapshot.QuestionOrder[0].SectionIndex,
            QuestionIndex = snapshot.QuestionOrder[0].QuestionIndex
        };
        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void Snapshot_RejectsMultipleAnswersForSingleChoiceQuestion()
    {
        var snapshot = CreateSnapshot();
        snapshot.Answers[1] = "AB";
        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void RealExamSnapshot_RejectsMissingOrExtendedDeadline()
    {
        var snapshot = CreateSnapshot();
        snapshot.DeadlineUtc = null;
        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));

        snapshot = CreateSnapshot();
        snapshot.DeadlineUtc = snapshot.DeadlineUtc!.Value.AddMinutes(1);
        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
    }

    [Fact]
    public void Snapshot_RejectsDifferentOwnerExamOrVersion()
    {
        var snapshot = CreateSnapshot();
        Assert.False(snapshot.IsValidFor("another-candidate", "exam-42", 3, 45));
        Assert.False(snapshot.IsValidFor("candidate-17", "another-exam", 3, 45));
        Assert.False(snapshot.IsValidFor("candidate-17", "exam-42", 4, 45));
    }

    private static CandidateAttemptSnapshot CreateSnapshot()
    {
        var first = new Question
        {
            Id = "single-1",
            No = 1,
            Text = "Select the correct answer",
            Answer = 'B',
            Options = [new Option { Alphabet = 'A', Text = "Alpha" }, new Option { Alphabet = 'B', Text = "Beta" }]
        };
        var second = new Question
        {
            Id = "multi-1",
            No = 2,
            Text = "Select all correct answers",
            IsMultipleChoice = true,
            Answers = ['B', 'C'],
            Options = [new Option { Alphabet = 'A', Text = "Alpha" }, new Option { Alphabet = 'B', Text = "Beta" }, new Option { Alphabet = 'C', Text = "Gamma" }],
            ImageData = [1, 2, 3]
        };

        return new CandidateAttemptSnapshot
        {
            OwnerId = "candidate-17",
            ExamId = "exam-42",
            ExamVersion = 3,
            Sections =
            [
                new Section { Id = "section-a", Title = "A", Questions = [first] },
                new Section { Id = "section-b", Title = "B", Questions = [second] }
            ],
            QuestionOrder =
            [
                new CandidateQuestionPosition { SectionIndex = 1, QuestionIndex = 0 },
                new CandidateQuestionPosition { SectionIndex = 0, QuestionIndex = 0 }
            ],
            Answers = ["A", "B"],
            Flagged = [1],
            Checked = [0],
            Locked = [1],
            CurrentIndex = 1,
            StartedUtc = DateTimeOffset.Parse("2026-12-13T10:00:00Z"),
            DeadlineUtc = DateTimeOffset.Parse("2026-12-13T10:45:00Z"),
            RemainingSeconds = 2700
        };
    }

    private sealed class OptionComparer : IEqualityComparer<Option>
    {
        public static OptionComparer Instance { get; } = new();
        public bool Equals(Option? x, Option? y) =>
            x?.Alphabet == y?.Alphabet && x?.Text == y?.Text;
        public int GetHashCode(Option obj) => HashCode.Combine(obj.Alphabet, obj.Text);
    }
}
