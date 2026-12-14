using System.IO.Compression;
using System.Text;
using OpenExamSuite.Creator.Engine.Services;
using Xunit;

namespace OpenExamSuite.Creator.Engine.Tests;

public sealed class ImportSourceTextExtractorTests
{
    private readonly ImportSourceTextExtractor _extractor = new();

    [Fact]
    public async Task ExtractTextAsync_ReadsPlainText()
    {
        var path = TempFile(".txt", "Puzzle question text");
        try
        {
            Assert.Equal("Puzzle question text", await _extractor.ExtractTextAsync(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ExtractTextAsync_ParsesQuotedCsvFields()
    {
        var path = TempFile(".csv", "Question,Option A\r\n\"Which, one?\",\"First \"\"quoted\"\"\"");
        try
        {
            var text = await _extractor.ExtractTextAsync(path);
            Assert.Contains("Which, one?\tFirst \"quoted\"", text);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ExtractTextAsync_ReadsDocxParagraphs()
    {
        var path = TempFile(".docx");
        try
        {
            using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                var entry = archive.CreateEntry("word/document.xml");
                await using var stream = entry.Open();
                var xml = "<?xml version=\"1.0\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t>First puzzle</w:t></w:r></w:p><w:p><w:r><w:t>Second puzzle</w:t></w:r></w:p></w:body></w:document>";
                await stream.WriteAsync(Encoding.UTF8.GetBytes(xml));
            }

            var text = await _extractor.ExtractTextAsync(path);
            Assert.Contains("First puzzle", text);
            Assert.Contains("Second puzzle", text);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ExtractTextAsync_ReportsPdfReaderRequirementInsteadOfInventingText()
    {
        var path = TempFile(".pdf", "%PDF-1.7");
        try
        {
            var error = await Assert.ThrowsAsync<NotSupportedException>(() => _extractor.ExtractTextAsync(path));
            Assert.Contains("PDF page text and image extraction", error.Message);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ReadImageBytesAsync_ReturnsOriginalImageBytes()
    {
        var bytes = new byte[] { 0x89, 0x50, 0x4e, 0x47 };
        var path = TempFile(".png", bytes);
        try
        {
            Assert.Equal(bytes, await _extractor.ReadImageBytesAsync(path));
        }
        finally { File.Delete(path); }
    }

    private static string TempFile(string extension, string? text = null)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
        File.WriteAllText(path, text ?? string.Empty);
        return path;
    }

    private static string TempFile(string extension, byte[] bytes)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
        File.WriteAllBytes(path, bytes);
        return path;
    }
}    [Fact]
    public async Task ExtractTextAsync_RejectsMalformedPdf()
    {
        var path = TempFile(".pdf", "%PDF-1.7");
        try
        {
            await Assert.ThrowsAnyAsync<Exception>(() => _extractor.ExtractTextAsync(path));
        }
        finally { File.Delete(path); }
    }

