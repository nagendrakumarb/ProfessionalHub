using OmniFlow.MAF.Agents.ExamAuthoring;
using OmniFlow.MAF.Agents.Retrieval;

namespace OmniFlow.MAF.Agents.Tests;

public sealed class ExamQuestionSetDraftValidatorTests
{
    [Fact]
    public void Validate_AcceptsFourOptionQuestionWithKnownEvidence()
    {
        ExamQuestionSetDraft draft = ValidDraft();

        ExamQuestionSetDraftValidator.Validate(draft, 1, [new RagCitation("S1", "policy.txt", 0, 20, "chunk-1")]);
    }

    [Fact]
    public void Validate_RejectsCitationNotInRetrievedSources()
    {
        ExamQuestionSetDraft draft = ValidDraft();
        draft.Questions[0].SourceCitationIds = ["S9"];

        Assert.Throws<InvalidDataException>(() =>
            ExamQuestionSetDraftValidator.Validate(draft, 1, [new RagCitation("S1", "policy.txt", 0, 20, "chunk-1")]));
    }

    [Fact]
    public void Validate_RejectsQuestionCountMismatch()
    {
        Assert.Throws<InvalidDataException>(() =>
            ExamQuestionSetDraftValidator.Validate(ValidDraft(), 2,
                [new RagCitation("S1", "policy.txt", 0, 20, "chunk-1")]));
    }

    private static ExamQuestionSetDraft ValidDraft() => new()
    {
        Title = "Employee Leave",
        Section = "Leave Requests",
        Questions =
        [
            new ExamQuestionDraft
            {
                Text = "Who approves the request?",
                LearningObjective = "Identify the approval role",
                Difficulty = "Easy",
                Options =
                [
                    new ExamOptionDraft { Key = "A", Text = "The manager" },
                    new ExamOptionDraft { Key = "B", Text = "A coworker" },
                    new ExamOptionDraft { Key = "C", Text = "A customer" },
                    new ExamOptionDraft { Key = "D", Text = "No one" },
                ],
                CorrectOption = "A",
                Explanation = "The policy states that the manager approves leave requests.",
                SourceCitationIds = ["S1"],
            },
        ],
    };
}
