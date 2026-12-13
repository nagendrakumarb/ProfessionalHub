using OmniAssert;
using System.Linq;
using Xunit;

namespace OpenExamSuite.Core.Tests;

public class ExamComposerTests
{
    private readonly ExamComposer _composer = new();

    private static Exam CreateExam()
    {
        return new Exam
        {
            Sections =
            [
                new Section
                {
                    Title = "Section A",
                    Questions =
                    [
                        new Question { No = 1, Text = "A1" },
                        new Question { No = 2, Text = "A2" }
                    ]
                },
                new Section
                {
                    Title = "Section B",
                    Questions =
                    [
                        new Question { No = 1, Text = "B1" },
                        new Question { No = 2, Text = "B2" },
                        new Question { No = 3, Text = "B3" }
                    ]
                }
            ]
        };
    }

    [Fact]
    public void SelectSections_ReturnsSelectedSectionsAndQuestions()
    {
        var exam = CreateExam();

        var result = _composer.SelectSections(exam, exam.Sections.Take(1));

        result.Sections.Count.Must().Be(1);
        result.Questions.Count.Must().Be(2);
        result.Sections[0].Title.Must().Be("Section A");
    }

    [Fact]
    public void SelectFixedQuestions_ExactCount_TakesFullSections()
    {
        var exam = CreateExam();

        var result = _composer.SelectFixedQuestions(exam, 2);

        result.Questions.Count.Must().Be(2);
        result.Sections.Count.Must().Be(1);
    }

    [Fact]
    public void SelectFixedQuestions_PartialSection_ClonesSectionWithTruncatedQuestions()
    {
        var exam = CreateExam();

        var result = _composer.SelectFixedQuestions(exam, 3);

        result.Questions.Count.Must().Be(3);
        result.Sections.Count.Must().Be(2);
        result.Sections[1].Questions.Count.Must().Be(1);
        result.Sections[1].Title.Must().Be("Section B");
        exam.Sections[1].Questions.Count.Must().Be(3);
    }

    [Fact]
    public void SelectFixedQuestions_CountExceedsTotal_TakesAll()
    {
        var exam = CreateExam();

        var result = _composer.SelectFixedQuestions(exam, 100);

        result.Questions.Count.Must().Be(5);
    }

    [Fact]
    public void SelectFixedQuestions_ZeroCount_ReturnsEmpty()
    {
        var exam = CreateExam();

        var result = _composer.SelectFixedQuestions(exam, 0);

        result.Questions.Count.Must().Be(0);
        result.Sections.Count.Must().Be(0);
    }

    [Fact]
    public void SelectFixedQuestions_SectionTotalsMatchQuestionCountForGrading()
    {
        var exam = CreateExam();

        var result = _composer.SelectFixedQuestions(exam, 3);

        result.Sections[0].Questions.Count.Must().Be(2);
        result.Sections[1].Questions.Count.Must().Be(1);
        result.Sections.Sum(s => s.Questions.Count).Must().Be(result.Questions.Count);
    }

    [Fact]
    public void SelectSections_PreservesQuestionBankScoringAndBlueprintMetadata()
    {
        var question = new Question
        {
            Id = "question-1",
            Pool = "Real Exam",
            Difficulty = "Advanced",
            QuestionType = "MultipleChoice",
            Objective = "Secure cloud resources",
            Tags = "cloud,security",
            Marks = 2.5,
            NegativeMarks = 0.75,
            IsActive = true,
            Text = "Choose the secure options",
            ImageData = [1, 2, 3],
            IsMultipleChoice = true,
            Answers = ['A', 'C'],
            Options =
            [
                new Option { Alphabet = 'A', Text = "First" },
                new Option { Alphabet = 'B', Text = "Second" },
                new Option { Alphabet = 'C', Text = "Third" }
            ]
        };
        var source = new Section
        {
            Id = "section-1",
            Title = "Security",
            BlueprintQuestionCount = 4,
            BlueprintWeightPercent = 35,
            FoundationalDifficultyPercent = 20,
            IntermediateDifficultyPercent = 30,
            AdvancedDifficultyPercent = 50,
            Questions = [question]
        };

        var result = _composer.SelectSections(new Exam(), [source]);

        var clonedSection = Xunit.Assert.Single(result.Sections);
        var clonedQuestion = Xunit.Assert.Single(result.Questions);
        Xunit.Assert.Equal(source.Id, clonedSection.Id);
        Xunit.Assert.Equal(source.BlueprintQuestionCount, clonedSection.BlueprintQuestionCount);
        Xunit.Assert.Equal(source.BlueprintWeightPercent, clonedSection.BlueprintWeightPercent);
        Xunit.Assert.Equal(source.FoundationalDifficultyPercent, clonedSection.FoundationalDifficultyPercent);
        Xunit.Assert.Equal(source.IntermediateDifficultyPercent, clonedSection.IntermediateDifficultyPercent);
        Xunit.Assert.Equal(source.AdvancedDifficultyPercent, clonedSection.AdvancedDifficultyPercent);
        Xunit.Assert.Equal(question.Id, clonedQuestion.Id);
        Xunit.Assert.Equal(question.Pool, clonedQuestion.Pool);
        Xunit.Assert.Equal(question.Difficulty, clonedQuestion.Difficulty);
        Xunit.Assert.Equal(question.QuestionType, clonedQuestion.QuestionType);
        Xunit.Assert.Equal(question.Objective, clonedQuestion.Objective);
        Xunit.Assert.Equal(question.Tags, clonedQuestion.Tags);
        Xunit.Assert.Equal(question.Marks, clonedQuestion.Marks);
        Xunit.Assert.Equal(question.NegativeMarks, clonedQuestion.NegativeMarks);
        Xunit.Assert.Equal(question.IsActive, clonedQuestion.IsActive);
        Xunit.Assert.Equal(question.ImageData, clonedQuestion.ImageData);
        Xunit.Assert.NotSame(question.ImageData, clonedQuestion.ImageData);
    }



    [Fact]
    public void SelectRandomQuestions_PreservesSectionBlueprintAndQuestionScoring()
    {
        var question = new Question
        {
            Id = "random-question",
            Pool = "Real Exam",
            Difficulty = "Advanced",
            Marks = 3.5,
            NegativeMarks = 0.75,
            Text = "Randomly selected"
        };
        var section = new Section
        {
            Id = "random-section",
            Title = "Advanced",
            BlueprintQuestionCount = 2,
            BlueprintWeightPercent = 60,
            FoundationalDifficultyPercent = 10,
            IntermediateDifficultyPercent = 20,
            AdvancedDifficultyPercent = 70,
            Questions = [question]
        };
        var exam = new Exam { Sections = [section] };

        var result = _composer.SelectRandomQuestions(exam, 1, 42);

        var selectedSection = Xunit.Assert.Single(result.Sections);
        var selectedQuestion = Xunit.Assert.Single(result.Questions);
        Xunit.Assert.Equal(section.Id, selectedSection.Id);
        Xunit.Assert.Equal(section.BlueprintQuestionCount, selectedSection.BlueprintQuestionCount);
        Xunit.Assert.Equal(section.BlueprintWeightPercent, selectedSection.BlueprintWeightPercent);
        Xunit.Assert.Equal(section.AdvancedDifficultyPercent, selectedSection.AdvancedDifficultyPercent);
        Xunit.Assert.Equal(question.Id, selectedQuestion.Id);
        Xunit.Assert.Equal(question.Marks, selectedQuestion.Marks);
        Xunit.Assert.Equal(question.NegativeMarks, selectedQuestion.NegativeMarks);
        Xunit.Assert.Equal(question.Pool, selectedQuestion.Pool);
        Xunit.Assert.Equal(question.Difficulty, selectedQuestion.Difficulty);
    }


}
