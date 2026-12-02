using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OmniFlow.MAF.Agents.Documents;
using OmniFlow.MAF.Agents.Embeddings;

namespace OmniFlow.MAF.Agents.Tests;

public sealed class TextEmbeddingServiceTests
{
    [Fact]
    public async Task EmbedChunksAsync_PreservesChunkOrderAndModelMetadata()
    {
        var generator = new DeterministicEmbeddingGenerator();
        var service = CreateService(generator);
        DocumentChunk[] chunks =
        [
            CreateChunk("chunk-a", "first passage"),
            CreateChunk("chunk-b", "second passage"),
        ];

        IReadOnlyList<EmbeddedDocumentChunk> result = await service.EmbedChunksAsync(chunks);

        Assert.Equal(["first passage", "second passage"], generator.Inputs);
        Assert.Equal(chunks.Select(chunk => chunk.Id), result.Select(item => item.Chunk.Id));
        Assert.All(result, item =>
        {
            Assert.Equal("nomic-embed-text", item.Embedding.ModelId);
            Assert.Equal(2, item.Embedding.Dimensions);
        });
    }

    [Fact]
    public async Task EmbedQueryAsync_UsesSameConfiguredModel()
    {
        var generator = new DeterministicEmbeddingGenerator();
        var service = CreateService(generator);

        EmbeddingVector result = await service.EmbedQueryAsync("search query");

        Assert.Equal(["search query"], generator.Inputs);
        Assert.Equal("nomic-embed-text", result.ModelId);
        Assert.Equal(2, result.Dimensions);
    }

    [Fact]
    public async Task EmbedChunksAsync_EmptyInputDoesNotCallProvider()
    {
        var generator = new DeterministicEmbeddingGenerator();
        var service = CreateService(generator);

        Assert.Empty(await service.EmbedChunksAsync([]));
        Assert.Empty(generator.Inputs);
    }

    [Fact]
    public async Task EmbedQueryAsync_RejectsBlankQuery()
    {
        var service = CreateService(new DeterministicEmbeddingGenerator());

        await Assert.ThrowsAsync<ArgumentException>(() => service.EmbedQueryAsync("  "));
    }

    private static OllamaTextEmbeddingService CreateService(DeterministicEmbeddingGenerator generator)
    {
        var options = Options.Create(new AgentOptions { EmbeddingModel = "nomic-embed-text" });
        return new OllamaTextEmbeddingService(generator, options);
    }

    private static DocumentChunk CreateChunk(string id, string text) =>
        new(id, "source-id", "sample://source", "source.txt", 0, text, "hash", 0, text.Length);

    private sealed class DeterministicEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
    {
        public List<string> Inputs { get; } = [];

        public object? GetService(Type serviceType, object? serviceKey = null) =>
            serviceType.IsInstanceOfType(this) ? this : null;

        public void Dispose() { }

        public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
            IEnumerable<string> values,
            EmbeddingGenerationOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            string[] inputs = values.ToArray();
            Inputs.AddRange(inputs);
            var generated = new GeneratedEmbeddings<Embedding<float>>();
            foreach (string input in inputs)
            {
                cancellationToken.ThrowIfCancellationRequested();
                generated.Add(new Embedding<float>(new float[] { input.Length, 1f }));
            }

            return Task.FromResult(generated);
        }
    }
}
