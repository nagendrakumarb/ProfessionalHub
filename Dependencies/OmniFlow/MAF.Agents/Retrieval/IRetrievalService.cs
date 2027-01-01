using OmniFlow.MAF.Agents.Documents;

namespace OmniFlow.MAF.Agents.Retrieval;

/// <summary>Indexes document passages and retrieves context for a natural-language query.</summary>
public interface IRetrievalService
{
    Task IndexChunksAsync(
        IEnumerable<DocumentChunk> chunks,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RetrievalResult>> SearchAsync(
        string query,
        int topK = 5,
        CancellationToken cancellationToken = default);
}
