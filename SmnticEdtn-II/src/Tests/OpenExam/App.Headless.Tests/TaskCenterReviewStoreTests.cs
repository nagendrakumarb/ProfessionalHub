using OpenExamSuite.Creator.Engine.Services;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Creator.ViewModels;
using OpenExamSuite.Shared.Utilities;
using Xunit;

namespace OpenExamSuite.App.Headless.Tests;

public sealed class TaskCenterReviewStoreTests
{
    [Fact]
    public void SelectedImportCandidates_IncludeStaleImportedDraftAndDocumentRestoresOnlyMissingQuestion()
    {
        var document = new CreatorDocument(new Reader(), new Writer());
        document.NewDocument();
        var section = document.AddSection("Imported");

        const string deletedIdentity = "docintel:source:record-deleted";
        const string remainingIdentity = "docintel:source:record-remaining";
        var deletedDraft = new BulkQuestionDraft
        {
            SourceName = "source.pdf",
            SourceIndex = 1,
            Text = "Question to restore",
            ImportIdentity = deletedIdentity
        };
        var remainingDraft = new BulkQuestionDraft
        {
            SourceName = "source.pdf",
            SourceIndex = 2,
            Text = "Question that remains",
            ImportIdentity = remainingIdentity
        };
        Assert.Equal(2, document.ImportQuestions(section.Id, [deletedDraft, remainingDraft]).Count);

        var deletedNode = document.Nodes.Values.Single(node =>
            node.Question?.ImportIdentity == deletedIdentity);
        document.DeleteNode(deletedNode.Id);

        // Both review statuses may be stale at click time. The document's persisted
        // identities are authoritative: restore the deleted question and skip the one
        // that is still present, without duplicating it.
        var deletedItem = CreateImportedReviewItem(deletedDraft, "record-deleted");
        var remainingItem = CreateImportedReviewItem(remainingDraft, "record-remaining");
        var selected = WorkspaceViewModel.GetSelectedImportCandidates([deletedItem, remainingItem]);

        Assert.Equal(2, selected.Count);
        var imported = document.ImportQuestions(section.Id, selected.Select(item => item.Draft));

        Assert.Single(imported);
        var questions = document.Exam.Sections.Single().Questions;
        Assert.Equal(2, questions.Count);
        Assert.Single(questions, question => question.ImportIdentity == deletedIdentity);
        Assert.Single(questions, question => question.ImportIdentity == remainingIdentity);
    }

    private static TaskCenterQuestionItem CreateImportedReviewItem(
        BulkQuestionDraft draft,
        string recordId)
    {
        var record = new DocumentImportRecord(
            draft.SourceIndex, draft.Text, false, [], [], [], $"Question {draft.SourceIndex}")
        {
            RecordId = recordId
        };
        return new TaskCenterQuestionItem(recordId, record, draft)
        {
            Status = TaskCenterQuestionStatus.Imported,
            IsSelected = true
        };
    }

    [Fact]
    public void ReviewItem_UsesSequentialDisplayNumberAndRefreshesEditableSummary()
    {
        var record = new DocumentImportRecord(1, "raw extraction", true, [], [], [], "Page 1")
        {
            RecordId = "record-display-test"
        };
        var draft = new BulkQuestionDraft
        {
            SourceName = "source.pdf",
            SourceIndex = 1,
            Text = "First extracted wording"
        };
        var item = new TaskCenterQuestionItem(record.RecordId, record, draft)
        {
            DisplayNumber = 7
        };

        Assert.Equal("Question 007 · Needs review", item.ListTitle);
        Assert.Equal("First extracted wording", item.ListSummary);

        draft.Text = "Corrected question wording";
        item.NotifyDraftChanged();

        Assert.Equal("Corrected question wording", item.ListSummary);
    }

    [Fact]
    public void SaveAndLoad_RestoresEditedDraftStatusAndImageAssociation()
    {
        var root = Path.Combine(Path.GetTempPath(), "creator-review-tests", Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "source.pdf");
        Directory.CreateDirectory(root);
        File.WriteAllText(source, "original source");
        try
        {
            var store = new TaskCenterReviewStore(Path.Combine(root, "review-cache"));
            var record = new DocumentImportRecord(
                3, "Extracted question", true, ["Original option"], ["A"],
                ["Original explanation"], "Page 2")
            {
                RecordId = "stable-record-3",
                RawJson = """{"record_id":"stable-record-3","representation":"combined","text":"Extracted question","images":[{"id":"python-image-1","data_base64":"AQID"}]}""",
                Images = [new ImportedQuestionImage(
                    [1, 2, 3], ImportImageTarget.Question, SourcePage: 2, SourceRegion: "python-image-1")]
            };
            var draft = new BulkQuestionDraft
            {
                SourceName = source,
                SourceIndex = 3,
                Text = "User corrected question",
                Topic = "Algebra",
                Answer = "B",
                Explanation = "User explanation",
                SourceLocation = "Page 2",
                RequiresHumanReview = false
            };
            draft.Options.Add(("A", "Corrected option"));
            draft.Images.Add(new ImportedQuestionImage(
                [1, 2, 3], ImportImageTarget.Question, SourceRegion: "image-2"));
            var item = new TaskCenterQuestionItem(record.RecordId, record, draft)
            {
                Status = TaskCenterQuestionStatus.Reviewed,
                IsSelected = false
            };

            store.Save(source, [item]);
            var reopenedStore = new TaskCenterReviewStore(Path.Combine(root, "review-cache"));
            var restored = Assert.Single(reopenedStore.Load(source));

            Assert.Equal("stable-record-3", restored.RecordId);
            Assert.Equal(record.RawJson, restored.Record.RawJson);
            Assert.Equal(new byte[] { 1, 2, 3 }, Assert.Single(restored.Record.Images).Data);
            Assert.Equal(2, restored.Record.Images[0].SourcePage);
            Assert.Equal("python-image-1", restored.Record.Images[0].SourceRegion);
            Assert.Equal(TaskCenterQuestionStatus.Reviewed, restored.Status);
            Assert.False(restored.IsSelected);
            Assert.Equal("User corrected question", restored.Draft.Text);
            Assert.Equal("Algebra", restored.Draft.Topic);
            Assert.Equal("B", restored.Draft.Answer);
            Assert.Equal(("A", "Corrected option"), Assert.Single(restored.Draft.Options));
            Assert.Equal(new byte[] { 1, 2, 3 }, Assert.Single(restored.Draft.Images).Data);
            Assert.Equal("image-2", restored.Draft.Images[0].SourceRegion);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void SaveAndLoad_PreservesVisualOnlyQuestionForHumanReview()
    {
        var root = Path.Combine(Path.GetTempPath(), "creator-review-tests", Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "visual-source.pdf");
        Directory.CreateDirectory(root);
        File.WriteAllText(source, "visual source");
        try
        {
            var store = new TaskCenterReviewStore(Path.Combine(root, "review-cache"));
            var record = new DocumentImportRecord(13, string.Empty, true, [], [], [], "Page 13")
            {
                RecordId = "visual-record-13",
                Representation = "visual_only",
                ReviewReasons = ["Original visual retained; human interpretation required."],
                BoundaryConfidence = "finalized_at_end_of_document"
            };
            var draft = new BulkQuestionDraft
            {
                SourceName = source,
                SourceIndex = 13,
                Text = string.Empty,
                SourceLocation = "Page 13",
                RequiresHumanReview = true
            };
            var imageBytes = new byte[] { 9, 8, 7, 6 };
            draft.Images.Add(new ImportedQuestionImage(
                imageBytes, ImportImageTarget.Question, SourcePage: 13, SourceRegion: "figure-13"));
            store.Save(source, [new TaskCenterQuestionItem(record.RecordId, record, draft)]);

            var restored = Assert.Single(new TaskCenterReviewStore(Path.Combine(root, "review-cache")).Load(source));
            Assert.Empty(restored.Draft.Text);
            Assert.True(restored.Draft.RequiresHumanReview);
            Assert.Equal("visual_only", restored.Record.Representation);
            Assert.Equal("finalized_at_end_of_document", restored.Record.BoundaryConfidence);
            Assert.Equal("Original visual retained; human interpretation required.", Assert.Single(restored.Record.ReviewReasons));
            Assert.Equal(imageBytes, Assert.Single(restored.Draft.Images).Data);
            Assert.Equal(13, restored.Draft.Images[0].SourcePage);
            Assert.Equal("figure-13", restored.Draft.Images[0].SourceRegion);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Load_RejectsReviewDraftWhenSourceContentsChanged()
    {
        var root = Path.Combine(Path.GetTempPath(), "creator-review-tests", Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "source.pdf");
        Directory.CreateDirectory(root);
        File.WriteAllText(source, "original source");
        try
        {
            var store = new TaskCenterReviewStore(Path.Combine(root, "review-cache"));
            var record = new DocumentImportRecord(1, "Question", false, [], [], [], "")
            {
                RecordId = "record-1"
            };
            var item = new TaskCenterQuestionItem(
                record.RecordId, record,
                new BulkQuestionDraft { SourceName = source, SourceIndex = 1, Text = "Edited" });
            store.Save(source, [item]);

            File.WriteAllText(source, "changed source");
            Assert.Empty(store.Load(source));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ActivityLog_RestoresMatchingSourceEntriesAndIgnoresIncompleteTail()
    {
        var root = Path.Combine(Path.GetTempPath(), "creator-review-tests", Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "source.pdf");
        Directory.CreateDirectory(root);
        File.WriteAllText(source, "original source");
        try
        {
            var store = new TaskCenterReviewStore(Path.Combine(root, "review-cache"));
            var fingerprint = store.GetSourceFingerprint(source);
            store.AppendActivity(source, fingerprint, "Extraction started");
            store.AppendActivity(source, "different-source-fingerprint", "Unrelated source activity");

            var activityPath = Directory.GetFiles(Path.Combine(root, "review-cache"), "*.activity.jsonl")
                .Single(path => Path.GetFileName(path).Contains(fingerprint, StringComparison.Ordinal));
            File.AppendAllText(activityPath, "{incomplete-json");

            var restored = store.LoadActivity(source, fingerprint);

            Assert.Single(restored);
            Assert.Contains("Extraction started", restored[0]);
            Assert.DoesNotContain(restored, entry => entry.Contains("Unrelated source activity"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void SaveAndLoad_PreservesImportedStateForCrashRecovery()
    {
        var root = Path.Combine(Path.GetTempPath(), "creator-review-tests", Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "source.pdf");
        Directory.CreateDirectory(root);
        File.WriteAllText(source, "original source");
        try
        {
            var store = new TaskCenterReviewStore(Path.Combine(root, "review-cache"));
            var record = new DocumentImportRecord(2, "Question", false, [], [], [], "Page 2")
            {
                RecordId = "imported-record-2"
            };
            var draft = new BulkQuestionDraft
            {
                SourceName = source,
                SourceIndex = 2,
                Text = "Reviewed and imported question"
            };
            store.Save(source, [new TaskCenterQuestionItem(record.RecordId, record, draft)
            {
                Status = TaskCenterQuestionStatus.Imported
            }]);

            var restored = Assert.Single(new TaskCenterReviewStore(Path.Combine(root, "review-cache")).Load(source));

            Assert.Equal(TaskCenterQuestionStatus.Imported, restored.Status);
            Assert.Equal("imported-record-2", restored.RecordId);
            Assert.Equal("Reviewed and imported question", restored.Draft.Text);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

}
