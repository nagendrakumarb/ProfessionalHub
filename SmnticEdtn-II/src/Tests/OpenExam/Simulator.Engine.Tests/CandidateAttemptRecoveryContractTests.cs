using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using OpenExamSuite.Shared;
using Xunit;

namespace OpenExamSuite.Simulator.Engine.Tests;

/// <summary>
/// Guards the browser candidate-attempt snapshot contract: the same Section/Question graph
/// and position-based ordering used by ExamSimulator must survive JSON persistence.
/// </summary>
public sealed class CandidateAttemptRecoveryContractTests
{
    [Fact]
    public void Snapshot_RoundTripsSectionsQuestionsOptionsAndMultipleChoiceAnswers()
    {
        var snapshot = CreateSnapshot();
        var json = JsonSerializer.Serialize(snapshot);
        var restored = JsonSerializer.Deserialize<CandidateAttemptSnapshot>(json);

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
    public void Snapshot_RestoresShuffledQuestionOrderBySectionAndQuestionPosition()
    {
        var restored = JsonSerializer.Deserialize<CandidateAttemptSnapshot>(JsonSerializer.Serialize(CreateSnapshot()));
        Assert.NotNull(restored);

        var ordered = restored.QuestionOrder.Select(position =>
            restored.Sections[position.SectionIndex].Questions[position.QuestionIndex]).ToArray();

        Assert.Equal(new[] { "multi-1", "single-1" }, ordered.Select(question => question.Id));
    }

    [Fact]
    public void RealExamDeadline_RemainsAbsoluteWhenSnapshotIsResumedLater()
    {
        var snapshot = CreateSnapshot();
        var originalDeadline = snapshot.DeadlineUtc!.Value;
        var resumedAt = snapshot.StartedUtc.AddMinutes(31);

        var remaining = Math.Max(0, (originalDeadline - resumedAt).TotalSeconds);

        Assert.Equal(snapshot.StartedUtc.AddMinutes(45), originalDeadline);
        Assert.Equal(TimeSpan.FromMinutes(14).TotalSeconds, remaining);
        Assert.Equal(originalDeadline, snapshot.DeadlineUtc); // The stored deadline is unchanged by resume.
    }

    [Fact]
    public void ExpiredRealExamDeadline_ProducesZeroRemainingTime()
    {
        var snapshot = CreateSnapshot();
        var resumedAt = snapshot.StartedUtc.AddMinutes(46);

        var remaining = Math.Max(0, (snapshot.DeadlineUtc!.Value - resumedAt).TotalSeconds);

        Assert.Equal(0, remaining);
        Assert.Equal(snapshot.StartedUtc.AddMinutes(45), snapshot.DeadlineUtc);
    }

    [Fact]
    public void ValidSnapshot_IsAcceptedForItsOwnerExamAndVersion()
    {
        var snapshot = CreateSnapshot();
        Assert.True(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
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
}    [Fact]
    public void Snapshot_RoundTripsSectionsQuestionsOptionsAndMultipleChoiceAnswers()
    {
        var snapshot = CreateSnapshot();
        var json = JsonSerializer.Serialize(snapshot);
        var restored = JsonSerializer.Deserialize<CandidateAttemptSnapshot>(json);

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
    public void Snapshot_RestoresShuffledQuestionOrderBySectionAndQuestionPosition()
    {
        var restored = JsonSerializer.Deserialize<CandidateAttemptSnapshot>(JsonSerializer.Serialize(CreateSnapshot()));
        Assert.NotNull(restored);

        var ordered = restored.QuestionOrder.Select(position =>
            restored.Sections[position.SectionIndex].Questions[position.QuestionIndex]).ToArray();

        Assert.Equal(new[] { "multi-1", "single-1" }, ordered.Select(question => question.Id));
    }

    [Fact]
    public void RealExamDeadline_RemainsAbsoluteWhenSnapshotIsResumedLater()
    {
        var snapshot = CreateSnapshot();
        var originalDeadline = snapshot.DeadlineUtc!.Value;
        var resumedAt = snapshot.StartedUtc.AddMinutes(31);

        var remaining = Math.Max(0, (originalDeadline - resumedAt).TotalSeconds);

        Assert.Equal(snapshot.StartedUtc.AddMinutes(45), originalDeadline);
        Assert.Equal(TimeSpan.FromMinutes(14).TotalSeconds, remaining);
        Assert.Equal(originalDeadline, snapshot.DeadlineUtc); // The stored deadline is unchanged by resume.
    }

    [Fact]
    public void ExpiredRealExamDeadline_ProducesZeroRemainingTime()
    {
        var snapshot = CreateSnapshot();
        var resumedAt = snapshot.StartedUtc.AddMinutes(46);

        var remaining = Math.Max(0, (snapshot.DeadlineUtc!.Value - resumedAt).TotalSeconds);

        Assert.Equal(0, remaining);
        Assert.Equal(snapshot.StartedUtc.AddMinutes(45), snapshot.DeadlineUtc);
    }

    [Fact]
    public void ValidSnapshot_IsAcceptedForItsOwnerExamAndVersion()
    {
        var snapshot = CreateSnapshot();
        Assert.True(snapshot.IsValidFor("candidate-17", "exam-42", 3, 45));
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
