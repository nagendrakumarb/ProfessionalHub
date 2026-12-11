using DocumentFormat.OpenXml.Packaging;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using OmniFlow.MAF.Agents.Razor.Contracts;
using UglyToad.PdfPig;

namespace ProfessionalHub.Services;

/// <summary>Professional Hub's bounded browser-upload readers. Parsing stays client-side.</summary>
public sealed class ProfessionalHubAgentAttachmentProcessor(IJSRuntime js) : IAgentAttachmentProcessor
{
    private const long MaxFileBytes = 5 * 1024 * 1024;
    private const int MaxExtractedCharacters = 100_000;

    public async Task<AgentAttachmentContent> ProcessAsync(IBrowserFile file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Size <= 0 || file.Size > MaxFileBytes)
            throw new InvalidDataException("Choose a file smaller than 5 MB.");

        string extension = Path.GetExtension(file.Name);
        var supportedText = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".txt", ".md", ".csv", ".pdf", ".docx" };
        var supportedImages = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".webp" };
        if (!supportedText.Contains(extension) && !supportedImages.Contains(extension))
            throw new InvalidDataException("Supported uploads are PDF, DOCX, CSV, TXT, Markdown, PNG, JPG, and WEBP.");

        await using Stream input = file.OpenReadStream(MaxFileBytes, cancellationToken);
        using var buffer = new MemoryStream();
        await input.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;

        var uploadedBytes = buffer.ToArray();
        if (supportedImages.Contains(extension))
        {
            var detectedImage = ImportFileValidator.ValidateImage(uploadedBytes, file.Name);
            string mediaType = detectedImage switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".jpg" => "image/jpeg",
                _ => throw new InvalidDataException("Agent image attachments support PNG, JPG and WEBP content.")
            };
            return new AgentAttachmentContent(file.Name, mediaType, file.Size, null, uploadedBytes);
        }

        ImportFileValidator.ValidateDocument(uploadedBytes, file.Name);
        buffer.Position = 0;
        string text;
        if (extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                using PdfDocument pdf = PdfDocument.Open(buffer);
                text = string.Join("\n\n", pdf.GetPages().Select(page => page.Text));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                text = string.Empty;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                text = await js.InvokeAsync<string>(
                    "professionalHub.ocr.recognizeBytes",
                    uploadedBytes,
                    ".pdf",
                    null,
                    "Agent attachment · document OCR",
                    file.Name,
                    new { kind = "Agent attachment PDF OCR" });
            }
        }
        else if (extension.Equals(".docx", StringComparison.OrdinalIgnoreCase))
        {
            using WordprocessingDocument docx = WordprocessingDocument.Open(buffer, false);
            text = docx.MainDocumentPart?.Document?.Body?.InnerText ?? string.Empty;
        }
        else
        {
            using var reader = new StreamReader(buffer, System.Text.Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
            text = await reader.ReadToEndAsync(cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(text))
            throw new InvalidDataException("No readable text was found in this attachment. For scanned PDFs, try a clearer copy or upload the page images directly.");
        if (text.Length > MaxExtractedCharacters)
            text = text[..MaxExtractedCharacters] + "\n[Text preview truncated at 100,000 characters.]";

        return new AgentAttachmentContent(file.Name, file.ContentType, file.Size, text, null);
    }
}
