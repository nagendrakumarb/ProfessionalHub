using System.Security.Cryptography;
using System.Text;
using OmniFlow.MAF.Agents.Documents;
using OmniFlow.MAF.Agents.Documents.Chunking;

namespace OmniFlow.MAF.Agents.Chunking;

/// <summary>Splits document text into character-bounded, source-aware passages.</summary>
public sealed class TextChunker : ITextChunker
{
    public IReadOnlyList<DocumentChunk> Chunk(
        DocumentContent document,
        int chunkSize,
        int chunkOverlap)
    {
        if (chunkSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(chunkSize));
        }

        if (chunkOverlap < 0 || chunkOverlap >= chunkSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(chunkOverlap),
                "Chunk overlap must be non-negative and smaller than chunk size.");
        }

        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(document.Text);
        ArgumentException.ThrowIfNullOrWhiteSpace(document.Source);
        ArgumentException.ThrowIfNullOrWhiteSpace(document.FileName);

        string text = document.Text;
        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<DocumentChunk>();
        }

        string sourceId = Hash(document.Source);
        var chunks = new List<DocumentChunk>();
        int start = 0;

        while (start < text.Length)
        {
            int maxEnd = Math.Min(start + chunkSize, text.Length);
            int end = maxEnd;

            // Prefer a whitespace boundary near the end of the target window.
            // Fall back to the hard character limit for long unbroken text.
            if (maxEnd < text.Length)
            {
                int preferredBreakStart = start + (chunkSize * 3 / 4);
                for (int boundary = maxEnd - 1;
                     boundary >= preferredBreakStart;
                     boundary--)
                {
                    if (char.IsWhiteSpace(text[boundary]))
                    {
                        end = boundary + 1;
                        break;
                    }
                }
            }

            int contentStart = start;
            int contentEnd = end;
            while (contentStart < contentEnd && char.IsWhiteSpace(text[contentStart]))
            {
                contentStart++;
            }

            while (contentEnd > contentStart && char.IsWhiteSpace(text[contentEnd - 1]))
            {
                contentEnd--;
            }

            if (contentEnd > contentStart)
            {
                string chunkText = text[contentStart..contentEnd];
                string contentHash = Hash(chunkText);
                int chunkIndex = chunks.Count;
                string id = Hash(
                    $"{sourceId}\n{chunkIndex}\n{contentStart}\n{contentEnd}\n{contentHash}");

                chunks.Add(new DocumentChunk(
                    Id: id,
                    SourceId: sourceId,
                    Source: document.Source,
                    FileName: document.FileName,
                    Index: chunkIndex,
                    Text: chunkText,
                    ContentHash: contentHash,
                    StartOffset: contentStart,
                    EndOffset: contentEnd));
            }

            if (end == text.Length)
            {
                break;
            }

            int nextStart = end - chunkOverlap;
            if (chunkOverlap > 0)
            {
                // Shift the overlap to a word boundary when one exists in this window.
                int boundary = nextStart;
                while (boundary < end && !char.IsWhiteSpace(text[boundary]))
                {
                    boundary++;
                }

                if (boundary < end)
                {
                    while (boundary < end && char.IsWhiteSpace(text[boundary]))
                    {
                        boundary++;
                    }

                    nextStart = boundary;
                }
            }

            // Guarantee progress, including windows that contain only whitespace.
            start = nextStart > start ? nextStart : end;
        }

        return chunks;
    }

    private static string Hash(string value)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
