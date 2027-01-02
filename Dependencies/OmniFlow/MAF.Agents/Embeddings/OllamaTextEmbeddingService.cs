using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OmniFlow.MAF.Agents.Documents;

namespace OmniFlow.MAF.Agents.Embeddings;

/// <summary>Generates document and query vectors through the configured Ollama model.</summary>
public sealed class OllamaTextEmbeddingService(
    IEmbeddingGenerator<string, Embedding<float>> generator,
    IOptions<AgentOptions> configuredOptions) : ITextEmbeddingService
{
    private readonly string modelId = configuredOptions.Value.EmbeddingModel;

    public async Task<IReadOnlyList<EmbeddedDocumentChunk>> EmbedChunksAsync(
        IEnumerable<DocumentChunk> chunks,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        cancellationToken.ThrowIfCancellationRequested();

        DocumentChunk[] chunkArray = chunks.ToArray();
        if (chunkArray.Length == 0)
        {
            return Array.Empty<EmbeddedDocumentChunk>();
        }

        if (chunkArray.Any(chunk => chunk is null))
        {
            throw new ArgumentException(
                "The chunk collection cannot contain null items.",
                nameof(chunks));
        }

        if (chunkArray.Any(chunk => string.IsNullOrWhiteSpace(chunk.Text)))
        {
            throw new ArgumentException(
                "Every document chunk must contain text.",
                nameof(chunks));
        }

        GeneratedEmbeddings<Embedding<float>> generated =
            await generator.GenerateAsync(
                chunkArray.Select(chunk => chunk.Text),
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (generated.Count != chunkArray.Length)
        {
            throw new InvalidOperationException(
                $"The embedding provider returned {generated.Count} vectors for {chunkArray.Length} chunks.");
        }

        var embedded = new EmbeddedDocumentChunk[chunkArray.Length];
        int? expectedDimensions = null;
        for (int index = 0; index < chunkArray.Length; index++)
        {
            EmbeddingVector vector = CreateVector(generated[index]);
            expectedDimensions ??= vector.Dimensions;
            if (vector.Dimensions != expectedDimensions.Value)
            {
                throw new InvalidOperationException(
                    "The embedding provider returned vectors with inconsistent dimensions.");
            }

            embedded[index] = new EmbeddedDocumentChunk(chunkArray[index], vector);
        }

        return embedded;
    }

    public async Task<EmbeddingVector> EmbedQueryAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);

        Embedding<float> generated = await generator.GenerateAsync(
            query,
            cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return CreateVector(generated);
    }

    private EmbeddingVector CreateVector(Embedding<float> embedding)
    {
        ArgumentNullException.ThrowIfNull(embedding);

        ReadOnlyMemory<float> values = embedding.Vector;
        if (values.IsEmpty)
        {
            throw new InvalidOperationException(
                "The embedding provider returned an empty vector.");
        }

        foreach (float value in values.Span)
        {
            if (!float.IsFinite(value))
            {
                throw new InvalidOperationException(
                    "The embedding provider returned a non-finite vector value.");
            }
        }

        // Own a copy so callers do not depend on provider buffer lifetime.
        return new EmbeddingVector(modelId, values.ToArray());
    }
}
