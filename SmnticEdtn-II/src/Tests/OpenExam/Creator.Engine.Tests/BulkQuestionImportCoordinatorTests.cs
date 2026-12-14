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
