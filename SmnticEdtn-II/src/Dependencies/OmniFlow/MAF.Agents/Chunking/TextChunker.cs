using OmniFlow.MAF.Agents.Documents.Chunking;
using System;
using System.Collections.Generic;
using System.Text;

namespace OmniFlow.MAF.Agents.Chunking
{
    public class TextChunker : ITextChunker
    {
        public IReadOnlyList<string> Chunk(string text, int chunkSize, int chunkOverlap)
        {
            if (chunkSize <= 0) throw new ArgumentOutOfRangeException(nameof(chunkSize));

          
            if (chunkOverlap < 0 || chunkOverlap >= chunkSize)
            {
                throw new ArgumentOutOfRangeException(nameof(chunkOverlap),
                    "Chunk overlap must be non-negative and smaller than chunk size.");
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                return Array.Empty<string>();
            }

            var chunks = new List<string>();

            for (int i = 0; i < text.Length; i += chunkSize- chunkOverlap)
            {
                int length = Math.Min(chunkSize, text.Length - i);

                string chunk = text.Substring(i, length);

                chunks.Add(chunk);
            }

            return chunks;
        }
    }
}
