using OpenExamSuite.Creator.Engine.Services;
using Xunit;

namespace OpenExamSuite.Creator.Engine.Tests;

public sealed class BulkQuestionImportCoordinatorTests
{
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
