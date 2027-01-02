using OmniFlow.MAF.Agents.Embeddings;

namespace OmniFlow.MAF.Agents.Retrieval;

/// <summary>Small process-local vector index for learning and single-process scenarios.</summary>
public sealed class InMemoryEmbeddingIndex : IEmbeddingIndex
{
    private readonly object gate = new();
    private readonly Dictionary<string, EmbeddedDocumentChunk> entries = new(StringComparer.Ordinal);

    public void Upsert(IEnumerable<EmbeddedDocumentChunk> chunks)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        EmbeddedDocumentChunk[] batch = chunks.ToArray();
        if (batch.Any(item => item is null || item.Chunk is null || item.Embedding is null))
        {
            throw new ArgumentException("Indexed items cannot contain null values.", nameof(chunks));
        }

        if (batch.Length == 0) return;
        string modelId = batch[0].Embedding.ModelId;
        int dimensions = batch[0].Embedding.Dimensions;
        if (string.IsNullOrWhiteSpace(modelId) || dimensions == 0)
        {
            throw new ArgumentException("Every indexed vector must include a model and values.", nameof(chunks));
        }

        foreach (EmbeddedDocumentChunk item in batch)
        {
            ValidateVector(item.Embedding);
            if (IsZero(item.Embedding.Values.Span))
            {
                throw new ArgumentException("Zero vectors cannot be indexed for cosine similarity.", nameof(chunks));
            }
            if (!string.Equals(item.Embedding.ModelId, modelId, StringComparison.Ordinal)
                || item.Embedding.Dimensions != dimensions)
            {
                throw new ArgumentException("A batch must use one embedding model and vector dimension.", nameof(chunks));
            }
        }

        lock (gate)
        {
            if (entries.Count > 0)
            {
                EmbeddedDocumentChunk first = entries.Values.First();
                if (!string.Equals(first.Embedding.ModelId, modelId, StringComparison.Ordinal)
                    || first.Embedding.Dimensions != dimensions)
                {
                    throw new InvalidOperationException("The index cannot mix embedding models or vector dimensions.");
                }
            }

            foreach (EmbeddedDocumentChunk item in batch) entries[item.Chunk.Id] = Copy(item);
        }
    }

    public IReadOnlyList<RetrievalResult> Search(EmbeddingVector query, int topK)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (topK <= 0) throw new ArgumentOutOfRangeException(nameof(topK), "topK must be positive.");
        ValidateVector(query);
        if (IsZero(query.Values.Span))
            throw new ArgumentException("A zero query vector cannot be searched using cosine similarity.", nameof(query));

        EmbeddedDocumentChunk[] snapshot;
        lock (gate) snapshot = entries.Values.ToArray();
        if (snapshot.Length == 0) return Array.Empty<RetrievalResult>();

        EmbeddedDocumentChunk first = snapshot[0];
        if (!string.Equals(first.Embedding.ModelId, query.ModelId, StringComparison.Ordinal)
            || first.Embedding.Dimensions != query.Dimensions)
        {
            throw new InvalidOperationException("Query and indexed vectors must use the same model and dimensions.");
        }

        return snapshot
            .Select(item => new RetrievalResult(item.Chunk, CosineSimilarity(query.Values.Span, item.Embedding.Values.Span)))
            .OrderByDescending(result => result.Similarity)
            .ThenBy(result => result.Chunk.Id, StringComparer.Ordinal)
            .Take(topK)
            .ToArray();
    }

    private static void ValidateVector(EmbeddingVector vector)
    {
        if (string.IsNullOrWhiteSpace(vector.ModelId) || vector.Values.IsEmpty)
            throw new ArgumentException("Embedding vectors require a model ID and values.", nameof(vector));
        foreach (float value in vector.Values.Span)
            if (!float.IsFinite(value)) throw new ArgumentException("Embedding values must be finite.", nameof(vector));
    }

    private static float CosineSimilarity(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        double dot = 0, leftNorm = 0, rightNorm = 0;
        for (int i = 0; i < left.Length; i++)
        {
            dot += (double)left[i] * right[i];
            leftNorm += (double)left[i] * left[i];
            rightNorm += (double)right[i] * right[i];
        }

        if (leftNorm == 0 || rightNorm == 0)
            throw new ArgumentException("Cosine similarity is undefined for a zero vector.");
        return (float)(dot / (Math.Sqrt(leftNorm) * Math.Sqrt(rightNorm)));
    }

    private static bool IsZero(ReadOnlySpan<float> values)
    {
        foreach (float value in values)
            if (value != 0) return false;
        return true;
    }

    private static EmbeddedDocumentChunk Copy(EmbeddedDocumentChunk item) =>
        item with { Embedding = item.Embedding with { Values = item.Embedding.Values.ToArray() } };
}
