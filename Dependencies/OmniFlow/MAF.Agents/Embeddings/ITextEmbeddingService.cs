using OmniFlow.MAF.Agents.Documents;

namespace OmniFlow.MAF.Agents.Embeddings;

/// <summary>Creates vectors for indexed document chunks and search queries.</summary>
public interface ITextEmbeddingService
{
    Task<IReadOnlyList<EmbeddedDocumentChunk>> EmbedChunksAsync(
        IEnumerable<DocumentChunk> chunks,
        CancellationToken cancellationToken = default);

    Task<EmbeddingVector> EmbedQueryAsync(
        string query,
        CancellationToken cancellationToken = default);
}
