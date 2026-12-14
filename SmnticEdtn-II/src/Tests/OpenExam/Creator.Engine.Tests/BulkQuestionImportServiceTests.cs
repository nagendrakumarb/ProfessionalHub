using OpenExamSuite.Creator.Engine.Services;
using Xunit;

namespace OpenExamSuite.Creator.Engine.Tests;

public sealed class BulkQuestionImportServiceTests
{
    private readonly BulkQuestionImportService _service = new();

    [Theory]
    [InlineData("source.txt")]
    [InlineData("source.doc")]
    [InlineData("source.docx")]
    [InlineData("source.xls")]
    [InlineData("source.xlsx")]
    [InlineData("source.csv")]
    [InlineData("source.pdf")]
    [InlineData("source.jpg")]
    [InlineData("source.jpeg")]
    [InlineData("source.png")]
    [InlineData("source.bmp")]
    [InlineData("source.tif")]
    [InlineData("source.tiff")]
    [InlineData("source.gif")]
    [InlineData("source.webp")]
    public void IsSupportedSource_AcceptsAgreedFileTypes(string fileName)
    {
        Assert.True(_service.IsSupportedSource(fileName));
    }

    [Theory]
    [InlineData("")]
    [InlineData("source.exe")]
    [InlineData("source.oef")]
    [InlineData("source.zip")]
    public void IsSupportedSource_RejectsUnsupportedFileTypes(string fileName)
    {
        Assert.False(_service.IsSupportedSource(fileName));
    }

    [Fact]
    public void StandardTemplateColumns_AreTextOnly()
    {
        Assert.DoesNotContain(BulkQuestionImportService.StandardTemplateColumns,
            column => column.Contains("image", StringComparison.OrdinalIgnoreCase)
                   || column.Contains("photo", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Question", BulkQuestionImportService.StandardTemplateColumns);
        Assert.Contains("Correct Answer(s)", BulkQuestionImportService.StandardTemplateColumns);
    }

    [Fact]
    public void CreatePuzzleImageDrafts_CreatesOneBlankQuestionPerImageAndRetainsBytes()
    {
        var first = new byte[] { 1, 2, 3 };
        var second = new byte[] { 4, 5, 6 };

        var drafts = _service.CreatePuzzleImageDrafts(
        [
            new PuzzleImageAsset("puzzles.pdf", 1, first, SourcePage: 1, SourceRegion: "p1-r1"),
            new PuzzleImageAsset("puzzles.pdf", 2, second, SourcePage: 2, SourceRegion: "p2-r1")
        ]);

        Assert.Equal(2, drafts.Count);
        Assert.All(drafts, draft =>
        {
            Assert.Empty(draft.Text);
            Assert.Empty(draft.Explanation);
            Assert.Empty(draft.Answer);
            Assert.Empty(draft.Options);
            Assert.Single(draft.Images);
            Assert.Equal(ImportImageTarget.Question, draft.Images[0].Target);
        });
        Assert.Equal(first, drafts[0].Images[0].Data);
        Assert.Equal(second, drafts[1].Images[0].Data);
        Assert.Equal(1, drafts[0].Images[0].SourcePage);
        Assert.Equal("p2-r1", drafts[1].Images[0].SourceRegion);
    }

    [Fact]
    public void ToQuestion_PreservesQuestionAndOptionImageAssociations()
    {
        var questionImage = new byte[] { 10, 11 };
        var optionImage = new byte[] { 20, 21 };
        var draft = new BulkQuestionDraft { Text = "Review this question" };
        draft.Options.Add(("A", "First"));
        draft.Options.Add(("B", "Second"));
        draft.Images.Add(new ImportedQuestionImage(questionImage, ImportImageTarget.Question));
        draft.Images.Add(new ImportedQuestionImage(optionImage, ImportImageTarget.Option, "B"));

        var question = draft.ToQuestion(7);

        Assert.Equal(7, question.No);
        Assert.Equal("Review this question", question.Text);
        Assert.Equal(questionImage, question.ImageData);
        Assert.Null(question.Options[0].ImageData);
        Assert.Equal(optionImage, question.Options[1].ImageData);
    }

    [Fact]
    public void CreatePuzzleImageDrafts_RejectsEmptyImageData()
    {
        Assert.Throws<ArgumentException>(() => _service.CreatePuzzleImageDrafts(
            [new PuzzleImageAsset("puzzles.pdf", 1, [])]));
    }

    [Fact]
    public void ToQuestion_ParsesOnlyDelimitedAnswerKeys()
    {
        var draft = new BulkQuestionDraft { Text = "Pick answers", Answer = "A, B" };
        draft.Options.Add(("A", "Alpha"));
        draft.Options.Add(("B", "Beta"));
        var question = draft.ToQuestion(1);
        Assert.Equal(new[] { 'A', 'B' }, question.Answers);
        Assert.True(question.IsMultipleChoice);
    }
}
