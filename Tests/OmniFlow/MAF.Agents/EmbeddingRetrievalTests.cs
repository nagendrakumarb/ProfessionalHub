using OmniFlow.MAF.Agents.Documents;
using OmniFlow.MAF.Agents.Embeddings;
using OmniFlow.MAF.Agents.Retrieval;

namespace OmniFlow.MAF.Agents.Tests;

public sealed class EmbeddingRetrievalTests
{
    [Fact]
    public async Task SearchAsync_RanksByCosineAndKeepsSourceProvenance()
    {
        var service = new EmbeddingRetrievalService(
            new DeterministicTextEmbeddingService(),
            new InMemoryEmbeddingIndex());
        DocumentChunk[] chunks =
        [
            Chunk("leave", "leave entitlement"),
            Chunk("security", "security controls"),
            Chunk("leave-2", "annual leave policy"),
        ];

        await service.IndexChunksAsync(chunks);
        IReadOnlyList<RetrievalResult> results = await service.SearchAsync("leave policy", topK: 2);

        Assert.Equal(["leave", "leave-2"], results.Select(result => result.Chunk.Id));
        Assert.All(results, result => Assert.Equal("policy.txt", result.Chunk.FileName));
        Assert.All(results, result => Assert.InRange(result.Similarity, 0.999f, 1f));
        Assert.Equal(2, results.Count);
    }

    [Fact]
    public void Search_RejectsDifferentEmbeddingModel()
    {
        var index = new InMemoryEmbeddingIndex();
        index.Upsert([Embedded(Chunk("one", "leave"), "model-a", [1f, 0f])]);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => index.Search(new EmbeddingVector("model-b", new float[] { 1f, 0f }), 1));

        Assert.Contains("same model", exception.Message);
    }

    [Fact]
    public void Upsert_RejectsMixedVectorDimensions()
    {
        var index = new InMemoryEmbeddingIndex();
        EmbeddedDocumentChunk[] batch =
        [
            Embedded(Chunk("one", "leave"), "model-a", [1f, 0f]),
            Embedded(Chunk("two", "policy"), "model-a", [1f, 0f, 0f]),
        ];

        Assert.Throws<ArgumentException>(() => index.Upsert(batch));
    }

    [Fact]
    public async Task SearchAsync_RejectsNonPositiveTopK()
    {
        var service = new EmbeddingRetrievalService(
            new DeterministicTextEmbeddingService(),
            new InMemoryEmbeddingIndex());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.SearchAsync("leave", 0));
    }

    private static DocumentChunk Chunk(string id, string text) =>
        new(id, "policy-source", "file:///policies/policy.txt", "policy.txt", 0, text, "hash", 10, 10 + text.Length);

    private static EmbeddedDocumentChunk Embedded(DocumentChunk chunk, string model, float[] vector) =>
        new(chunk, new EmbeddingVector(model, vector));

    private sealed class DeterministicTextEmbeddingService : ITextEmbeddingService
    {
        public Task<IReadOnlyList<EmbeddedDocumentChunk>> EmbedChunksAsync(
            IEnumerable<DocumentChunk> chunks,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<EmbeddedDocumentChunk> embedded = chunks.Select(chunk =>
                Embedded(chunk, "test-model", chunk.Text.Contains("leave", StringComparison.OrdinalIgnoreCase)
                    ? [1f, 0f]
                    : [0f, 1f])).ToArray();
            return Task.FromResult(embedded);
        }

        public Task<EmbeddingVector> EmbedQueryAsync(
            string query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new EmbeddingVector("test-model", new float[] { 1f, 0f }));
    }
}
