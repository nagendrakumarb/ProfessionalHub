using OpenExamSuite.Creator.Engine.Models;
using OpenExamSuite.Creator.Engine.Services;
using OpenExamSuite.Shared;
using OpenExamSuite.Shared.Utilities;
using Xunit;

namespace OpenExamSuite.Creator.Engine.Tests;

public sealed class ImportIdentityRecoveryTests
{
    private static CreatorDocument CreateDocument() => new(new Reader(), new Writer());

    [Fact]
    public void ImportQuestions_PersistsImportIdentityThroughOefSaveAndReload()
    {
        var path = Path.Combine(Path.GetTempPath(), $"import-identity-{Guid.NewGuid():N}.oef");
        try
        {
            var document = CreateDocument();
            document.NewDocument();
            var section = document.AddSection("Imported");
            var draft = CreateDraft("docintel:source:record-7");

            var imported = document.ImportQuestions(section.Id, [draft]);
            Assert.Single(imported);
            Assert.Equal(draft.ImportIdentity, imported[0].Question!.ImportIdentity);
            Assert.True(document.Save(path).Success);

            var reopened = CreateDocument();
            Assert.True(reopened.Load(path).Success);
            Assert.Equal(draft.ImportIdentity,
                Assert.Single(reopened.Exam.Sections.SelectMany(s => s.Questions)).ImportIdentity);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ImportQuestions_ReplayAfterExamSaveDoesNotDuplicateAfterCrashWindow()
    {
        var path = Path.Combine(Path.GetTempPath(), $"import-replay-{Guid.NewGuid():N}.oef");
        try
        {
            var original = CreateDocument();
            original.NewDocument();
            var section = original.AddSection("Imported");
            var draft = CreateDraft("docintel:source:record-13");

            Assert.Single(original.ImportQuestions(section.Id, [draft]));
            // Simulates the exam being saved before the Task Center Imported status snapshot.
            Assert.True(original.Save(path).Success);

            var recovered = CreateDocument();
            Assert.True(recovered.Load(path).Success);
            var recoveredSection = recovered.Exam.Sections.Single();
            var sectionNode = recovered.Nodes[recoveredSection.Id];

            var replay = recovered.ImportQuestions(sectionNode.Id, [CreateDraft(draft.ImportIdentity)]);

            Assert.Empty(replay);
            Assert.Single(recoveredSection.Questions);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ImportQuestions_RestoresPreviouslyImportedQuestionAfterItWasDeleted()
    {
        var document = CreateDocument();
        document.NewDocument();
        var section = document.AddSection("Imported");
        var originalDraft = CreateDraft("docintel:source:record-deleted");

        var firstImport = document.ImportQuestions(section.Id, [originalDraft]);
        var importedQuestionId = Assert.Single(firstImport).Id;
        Assert.Single(section.Section!.Questions);

        document.DeleteNode(importedQuestionId);
        Assert.Empty(section.Section.Questions);

        var restored = document.ImportQuestions(
            section.Id,
            [CreateDraft(originalDraft.ImportIdentity)]);

        Assert.Single(restored);
        Assert.Single(section.Section.Questions);
        Assert.Equal(originalDraft.ImportIdentity, section.Section.Questions[0].ImportIdentity);
    }

    [Fact]
    public void ImportQuestions_DeduplicatesIdentitiesWithinSameBatchButKeepsManualQuestions()
    {
        var document = CreateDocument();
        document.NewDocument();
        var section = document.AddSection("Imported");
        var manual = CreateDraft(string.Empty);
        var first = CreateDraft("docintel:source:record-21");
        var repeated = CreateDraft(first.ImportIdentity);

        var imported = document.ImportQuestions(section.Id, [manual, first, repeated]);

        Assert.Equal(2, imported.Count);
        Assert.Equal(2, document.Exam.Sections.Single().Questions.Count);
        Assert.Single(document.Exam.Sections.Single().Questions,
            question => question.ImportIdentity == first.ImportIdentity);
        Assert.Single(document.Exam.Sections.Single().Questions,
            question => string.IsNullOrEmpty(question.ImportIdentity));
    }

    private static BulkQuestionDraft CreateDraft(string identity)
    {
        var draft = new BulkQuestionDraft
        {
            Text = "Imported question",
            Answer = "A",
            ImportIdentity = identity
        };
        draft.Options.Add(("A", "Yes"));
        draft.Options.Add(("B", "No"));
        return draft;
    }
}
