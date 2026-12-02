using OmniFlow.MAF.Agents.Documents;
using OmniFlow.MAF.Agents.Embeddings;

namespace OmniFlow.MAF.Agents.Retrieval;

/// <summary>Coordinates embedding generation and process-local similarity search.</summary>
public sealed class EmbeddingRetrievalService(
    ITextEmbeddingService embeddingService,
    IEmbeddingIndex index) : IRetrievalService
{
    public async Task IndexChunksAsync(
        IEnumerable<DocumentChunk> chunks,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        IReadOnlyList<EmbeddedDocumentChunk> embedded =
            await embeddingService.EmbedChunksAsync(chunks, cancellationToken).ConfigureAwait(false);
        index.Upsert(embedded);
    }

    public async Task<IReadOnlyList<RetrievalResult>> SearchAsync(
        string query,
        int topK = 5,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        if (topK <= 0) throw new ArgumentOutOfRangeException(nameof(topK), "topK must be positive.");
        EmbeddingVector vector = await embeddingService.EmbedQueryAsync(query, cancellationToken).ConfigureAwait(false);
        return index.Search(vector, topK);
    }
}
