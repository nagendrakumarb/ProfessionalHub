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

    [Fact]
    public void AcceptsValidStructuredTextFormats()
    {
        ImportFileValidator.ValidateDocument("{\"date\":\"2026-12-11\",\"amount\":120}"u8, "statement.json");
        ImportFileValidator.ValidateDocument("date: 2026-12-11\namount: 120"u8, "statement.yaml");
        ImportFileValidator.ValidateDocument("<statement><amount>120</amount></statement>"u8, "statement.xml");
        ImportFileValidator.ValidateDocument("{\\rtf1\\ansi Bill total 120}"u8, "statement.rtf");
    }

    [Theory]
    [InlineData("{not-json}", "statement.json")]
    [InlineData("<statement>", "statement.xml")]
    [InlineData("plain text", "statement.rss")]
    [InlineData("not an RTF file", "statement.rtf")]
    public void RejectsMalformedStructuredTextFiles(string content, string fileName)
    {
        Assert.Throws<InvalidDataException>(() =>
            ImportFileValidator.ValidateDocument(System.Text.Encoding.UTF8.GetBytes(content), fileName));
    }

    [Fact]
    public void RejectsUnsupportedFileExtensionsInsteadOfTreatingThemAsText()
    {
        Assert.Throws<InvalidDataException>(() =>
            ImportFileValidator.ValidateDocument("random content"u8, "unknown.bin"));
    }

    [Fact]
    public void RejectsRetailReceiptForMedicalRecords()
    {
        var assessment = DocumentPurposeValidator.Assess("Medical Records",
            "DMart supermarket grocery shopping receipt. Items, quantity, grand total and amount paid.");
        Assert.Equal(DocumentPurposeDecision.Reject, assessment.Decision);
        Assert.Contains("shopping receipt", assessment.DocumentType, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AcceptsClinicalReportForMedicalRecords()
    {
        var assessment = DocumentPurposeValidator.Assess("Medical Records",
            "Patient laboratory report: blood test, urine culture and creatinine result.");
        Assert.Equal(DocumentPurposeDecision.Accept, assessment.Decision);
    }

    [Fact]
    public void AllowsMedicalInvoiceAsHouseholdExpense()
    {
        var assessment = DocumentPurposeValidator.Assess("Income & Expenditure",
            "City Hospital invoice. Patient consultation and medicines. Invoice number 1024. Grand total INR 2400. Amount paid.");
        Assert.Equal(DocumentPurposeDecision.Accept, assessment.Decision);
        Assert.Contains("Medical bill", assessment.DocumentType, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RejectsClinicalReportWithoutPaymentDetailsForHouseholdAccounts()
    {
        var assessment = DocumentPurposeValidator.Assess("Income & Expenditure",
            "Patient blood test report. Creatinine and urine culture results. Clinical findings only.");
        Assert.Equal(DocumentPurposeDecision.Reject, assessment.Decision);
    }

    [Fact]
    public void SendsAmbiguousContentForUserReview()
    {
        var assessment = DocumentPurposeValidator.Assess("Medical Records",
            "Reference 1234. Date 08 December. Total 450.");
        Assert.Equal(DocumentPurposeDecision.Review, assessment.Decision);
        Assert.InRange(assessment.Confidence, 0, 1);
    }

    [Fact]
    public void RejectsRetailReceiptFromCareerDocumentFolder()
    {
        var assessment = DocumentPurposeValidator.Assess("Career Resume",
            "DMart supermarket grocery shopping receipt. Items and grand total amount paid.");
        Assert.Equal(DocumentPurposeDecision.Reject, assessment.Decision);
    }

    [Fact]
    public void AcceptsResumeContentInCareerDocumentFolder()
    {
        var assessment = DocumentPurposeValidator.Assess("Career Resume",
            "Resume: work experience, employment history, skills, education and qualifications.");
        Assert.Equal(DocumentPurposeDecision.Accept, assessment.Decision);
    }

    [Fact]
    public void ReviewsUnclearCareerAttachment()
    {
        var assessment = DocumentPurposeValidator.Assess("Career Academic Certificate",
            "Document reference 12345. Date 08 December.");
        Assert.Equal(DocumentPurposeDecision.Review, assessment.Decision);
    }

    [Fact]
    public void DoesNotTreatGenericWordTestAsMedicalEvidence()
    {
        var assessment = DocumentPurposeValidator.Assess("Medical Records",
            "This is a test document listing household items, quantities and a general reference number.");
        Assert.Equal(DocumentPurposeDecision.Review, assessment.Decision);
    }

    [Fact]
    public void ReviewsLowQualityContentInsteadOfGuessing()
    {
        var assessment = DocumentPurposeValidator.Assess("Medical Records", "scan 123");
        Assert.Equal(DocumentPurposeDecision.Review, assessment.Decision);
    }

    [Fact]
    public void DoesNotAcceptFinanceTemplateFromGenericHeadersOnly()
    {
        var assessment = DocumentPurposeValidator.Assess("Income & Expenditure", "Date | Amount | Category");
        Assert.Equal(DocumentPurposeDecision.Review, assessment.Decision);
    }

    [Fact]
    public void AcceptsStructuredHouseholdStockRows()
    {
        var assessment = DocumentPurposeValidator.Assess("Household Stock",
            "SKU | Product code | Item name | Quantity | Unit price | Opening balance");
        Assert.Equal(DocumentPurposeDecision.Accept, assessment.Decision);
    }

    [Fact]
    public void AcceptsMedicineDetailsInPrescriptionTemplate()
    {
        var assessment = DocumentPurposeValidator.Assess("Prescription medicines",
            "Medicine name | Dosage | mg | Prescribed by | Patient");
        Assert.Equal(DocumentPurposeDecision.Accept, assessment.Decision);
    }

    [Fact]
    public void KeepsGeneralVaultProofsPurposeFlexible()
    {
        var assessment = DocumentPurposeValidator.Assess("Personal Vault",
            "A note with booking reference, warranty details and contact information.");
        Assert.Equal(DocumentPurposeDecision.Accept, assessment.Decision);
    }

    [Fact]
    public void RejectsRetailReceiptAttachedToHealthVaultRecord()
    {
        var assessment = DocumentPurposeValidator.Assess("Health & Medical",
            "DMart supermarket grocery shopping receipt. Items, quantity and grand total.");
        Assert.Equal(DocumentPurposeDecision.Reject, assessment.Decision);
    }

    [Fact]
    public void AcceptsHospitalInvoiceAttachedToFinancialVaultRecord()
    {
        var assessment = DocumentPurposeValidator.Assess("Financial, Income & Tax",
            "City Hospital invoice number 1024. Patient consultation. Grand total INR 2400. Amount paid.");
        Assert.Equal(DocumentPurposeDecision.Accept, assessment.Decision);
    }

    [Fact]
    public void DoesNotCountOneGrandTotalPhraseTwiceAsTwoFinancialSignals()
    {
        var assessment = DocumentPurposeValidator.Assess("Income & Expenditure",
            "The grand total shown on this document is INR 100.");

        Assert.Equal(DocumentPurposeDecision.Review, assessment.Decision);
    }

    [Fact]
    public void DoesNotTreatExportSchemaPropertyNamesAsMedicalEvidence()
    {
        var assessment = DocumentPurposeValidator.Assess("Medical Records",
            "Facility DoctorOrFacility RecordType ClinicalCategory TestName");

        Assert.Equal(DocumentPurposeDecision.Review, assessment.Decision);
    }

    [Fact]
    public void CountsInvoiceNumberAsOneFinancialSignal()
    {
        var assessment = DocumentPurposeValidator.Assess("Income & Expenditure",
            "Invoice number 1024");

        Assert.Equal(DocumentPurposeDecision.Review, assessment.Decision);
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
