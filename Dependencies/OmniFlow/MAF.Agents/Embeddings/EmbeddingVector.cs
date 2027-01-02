using OmniFlow.MAF.Agents.Documents;

namespace OmniFlow.MAF.Agents.Embeddings;

/// <summary>A vector tied to the model that generated it.</summary>
public sealed record EmbeddingVector(
    string ModelId,
    ReadOnlyMemory<float> Values)
{
    public int Dimensions => Values.Length;
}

/// <summary>A document passage paired with its semantic vector.</summary>
public sealed record EmbeddedDocumentChunk(
    DocumentChunk Chunk,
    EmbeddingVector Embedding);
