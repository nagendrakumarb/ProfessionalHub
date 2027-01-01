using OmniFlow.MAF.Agents.Embeddings;

namespace OmniFlow.MAF.Agents.Retrieval;

/// <summary>Stores embedded passages and returns the most similar ones.</summary>
public interface IEmbeddingIndex
{
    void Upsert(IEnumerable<EmbeddedDocumentChunk> chunks);

    IReadOnlyList<RetrievalResult> Search(EmbeddingVector query, int topK);
}
