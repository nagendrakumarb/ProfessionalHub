using Microsoft.AspNetCore.Components.Forms;
using System.Text;

namespace OmniFlow.MAF.Agents.Razor.Contracts;

/// <summary>Default parser for text/CSV and image inputs. Consumers can replace it to add PDF/DOCX readers.</summary>
public sealed class BasicAgentAttachmentProcessor : IAgentAttachmentProcessor
{
    public const long MaxFileBytes = 5 * 1024 * 1024;
    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase) { ".txt", ".md", ".csv" };
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".webp" };

    public async Task<AgentAttachmentContent> ProcessAsync(IBrowserFile file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Size <= 0 || file.Size > MaxFileBytes)
            throw new InvalidDataException("Choose a file smaller than 5 MB.");

        string extension = Path.GetExtension(file.Name);
        if (!TextExtensions.Contains(extension) && !ImageExtensions.Contains(extension))
            throw new InvalidDataException("This app has not registered a reader for that file type yet.");

        await using Stream source = file.OpenReadStream(MaxFileBytes, cancellationToken);
        using var buffer = new MemoryStream();
        await source.CopyToAsync(buffer, cancellationToken);
        byte[] bytes = buffer.ToArray();

        if (TextExtensions.Contains(extension))
        {
            string text = Encoding.UTF8.GetString(bytes);
            if (string.IsNullOrWhiteSpace(text)) throw new InvalidDataException("The selected file contains no readable text.");
            return new AgentAttachmentContent(file.Name, file.ContentType, file.Size, text, null);
        }

        string mediaType = extension.Equals(".png", StringComparison.OrdinalIgnoreCase) ? "image/png"
            : extension.Equals(".webp", StringComparison.OrdinalIgnoreCase) ? "image/webp" : "image/jpeg";
        return new AgentAttachmentContent(file.Name, mediaType, file.Size, null, bytes);
    }
}
