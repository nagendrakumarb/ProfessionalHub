using OpenExamSuite.Creator.Engine.Services;
using OpenExamSuite.Shared;
using OpenExamSuite.Shared.Utilities;
using Xunit;

namespace OpenExamSuite.Creator.Engine.Tests;

public class QuestionBankServiceTests
{
    private readonly QuestionBankService _service = new();

    [Fact]
    public void GetQuestions_ReturnsOnlyActiveQuestionsFromRequestedPoolWithTheirSection()
    {
        var practiceSection = new Section { Title = "Fundamentals" };
        var practice = new Question { Pool = QuestionBankService.PracticePool, Text = "Practice" };
        var inactivePractice = new Question
        {
            Pool = QuestionBankService.PracticePool,
            IsActive = false,
            Text = "Retired practice"
        };
        var realExam = new Question { Pool = QuestionBankService.RealExamPool, Text = "Assessment" };
        practiceSection.Questions.AddRange([practice, inactivePractice, realExam]);

        var exam = new Exam();
        exam.Sections.Add(practiceSection);

        var selected = _service.GetQuestions(exam, QuestionBankService.PracticePool);

        var entry = Assert.Single(selected);
        Assert.Same(practiceSection, entry.Section);
        Assert.Same(practice, entry.Question);
    }

    [Fact]
    public void GetSummary_CountsPoolMembershipAndInactiveQuestions()
    {
        var exam = new Exam();
        var section = new Section();
        section.Questions.AddRange(
        [
            new Question { Pool = QuestionBankService.PracticePool },
            new Question { Pool = QuestionBankService.PracticePool, IsActive = false },
            new Question { Pool = QuestionBankService.RealExamPool },
            new Question { Pool = QuestionBankService.UnassignedPool }
        ]);
        exam.Sections.Add(section);

        var summary = _service.GetSummary(exam);

        Assert.Equal(exam.Properties.ExamId, summary.ExamId);
        Assert.Equal(exam.Properties.QuestionBankId, summary.QuestionBankId);
        Assert.Equal(exam.Properties.QuestionBankVersion, summary.Version);
        Assert.Equal(4, summary.TotalQuestions);
        Assert.Equal(1, summary.ActivePracticeQuestions);
        Assert.Equal(1, summary.ActiveRealExamQuestions);
        Assert.Equal(1, summary.ActiveUnassignedQuestions);
        Assert.Equal(1, summary.InactiveQuestions);
    }

    [Fact]
    public void Validate_ReportsUnassignedQuestionsAndInvalidQuestionMetadata()
    {
        var duplicateId = Guid.NewGuid().ToString("N");
        var exam = new Exam();
        var section = new Section();
        section.Questions.AddRange(
        [
            new Question { Id = duplicateId, Pool = QuestionBankService.UnassignedPool },
            new Question
            {
                Id = duplicateId,
                Pool = "Unknown",
                Marks = -1,
                QuestionType = string.Empty
            }
        ]);
        exam.Sections.Add(section);

        var issues = _service.Validate(exam);

        Assert.Contains(issues, issue => issue.Code == "UnassignedQuestion");
        Assert.Contains(issues, issue => issue.Code == "DuplicateQuestionId");
        Assert.Contains(issues, issue => issue.Code == "InvalidPool");
        Assert.Contains(issues, issue => issue.Code == "InvalidMarks");
        Assert.Contains(issues, issue => issue.Code == "MissingQuestionType");
    }

    [Fact]
    public void ValidateForPublishing_RequiresValidPracticeAndRealExamPools()
    {
        var exam = new Exam();
        exam.Properties.RequiredPracticeAttempts = 2;
        var section = new Section { Title = "Networking" };
        section.Questions.Add(new Question
        {
            Pool = QuestionBankService.UnassignedPool,
            Text = "Unassigned question"
        });
        exam.Sections.Add(section);

        var issues = _service.ValidateForPublishing(exam);

        Assert.Contains(issues, issue => issue.Code == "UnassignedQuestion");
        Assert.Contains(issues, issue => issue.Code == "MissingRealExamQuestions");
        Assert.Contains(issues, issue => issue.Code == "MissingPracticeQuestions");
        Assert.Contains(issues, issue => issue.Code == "InsufficientOptions");
    }

    [Fact]
    public void ValidateForPublishing_AcceptsConfiguredActivePoolsAndValidQuestions()
    {
        var exam = new Exam();
        exam.Properties.ExamId = "publish-exam";
        exam.Properties.QuestionBankId = "publish-bank";
        var section = new Section { Id = "publish-section", Title = "Networking" };
        section.Questions.Add(CreatePublishableQuestion(QuestionBankService.PracticePool, "Practice"));
        section.Questions.Add(CreatePublishableQuestion(QuestionBankService.RealExamPool, "Assessment"));
        exam.Sections.Add(section);

        Assert.Empty(_service.ValidateForPublishing(exam));
    }

    private static Question CreatePublishableQuestion(string pool, string text)
    {
        var question = new Question { Id = Guid.NewGuid().ToString("N"), Pool = pool, Text = text };
        question.Options.AddRange(
        [
            new Option { Alphabet = 'A', Text = "Option A" },
            new Option { Alphabet = 'B', Text = "Option B" }
        ]);
        question.Answers = ['A'];
        question.Answer = 'A';
        return question;
    }

    [Fact]
    public void OefRoundTrip_PreservesQuestionBankIdentityAndClassification()
    {
        var path = Path.Combine(Path.GetTempPath(), $"oes-bank-{Guid.NewGuid():N}.oef");
        var exam = new Exam();
        exam.Properties.ExamId = "exam-stable-id";
        exam.Properties.QuestionBankId = "bank-stable-id";
        exam.Properties.QuestionBankVersion = 7;

        var section = new Section { Id = "section-stable-id", Title = "Cloud Concepts" };
        section.Questions.Add(new Question
        {
            Id = "question-stable-id",
            Pool = QuestionBankService.RealExamPool,
            Difficulty = "Advanced",
            QuestionType = "SingleChoice",
            Objective = "Describe cloud service models",
            Tags = "cloud,azure",
            Marks = 2.5,
            NegativeMarks = 0.5,
            IsActive = true,
            Text = "Which service model provides a managed runtime?"
        });
        exam.Sections.Add(section);

        try
        {
            var writer = new Writer();
            var write = writer.ToOef(exam, path);
            Assert.True(write.Success, write.Detail);

            var read = new Reader().FromOefFile(path);
            Assert.True(read.Success);
            Assert.NotNull(read.Exam);

            var restored = Assert.Single(Assert.Single(read.Exam!.Sections).Questions);
            Assert.Equal("exam-stable-id", read.Exam.Properties.ExamId);
            Assert.Equal("bank-stable-id", read.Exam.Properties.QuestionBankId);
            Assert.Equal(7, read.Exam.Properties.QuestionBankVersion);
            Assert.Equal("section-stable-id", read.Exam.Sections[0].Id);
            Assert.Equal("question-stable-id", restored.Id);
            Assert.Equal(QuestionBankService.RealExamPool, restored.Pool);
            Assert.Equal("Advanced", restored.Difficulty);
            Assert.Equal("Describe cloud service models", restored.Objective);
            Assert.Equal("cloud,azure", restored.Tags);
            Assert.Equal(2.5, restored.Marks);
            Assert.Equal(0.5, restored.NegativeMarks);
            Assert.True(restored.IsActive);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void OefRead_AssignsStableDefaultsWhenOptionalBankFieldsAreAbsent()
    {
        var path = Path.Combine(Path.GetTempPath(), $"oes-bank-optional-{Guid.NewGuid():N}.oef");
        var exam = new Exam();
        exam.Properties.ExamId = string.Empty;
        exam.Properties.QuestionBankId = string.Empty;
        exam.Properties.QuestionBankVersion = 0;
        var section = new Section { Id = string.Empty, Title = "Networking" };
        section.Questions.Add(new Question
        {
            Id = string.Empty,
            Pool = string.Empty,
            QuestionType = string.Empty,
            Text = "What is an IP address?"
        });
        exam.Sections.Add(section);

        try
        {
            Assert.True(new Writer().ToOef(exam, path).Success);

            var firstRead = new Reader().FromOefFile(path);
            var secondRead = new Reader().FromOefFile(path);
            Assert.True(firstRead.Success);
            Assert.True(secondRead.Success);

            var firstQuestion = Assert.Single(Assert.Single(firstRead.Exam!.Sections).Questions);
            var secondQuestion = Assert.Single(Assert.Single(secondRead.Exam!.Sections).Questions);
            Assert.False(string.IsNullOrWhiteSpace(firstRead.Exam.Properties.ExamId));
            Assert.False(string.IsNullOrWhiteSpace(firstRead.Exam.Properties.QuestionBankId));
            Assert.Equal(1, firstRead.Exam.Properties.QuestionBankVersion);
            Assert.Equal(firstRead.Exam.Properties.ExamId, secondRead.Exam!.Properties.ExamId);
            Assert.Equal(firstRead.Exam.Properties.QuestionBankId, secondRead.Exam.Properties.QuestionBankId);
            Assert.Equal(firstRead.Exam.Sections[0].Id, secondRead.Exam.Sections[0].Id);
            Assert.Equal(firstQuestion.Id, secondQuestion.Id);
            Assert.Equal(QuestionBankService.UnassignedPool, firstQuestion.Pool);
            Assert.Equal("SingleChoice", firstQuestion.QuestionType);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void JsonRead_NormalizesExplicitNullOptionalCollectionsAndValues()
    {
        const string json = """
            {
              "Properties": {
                "BlueprintAllocationMode": null
              },
              "Sections": [
                null,
                {
                  "Id": null,
                  "Title": null,
                  "Questions": [
                    null,
                    {
                      "Id": null,
                      "Text": null,
                      "Pool": null,
                      "Difficulty": null,
                      "QuestionType": null,
                      "Objective": null,
                      "Tags": null,
                      "Answers": null,
                      "Options": [null],
                      "Explanation": null
                    },
                    null
                  ]
                }
              ]
            }
            """;
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));

        var result = new Reader().FromJson(stream);

        Assert.True(result.Success);
        var section = Assert.Single(result.Exam!.Sections);
        var question = Assert.Single(section.Questions);
        Assert.False(string.IsNullOrWhiteSpace(result.Exam.Properties.ExamId));
        Assert.False(string.IsNullOrWhiteSpace(result.Exam.Properties.QuestionBankId));
        Assert.Equal(ExamBlueprintService.QuestionCountMode, result.Exam.Properties.BlueprintAllocationMode);
        Assert.False(string.IsNullOrWhiteSpace(section.Id));
        Assert.False(string.IsNullOrWhiteSpace(question.Id));
        Assert.Equal(QuestionBankService.UnassignedPool, question.Pool);
        Assert.Equal("Intermediate", question.Difficulty);
        Assert.Equal("SingleChoice", question.QuestionType);
        Assert.Empty(question.Answers);
        Assert.Empty(question.Options);
    }

    [Fact]
    public void DuplicateQuestion_PreservesBankClassificationButCreatesANewQuestionIdentity()
    {
        var document = new CreatorDocument(new Reader(), new Writer());
        document.NewDocument();
        var section = document.AddSection("Identity and access");
        var originalNode = document.AddQuestion(section.Id);
        document.UpdateQuestionBankMetadata(
            originalNode.Id,
            QuestionBankService.RealExamPool,
            "Advanced",
            "SingleChoice",
            "Manage identities",
            "identity,security",
            3,
            true,
            0.5);

        document.DuplicateNode(originalNode.Id);

        var questions = document.Exam.Sections.Single().Questions;
        Assert.Equal(2, questions.Count);
        var original = questions[0];
        var duplicate = questions[1];

        Assert.NotEqual(original.Id, duplicate.Id);
        Assert.Equal(original.Pool, duplicate.Pool);
        Assert.Equal(original.Difficulty, duplicate.Difficulty);
        Assert.Equal(original.QuestionType, duplicate.QuestionType);
        Assert.Equal(original.Objective, duplicate.Objective);
        Assert.Equal(original.Tags, duplicate.Tags);
        Assert.Equal(original.Marks, duplicate.Marks);
        Assert.Equal(original.NegativeMarks, duplicate.NegativeMarks);
        Assert.Equal(original.IsActive, duplicate.IsActive);
    }

    [Fact]
    public void Save_IncrementsBankVersionOnceForMultipleQuestionChanges()
    {
        var path = Path.Combine(Path.GetTempPath(), $"oes-bank-version-{Guid.NewGuid():N}.oef");
        try
        {
            var document = new CreatorDocument(new Reader(), new Writer());
            document.NewDocument();
            Assert.Equal(1, document.Exam.Properties.QuestionBankVersion);
            Assert.True(document.Save(path).Success);

            var section = document.AddSection("Networking");
            var question = document.AddQuestion(section.Id);
            document.UpdateQuestionBankMetadata(
                question.Id,
                QuestionBankService.PracticePool,
                "Intermediate",
                "SingleChoice",
                "Configure networking",
                "networking",
                2,
                true);

            Assert.True(document.Save().Success);
            Assert.Equal(2, document.Exam.Properties.QuestionBankVersion);

            Assert.True(document.Save().Success);
            Assert.Equal(2, document.Exam.Properties.QuestionBankVersion);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void Save_DoesNotIncrementBankVersionForExamPropertiesOnly()
    {
        var path = Path.Combine(Path.GetTempPath(), $"oes-properties-version-{Guid.NewGuid():N}.oef");
        try
        {
            var document = new CreatorDocument(new Reader(), new Writer());
            document.NewDocument();
            Assert.True(document.Save(path).Success);

            var current = document.Exam.Properties;
            document.UpdateExamProperties(new Properties
            {
                Title = "Updated title",
                Code = current.Code,
                Instructions = current.Instructions,
                Passmark = current.Passmark,
                TimeLimit = current.TimeLimit,
                HideAnswers = current.HideAnswers,
                Version = current.Version,
                ExamId = current.ExamId,
                QuestionBankId = current.QuestionBankId,
                QuestionBankVersion = current.QuestionBankVersion,
                ProviderId = current.ProviderId,
                ProviderName = current.ProviderName
            });

            Assert.True(document.Save().Success);
            Assert.Equal(1, document.Exam.Properties.QuestionBankVersion);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void Save_AfterUndoingSavedBankChange_UsesNextVersionInsteadOfReusingOldVersion()
    {
        var path = Path.Combine(Path.GetTempPath(), $"oes-bank-undo-version-{Guid.NewGuid():N}.oef");
        try
        {
            var document = new CreatorDocument(new Reader(), new Writer());
            document.NewDocument();
            Assert.True(document.Save(path).Success);

            document.AddSection("Security");
            Assert.True(document.Save().Success);
            Assert.Equal(2, document.Exam.Properties.QuestionBankVersion);

            document.Undo();
            Assert.Equal(2, document.Exam.Properties.QuestionBankVersion);
            Assert.True(document.Save().Success);
            Assert.Equal(3, document.Exam.Properties.QuestionBankVersion);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void WriteRecoveryCopy_UsesNextBankVersionWithoutChangingOpenDocument()
    {
        var originalPath = Path.Combine(Path.GetTempPath(), $"oes-bank-original-{Guid.NewGuid():N}.oef");
        var recoveryPath = Path.Combine(Path.GetTempPath(), $"oes-bank-recovery-{Guid.NewGuid():N}.oef");
        try
        {
            var document = new CreatorDocument(new Reader(), new Writer());
            document.NewDocument();
            Assert.True(document.Save(originalPath).Success);

            document.AddSection("Data");
            Assert.Equal(1, document.Exam.Properties.QuestionBankVersion);
            Assert.True(document.WriteRecoveryCopy(recoveryPath));

            Assert.Equal(1, document.Exam.Properties.QuestionBankVersion);
            var recovered = new Reader().FromOefFile(recoveryPath);
            Assert.True(recovered.Success);
            Assert.Equal(2, recovered.Exam!.Properties.QuestionBankVersion);
        }
        finally
        {
            if (File.Exists(originalPath))
                File.Delete(originalPath);
            if (File.Exists(recoveryPath))
                File.Delete(recoveryPath);
        }
    }

    [Fact]
    public void MoveAndReorderQuestions_PreserveQuestionBankClassificationAndIdentity()
    {
        var document = new CreatorDocument(new Reader(), new Writer());
        document.NewDocument();
        var firstSection = document.AddSection("Fundamentals");
        var secondSection = document.AddSection("Advanced");
        var first = document.AddQuestion(firstSection.Id);
        var second = document.AddQuestion(firstSection.Id);
        document.AddQuestion(firstSection.Id);

        document.UpdateQuestionBankMetadata(
            first.Id, QuestionBankService.RealExamPool, "Advanced", "SingleChoice",
            "Security", "identity,access", 4, true);
        document.UpdateQuestionBankMetadata(
            second.Id, QuestionBankService.PracticePool, "Foundational", "MultipleChoice",
            "Networking", "tcp,ip", 2, false);

        document.MoveQuestion(first.Id, secondSection.Id, 0);
        document.ReorderQuestion(second.Id, 1);

        var moved = document.Exam.Sections[1].Questions.Single();
        var reordered = document.Exam.Sections[0].Questions[1];

        Assert.Equal(first.Id, moved.Id);
        Assert.Equal(QuestionBankService.RealExamPool, moved.Pool);
        Assert.Equal("Advanced", moved.Difficulty);
        Assert.Equal("Security", moved.Objective);
        Assert.Equal("identity,access", moved.Tags);
        Assert.Equal(4, moved.Marks);
        Assert.True(moved.IsActive);

        Assert.Equal(second.Id, reordered.Id);
        Assert.Equal(QuestionBankService.PracticePool, reordered.Pool);
        Assert.Equal("Foundational", reordered.Difficulty);
        Assert.Equal("Networking", reordered.Objective);
        Assert.Equal("tcp,ip", reordered.Tags);
        Assert.Equal(2, reordered.Marks);
        Assert.False(reordered.IsActive);
    }

    [Fact]
    public void DuplicateSection_CreatesNewQuestionIdentitiesAndPreservesClassification()
    {
        var document = new CreatorDocument(new Reader(), new Writer());
        document.NewDocument();
        var section = document.AddSection("Security");
        document.UpdateSectionBlueprint(section.Id, 3, 40, 50, 25, 25);
        var question = document.AddQuestion(section.Id);
        document.UpdateQuestionBankMetadata(
            question.Id, QuestionBankService.RealExamPool, "Advanced", "SingleChoice",
            "Identity", "iam,security", 3, true, 0.5);

        document.DuplicateNode(section.Id);

        var original = document.Exam.Sections[0].Questions.Single();
        var duplicate = document.Exam.Sections[1].Questions.Single();
        Assert.NotEqual(original.Id, duplicate.Id);
        Assert.Equal(original.Pool, duplicate.Pool);
        Assert.Equal(original.Difficulty, duplicate.Difficulty);
        Assert.Equal(original.QuestionType, duplicate.QuestionType);
        Assert.Equal(original.Objective, duplicate.Objective);
        Assert.Equal(original.Tags, duplicate.Tags);
        Assert.Equal(original.Marks, duplicate.Marks);
        Assert.Equal(original.NegativeMarks, duplicate.NegativeMarks);
        Assert.Equal(original.IsActive, duplicate.IsActive);
        Assert.Equal(3, document.Exam.Sections[1].BlueprintQuestionCount);
        Assert.Equal(40, document.Exam.Sections[1].BlueprintWeightPercent);
        Assert.Equal(50, document.Exam.Sections[1].FoundationalDifficultyPercent);
        Assert.Equal(25, document.Exam.Sections[1].IntermediateDifficultyPercent);
        Assert.Equal(25, document.Exam.Sections[1].AdvancedDifficultyPercent);
    }

    [Fact]
    public void Blueprint_AllocatesQuestionCountsPerSectionAndValidatesAvailableQuestions()
    {
        var exam = new Exam();
        var first = new Section { Id = "s1", Title = "Fundamentals", BlueprintQuestionCount = 2 };
        var second = new Section { Id = "s2", Title = "Security", BlueprintQuestionCount = 1 };
        first.Questions.AddRange(Enumerable.Range(0, 2).Select(_ => new Question { Pool = QuestionBankService.RealExamPool }));
        second.Questions.Add(new Question { Pool = QuestionBankService.RealExamPool });
        exam.Sections.AddRange([first, second]);

        var service = new ExamBlueprintService();
        var allocations = service.GetAllocations(exam);

        Assert.Equal(new[] { 2, 1 }, allocations.Select(item => item.TargetQuestionCount));
        Assert.Empty(service.Validate(exam));

        second.Questions.Clear();
        Assert.Contains(service.Validate(exam), issue => issue.Code == "InsufficientSectionQuestions");
    }

    [Fact]
    public void Blueprint_UsesLargestRemainderForWeightedAllocation()
    {
        var exam = new Exam
        {
            Properties =
            {
                BlueprintAllocationMode = ExamBlueprintService.WeightMode,
                BlueprintQuestionCount = 7
            }
        };
        var sections = new[]
        {
            new Section { Id = "s1", Title = "A", BlueprintWeightPercent = 50 },
            new Section { Id = "s2", Title = "B", BlueprintWeightPercent = 30 },
            new Section { Id = "s3", Title = "C", BlueprintWeightPercent = 20 }
        };
        foreach (var section in sections)
        {
            section.Questions.AddRange(Enumerable.Range(0, 7)
                .Select(_ => new Question { Pool = QuestionBankService.RealExamPool }));
            exam.Sections.Add(section);
        }

        var service = new ExamBlueprintService();
        var allocations = service.GetAllocations(exam);

        Assert.Equal(new[] { 4, 2, 1 }, allocations.Select(item => item.TargetQuestionCount));
        Assert.Empty(service.Validate(exam));
        Assert.Equal(7, allocations.Sum(item => item.TargetQuestionCount));
    }
 
    [Fact]
    public void Blueprint_RejectsNonFiniteAndOutOfRangeSectionWeights()
    {
        var exam = new Exam
        {
            Properties =
            {
                BlueprintAllocationMode = ExamBlueprintService.WeightMode,
                BlueprintQuestionCount = 10
            }
        };
        exam.Sections.Add(new Section { Id = "s1", BlueprintWeightPercent = double.NaN });
        exam.Sections.Add(new Section { Id = "s2", BlueprintWeightPercent = 110 });

        var issues = new ExamBlueprintService().Validate(exam);

        Assert.Contains(issues, issue => issue.Code == "InvalidBlueprintWeight");
        Assert.Contains(issues, issue => issue.Code == "InvalidBlueprintWeightTotal");
    }

    [Fact]
    public void Blueprint_ValidatesDifficultyMixAndAvailableQuestionsPerSection()
    {
        var exam = new Exam();
        var section = new Section
        {
            Id = "difficulty-section",
            Title = "Cloud",
            BlueprintQuestionCount = 4,
            FoundationalDifficultyPercent = 50,
            IntermediateDifficultyPercent = 25,
            AdvancedDifficultyPercent = 25
        };
        section.Questions.AddRange(
        [
            new Question { Pool = QuestionBankService.RealExamPool, Difficulty = "Foundational" },
            new Question { Pool = QuestionBankService.RealExamPool, Difficulty = "Foundational" },
            new Question { Pool = QuestionBankService.RealExamPool, Difficulty = "Intermediate" },
            new Question { Pool = QuestionBankService.RealExamPool, Difficulty = "Advanced" }
        ]);
        exam.Sections.Add(section);

        Assert.Empty(new ExamBlueprintService().Validate(exam));

        section.Questions.RemoveAt(3);
        Assert.Contains(new ExamBlueprintService().Validate(exam),
            issue => issue.Code == "InsufficientDifficultyQuestions");
    }

    [Fact]
    public void Blueprint_RejectsDifficultyPercentagesThatDoNotTotalOneHundred()
    {
        var exam = new Exam();
        exam.Sections.Add(new Section
        {
            Id = "difficulty-section",
            FoundationalDifficultyPercent = 50,
            IntermediateDifficultyPercent = 25,
            AdvancedDifficultyPercent = 10
        });

        Assert.Contains(new ExamBlueprintService().Validate(exam),
            issue => issue.Code == "InvalidDifficultyWeightTotal");
    }

    [Fact]
    public void Blueprint_RejectsNonFiniteDifficultyPercentages()
    {
        var exam = new Exam();
        exam.Sections.Add(new Section
        {
            Id = "difficulty-section",
            FoundationalDifficultyPercent = double.NaN
        });

        Assert.Contains(new ExamBlueprintService().Validate(exam),
            issue => issue.Code == "InvalidDifficultyWeight");
    }

    [Fact]
    public void Validate_RejectsNonFiniteQuestionMarksAndDeductions()
    {
        var exam = new Exam();
        var section = new Section { Id = "finite-marks" };
        section.Questions.AddRange(
        [
            new Question
            {
                Id = "nan-marks",
                Pool = QuestionBankService.PracticePool,
                Marks = double.NaN,
                NegativeMarks = double.PositiveInfinity
            },
            new Question
            {
                Id = "out-of-range-marks",
                Pool = QuestionBankService.RealExamPool,
                Marks = 101,
                NegativeMarks = 101
            }
        ]);
        exam.Sections.Add(section);

        var issues = _service.Validate(exam);

        Assert.Contains(issues, issue => issue.Code == "InvalidMarks");
        Assert.Contains(issues, issue => issue.Code == "InvalidNegativeMarks");
    }

    [Fact]
    public void OefRoundTrip_PreservesExamBlueprintAndSectionAllocations()
    {
        var path = Path.Combine(Path.GetTempPath(), $"oes-blueprint-{Guid.NewGuid():N}.oef");
        var exam = new Exam();
        exam.Properties.BlueprintAllocationMode = ExamBlueprintService.WeightMode;
        exam.Properties.BlueprintQuestionCount = 25;
        exam.Sections.Add(new Section
        {
            Id = "blueprint-section",
            Title = "Security",
            BlueprintQuestionCount = 7,
            BlueprintWeightPercent = 40,
            FoundationalDifficultyPercent = 50,
            IntermediateDifficultyPercent = 25,
            AdvancedDifficultyPercent = 25
        });

        try
        {
            Assert.True(new Writer().ToOef(exam, path).Success);
            var read = new Reader().FromOefFile(path);

            Assert.True(read.Success);
            Assert.Equal(ExamBlueprintService.WeightMode, read.Exam!.Properties.BlueprintAllocationMode);
            Assert.Equal(25, read.Exam.Properties.BlueprintQuestionCount);
            var section = Assert.Single(read.Exam.Sections);
            Assert.Equal("blueprint-section", section.Id);
            Assert.Equal(7, section.BlueprintQuestionCount);
            Assert.Equal(40, section.BlueprintWeightPercent);
            Assert.Equal(50, section.FoundationalDifficultyPercent);
            Assert.Equal(25, section.IntermediateDifficultyPercent);
            Assert.Equal(25, section.AdvancedDifficultyPercent);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void Blueprint_RejectsWeightsThatDoNotTotalOneHundredPercent()
    {
        var exam = new Exam
        {
            Properties =
            {
                BlueprintAllocationMode = ExamBlueprintService.WeightMode,
                BlueprintQuestionCount = 10
            }
        };
        exam.Sections.Add(new Section { BlueprintWeightPercent = 60 });
        exam.Sections.Add(new Section { BlueprintWeightPercent = 30 });

        Assert.Contains(new ExamBlueprintService().Validate(exam),
            issue => issue.Code == "InvalidBlueprintWeightTotal");
    }


    [Fact]
    public void Blueprint_DefaultQuestionCountValidatesDifficultyMixAgainstAllRealExamQuestions()
    {
        var section = new Section
        {
            Id = "default-target",
            Title = "Cloud",
            FoundationalDifficultyPercent = 50,
            IntermediateDifficultyPercent = 0,
            AdvancedDifficultyPercent = 50
        };
        section.Questions.AddRange(
        [
            new Question { Pool = QuestionBankService.RealExamPool, Difficulty = "Foundational" },
            new Question { Pool = QuestionBankService.RealExamPool, Difficulty = "Intermediate" }
        ]);
        var exam = new Exam();
        exam.Sections.Add(section);

        var service = new ExamBlueprintService();

        var allocation = Assert.Single(service.GetAllocations(exam));
        Assert.Equal(2, allocation.TargetQuestionCount);
        Assert.Contains(service.Validate(exam), issue => issue.Code == "InsufficientDifficultyQuestions");
    }



    [Fact]
    public void ValidateForPublishing_RejectsOutOfRangePassMarkAndZeroMarkRealExamQuestions()
    {
        var exam = new Exam();
        exam.Properties.ExamId = "exam";
        exam.Properties.QuestionBankId = "bank";
        exam.Properties.Passmark = 1001;
        var section = new Section { Id = "section", Title = "Assessment" };
        section.Questions.Add(CreatePublishableQuestion(QuestionBankService.PracticePool, "Practice"));
        section.Questions.Add(CreatePublishableQuestion(QuestionBankService.RealExamPool, "Unscored real question"));
        section.Questions[1].Marks = 0;
        exam.Sections.Add(section);

        var issues = _service.ValidateForPublishing(exam);

        Assert.Contains(issues, issue => issue.Code == "InvalidPassMark");
        Assert.Contains(issues, issue => issue.Code == "NonPositiveRealExamMarks");
    }


}
