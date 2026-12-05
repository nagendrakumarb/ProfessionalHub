using Xunit;
using System.IO.Compression;
using ProfessionalHub.Services;

namespace ProfessionalHub.Import.Tests;

public sealed class ImportFileValidatorTests
{
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly byte[] JpegSignature = [255, 216, 255, 224, 0, 16, 74, 70, 73, 70, 0, 1];

    [Fact]
    public void AcceptsSupportedImageSignatures()
    {
        Assert.Equal(".png", ImportFileValidator.ValidateImage(PngSignature, "photo.png"));
        Assert.Equal(".jpg", ImportFileValidator.ValidateImage(JpegSignature, "photo.jpeg"));
        // Detection is content-based: a JPEG renamed to a different extension remains a JPEG.
        Assert.Equal(".jpg", ImportFileValidator.ValidateImage(JpegSignature, "dmart bill.jpeg"));
        Assert.Equal(".gif", ImportFileValidator.ValidateImage("GIF89a"u8, "photo.gif"));
        Assert.Equal(".bmp", ImportFileValidator.ValidateImage("BM"u8, "photo.bmp"));
        Assert.Equal(".webp", ImportFileValidator.ValidateImage("RIFF0000WEBP"u8, "photo.webp"));
    }

    [Theory]
    [InlineData("renamed.pdf")]
    [InlineData("renamed.csv")]
    [InlineData("renamed.docx")]
    [InlineData("renamed.xlsx")]
    [InlineData("renamed.txt")]
    [InlineData("renamed.doc")]
    [InlineData("renamed.xls")]
    public void RejectsRenamedImagesInDocumentChoice(string fileName)
    {
        Assert.Throws<InvalidDataException>(() => ImportFileValidator.ValidateDocument(JpegSignature, fileName));
    }

    [Fact]
    public void RejectsOversizedImage()
    {
        var oversized = new byte[ImportFileValidator.MaxImageBytes + 1];
        Assert.Throws<InvalidDataException>(() => ImportFileValidator.ValidateImage(oversized, "large.png"));
    }

    [Fact]
    public void RejectsUnsupportedImageFormatsWithJpgPngGuidance()
    {
        var tiff = new byte[] { (byte)'I', (byte)'I', 42, 0, 8, 0, 0, 0 };
        var error = Assert.Throws<InvalidDataException>(() => ImportFileValidator.ValidateImage(tiff, "scan.tiff"));
        Assert.Contains("JPG or PNG", error.Message);
    }

    [Fact]
    public void AcceptsPdfWithHeaderAndEndMarker()
    {
        ImportFileValidator.ValidateDocument("%PDF-1.4\nminimal\n%%EOF"u8, "valid.pdf");
    }

    [Fact]
    public void RejectsImageRenamedAsPdfAndCsv()
    {
        Assert.Throws<InvalidDataException>(() => ImportFileValidator.ValidateDocument(PngSignature, "scan.pdf"));
        Assert.Throws<InvalidDataException>(() => ImportFileValidator.ValidateDocument(PngSignature, "scan.csv"));
    }

    [Fact]
    public void AcceptsStructurallyValidDocxAndXlsxPackages()
    {
        var docx = CreateZip("word/document.xml");
        var xlsx = CreateZip("xl/workbook.xml");
        ImportFileValidator.ValidateDocument(docx, "file.docx");
        ImportFileValidator.ValidateDocument(xlsx, "file.xlsx");
    }

    [Fact]
    public void RejectsMalformedOrSpoofedOfficePackages()
    {
        var malformed = System.Text.Encoding.ASCII.GetBytes("PK-not-a-document");
        Assert.Throws<InvalidDataException>(() => ImportFileValidator.ValidateDocument(malformed, "fake.docx"));
        Assert.Throws<InvalidDataException>(() => ImportFileValidator.ValidateDocument(malformed, "fake.xlsx"));
    }

    private static byte[] CreateZip(string requiredEntry)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var writer = new StreamWriter(archive.CreateEntry("[Content_Types].xml").Open())) writer.Write("<Types />");
            using (var writer = new StreamWriter(archive.CreateEntry(requiredEntry).Open())) writer.Write("<document />");
        }
        return stream.ToArray();
    }
}
