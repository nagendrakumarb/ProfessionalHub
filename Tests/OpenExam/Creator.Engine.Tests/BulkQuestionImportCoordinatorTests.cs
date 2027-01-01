using OpenExamSuite.Creator.Engine.Services;
using Xunit;

namespace OpenExamSuite.Creator.Engine.Tests;

public sealed class BulkQuestionImportCoordinatorTests
{
    [Fact]
    public void DenseImageCollectionClassifier_RecognizesTargetShapeButRejectsSparseAndLargeDocuments()
    {
        Assert.True(PdfImportProcessor.IsDenseImageCollection(new[]
            { 118, 81, 39, 39, 39, 39, 39, 39, 39, 39, 39, 39, 39, 39, 58 }));
        Assert.False(PdfImportProcessor.IsDenseImageCollection(new[] { 118, 81, 10, 39 }));
        Assert.False(PdfImportProcessor.IsDenseImageCollection(Enumerable.Repeat(39, 277).ToArray()));
    }

    [Fact]
    public async Task PreviewAsync_StandaloneImageCreatesBlankQuestionWithOriginalImage()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".png");
        var bytes = new byte[] { 137, 80, 78, 71, 1, 2, 3 };
        await File.WriteAllBytesAsync(path, bytes);
        try
        {
            var preview = await new BulkQuestionImportCoordinator().PreviewAsync(
                path, BulkQuestionImportMode.TemplateMatch);

            var draft = Assert.Single(preview.Drafts);
            Assert.Empty(draft.Text);
            Assert.Empty(draft.Options);
            Assert.Equal(bytes, Assert.Single(draft.Images).Data);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task PreviewAsync_TextSourceExtractsQuestionAndOptionsWithoutInventingAnswer()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".txt");
        await File.WriteAllTextAsync(path, "Q1. Which is a prime number?\nA. 4\nB. 5\nC. 6");
        try
        {
            var preview = await new BulkQuestionImportCoordinator().PreviewAsync(
                path, BulkQuestionImportMode.TemplateMatch);
            var draft = Assert.Single(preview.Drafts);
            Assert.Equal("Which is a prime number?", draft.Text);
            Assert.Equal(new[] { "A", "B", "C" }, draft.Options.Select(x => x.Key));
            Assert.Empty(draft.Answer);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void PreviewFromExtractedData_TextCreatesReviewableQuestionDraft()
    {
        var preview = new BulkQuestionImportCoordinator().PreviewFromExtractedData(
            "questions.docx",
            "Q1. What is 2 + 2?\nA. 3\nB. 4",
            string.Empty,
            []);

        var draft = Assert.Single(preview.Drafts);
        Assert.Equal("What is 2 + 2?", draft.Text);
        Assert.Equal(new[] { "A", "B" }, draft.Options.Select(option => option.Key));
        Assert.Empty(draft.Answer);
    }

    [Fact]
    public void PreviewFromExtractedData_SplitsQuestionTopicStatementAndExplanation()
    {
        const string sourceText = """
            AI-100 Exam Practice Questions

            Question 1 | Azure AI – Language Understanding
            You are building a customer service chatbot. What should you create in LUIS?

            In LUIS, an intent represents the action a user wants to perform. Example utterances train the intent model.

            Question 2 | Azure AI Architecture – Cost and Security
            You are designing an enterprise solution. Which deployment option should you choose?

            Cognitive Services containers allow services to run close to enterprise data.
            """;

        var preview = new BulkQuestionImportCoordinator().PreviewFromExtractedData(
            "practice.docx", sourceText, string.Empty, []);

        Assert.Equal(2, preview.Drafts.Count);
        Assert.Equal("Azure AI – Language Understanding", preview.Drafts[0].Topic);
        Assert.Equal("You are building a customer service chatbot. What should you create in LUIS?",
            preview.Drafts[0].Text);
        Assert.Contains("In LUIS, an intent represents", preview.Drafts[0].Explanation);
        Assert.Equal("Azure AI Architecture – Cost and Security", preview.Drafts[1].Topic);
        Assert.Equal("You are designing an enterprise solution. Which deployment option should you choose?",
            preview.Drafts[1].Text);
        Assert.Contains("Cognitive Services containers", preview.Drafts[1].Explanation);
        Assert.All(preview.Drafts, draft =>
        {
            Assert.Empty(draft.Options);
            Assert.Empty(draft.Answer);
        });
    }

    [Fact]
    public void PreviewFromExtractedData_TabularSourceUsesStructuredCells()
    {
        var preview = new BulkQuestionImportCoordinator().PreviewFromExtractedData(
            "questions.csv",
            string.Empty,
            "Question\tOption A\tOption B\tCorrect Answer(s)\nWhat is 2 + 2?\t3\t4\tB",
            []);

        var draft = Assert.Single(preview.Drafts);
        Assert.Equal("What is 2 + 2?", draft.Text);
        Assert.Equal(new[] { "3", "4" }, draft.Options.Select(option => option.Text));
        Assert.Equal("B", draft.Answer);
    }

    [Fact]
    public void PreviewFromExtractedData_AttachesImageOnlyWithExplicitQuestionAnchor()
    {
        var bytes = new byte[] { 5, 6, 7 };
        var preview = new BulkQuestionImportCoordinator().PreviewFromExtractedData(
            "questions.docx",
            "Q1. Identify the labelled diagram.",
            string.Empty,
            [
                new PuzzleImageAsset(
                    "questions.docx",
                    1,
                    bytes,
                    SourceRegion: "asset-1",
                    NearbyText: "Q1. Identify the labelled diagram.")
            ]);

        var draft = Assert.Single(preview.Drafts);
        Assert.Equal(bytes, Assert.Single(draft.Images).Data);
        Assert.Empty(preview.UnassignedPdfImages);
    }

    [Fact]
    public void PreviewFromExtractedData_ImageOnlySourceRetainsOriginalImage()
    {
        var bytes = new byte[] { 1, 2, 3, 4 };
        var preview = new BulkQuestionImportCoordinator().PreviewFromExtractedData(
            "diagram.png",
            string.Empty,
            string.Empty,
            [new PuzzleImageAsset("diagram.png", 1, bytes, SourceRegion: "asset-1")]);

        var draft = Assert.Single(preview.Drafts);
        Assert.Empty(draft.Text);
        Assert.Equal(bytes, Assert.Single(draft.Images).Data);
    }

    [Fact]
    public void PreviewFromProgressiveRecords_PreservesStructuredFieldsAndNonContiguousOrdinal()
    {
        var preview = new BulkQuestionImportCoordinator().PreviewFromProgressiveRecords(
            "questions.pdf",
            [new ProgressiveQuestionRecord(
                7,
                "Which value is correct?",
                ["first", "second", "third"],
                ["B"],
                ["Verified explanation"],
                "Page 7",
                RequiresHumanReview: true)],
            []);

        var draft = Assert.Single(preview.Drafts);
        Assert.Equal(7, draft.SourceIndex);
        Assert.Equal("Which value is correct?", draft.Text);
        Assert.Equal(new[] { "A", "B", "C" }, draft.Options.Select(option => option.Key));
        Assert.Equal(new[] { "first", "second", "third" }, draft.Options.Select(option => option.Text));
        Assert.Equal("B", draft.Answer);
        Assert.Equal("Verified explanation", draft.Explanation);
        Assert.Equal("Page 7", draft.SourceLocation);
        Assert.True(draft.RequiresHumanReview);
    }

    [Fact]
    public void PreviewFromProgressiveRecords_AttachesImagesByNonContiguousSourceOrdinal()
    {
        var firstImage = new byte[] { 7, 1 };
        var secondImage = new byte[] { 13, 1 };
        var preview = new BulkQuestionImportCoordinator().PreviewFromProgressiveRecords(
            "questions.pdf",
            [
                new ProgressiveQuestionRecord(7, "Question seven", [], [], [], "Page 7"),
                new ProgressiveQuestionRecord(13, "Question thirteen", [], [], [], "Page 13")
            ],
            [
                new PuzzleImageAsset("questions.pdf", 1, firstImage,
                    SourceRegion: "q7", NearbyText: "Q7. Question seven"),
                new PuzzleImageAsset("questions.pdf", 2, secondImage,
                    SourceRegion: "q13", NearbyText: "Question 13. Question thirteen")
            ]);

        Assert.Equal(2, preview.Drafts.Count);
        Assert.Equal(firstImage, Assert.Single(preview.Drafts[0].Images).Data);
        Assert.Equal(secondImage, Assert.Single(preview.Drafts[1].Images).Data);
        Assert.Empty(preview.UnassignedPdfImages);
    }

    [Fact]
    public void PreviewFromProgressiveRecords_VisualOnlyRecordRetainsItsOriginalImage()
    {
        var bytes = new byte[] { 21, 34, 55, 89 };
        var preview = new BulkQuestionImportCoordinator().PreviewFromProgressiveRecords(
            "visual-questions.pdf",
            [new ProgressiveQuestionRecord(
                13, string.Empty, [], [], [], "Page 13", RequiresHumanReview: true)],
            [new PuzzleImageAsset(
                "visual-questions.pdf", 1, bytes, SourcePage: 13,
                SourceRegion: "figure-13", NearbyText: "Question 13. ")]);

        var draft = Assert.Single(preview.Drafts);
        Assert.Equal(13, draft.SourceIndex);
        Assert.Empty(draft.Text);
        Assert.True(draft.RequiresHumanReview);
        Assert.Equal(bytes, Assert.Single(draft.Images).Data);
        Assert.Empty(preview.UnassignedPdfImages);
    }

    [Fact]
    public void PreviewFromProgressiveRecords_UsesRecordOwnedImagesWithoutNearbyTextMatching()
    {
        var questionImageA = new byte[] { 10, 20, 30 };
        var optionImageA = new byte[] { 70, 80, 90 };
        var questionImageB = new byte[] { 40, 50, 60 };
        var records = new[]
        {
            new ProgressiveQuestionRecord(41, "Identify diagram A", ["Choice A"], [], [], "Page 4",
                RequiresHumanReview: true,
                Images:
                [
                    new ImportedQuestionImage(questionImageA, ImportImageTarget.Question, SourcePage: 4, SourceRegion: "asset-a"),
                    new ImportedQuestionImage(optionImageA, ImportImageTarget.Option, OptionKey: "A", SourcePage: 4, SourceRegion: "asset-a-option")
                ]),
            new ProgressiveQuestionRecord(92, string.Empty, [], [], [], "Page 9",
                RequiresHumanReview: true,
                Images:
                [
                    new ImportedQuestionImage(questionImageB, ImportImageTarget.Question, SourcePage: 9, SourceRegion: "asset-b")
                ])
        };

        var preview = new BulkQuestionImportCoordinator().PreviewFromProgressiveRecords("questions.pdf", records, []);

        Assert.Equal(2, preview.Drafts.Count);
        Assert.Equal(questionImageA, Assert.Single(preview.Drafts[0].Images.Where(image => image.Target == ImportImageTarget.Question)).Data);
        Assert.Equal(optionImageA, Assert.Single(preview.Drafts[0].Images.Where(image => image.Target == ImportImageTarget.Option)).Data);
        Assert.Equal("A", preview.Drafts[0].Images.Single(image => image.Target == ImportImageTarget.Option).OptionKey);
        Assert.Equal(questionImageB, Assert.Single(preview.Drafts[1].Images).Data);
        Assert.Empty(preview.Drafts[1].Text);
        Assert.True(preview.Drafts[1].RequiresHumanReview);

        var questionA = preview.Drafts[0].ToQuestion(1);
        var questionB = preview.Drafts[1].ToQuestion(2);
        Assert.Equal(questionImageA, questionA.ImageData);
        Assert.Equal(optionImageA, questionA.Options[0].ImageData);
        Assert.Equal(questionImageB, questionB.ImageData);
    }

    [Fact]
    public async Task PreviewAsync_StandardTemplateRejectsNonWorkbookSources()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".txt");
        await File.WriteAllTextAsync(path, "not a workbook");
        try
        {
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                new BulkQuestionImportCoordinator().PreviewAsync(
                    path, BulkQuestionImportMode.ManualEntryAndStandardTemplate));
        }
        finally { File.Delete(path); }
    }
}
