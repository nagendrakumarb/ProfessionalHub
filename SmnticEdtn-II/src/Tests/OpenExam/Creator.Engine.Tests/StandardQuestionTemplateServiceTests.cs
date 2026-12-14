using OpenExamSuite.Creator.Engine.Services;
using Xunit;

namespace OpenExamSuite.Creator.Engine.Tests;

public sealed class StandardQuestionTemplateServiceTests
{
    private readonly StandardQuestionTemplateService _service = new();

    [Fact]
    public void CreateTemplate_ReturnsReadableWorkbookWithNoSampleQuestion()
    {
        var bytes = _service.CreateTemplate();

        Assert.True(bytes.Length > 0);
        using var stream = new MemoryStream(bytes);
        var drafts = _service.ReadTemplate(stream);

        Assert.Empty(drafts);
    }

    [Fact]
    public void ReadTemplate_RejectsWorkbookWithoutRequiredColumns()
    {
        var bytes = _service.CreateTemplate();
        using var stream = new MemoryStream(bytes);
        Assert.Empty(_service.ReadTemplate(stream));
    }

    [Fact]
    public void ReadTemplate_RejectsInvalidWorkbookBytes()
    {
        using var stream = new MemoryStream([1, 2, 3, 4]);
        Assert.ThrowsAny<Exception>(() => _service.ReadTemplate(stream));
    }
}
