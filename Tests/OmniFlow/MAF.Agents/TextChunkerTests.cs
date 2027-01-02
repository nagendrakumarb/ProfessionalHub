using OmniFlow.MAF.Agents.Chunking;
using OmniFlow.MAF.Agents.Documents;

namespace OmniFlow.MAF.Agents.Tests;

public sealed class TextChunkerTests
{
    private readonly TextChunker chunker = new();

    [Fact]
    public void Chunk_EmptyText_ReturnsNoChunks()
    {
        DocumentContent document = CreateDocument("  \r\n ");

        Assert.Empty(chunker.Chunk(document, chunkSize: 20, chunkOverlap: 2));
    }

    [Fact]
    public void Chunk_LongUnbrokenText_PreservesOverlapAndOffsets()
    {
        DocumentContent document = CreateDocument("ABCDEFGHIJ");

        IReadOnlyList<DocumentChunk> chunks = chunker.Chunk(
            document,
            chunkSize: 4,
            chunkOverlap: 2);

        Assert.Equal(["ABCD", "CDEF", "EFGH", "GHIJ"], chunks.Select(chunk => chunk.Text));
        Assert.Equal([0, 2, 4, 6], chunks.Select(chunk => chunk.StartOffset));
        Assert.Equal([4, 6, 8, 10], chunks.Select(chunk => chunk.EndOffset));
        AssertSourceSlicesMatch(document, chunks);
    }

    [Fact]
    public void Chunk_Prose_PrefersWhitespaceAndKeepsProvenance()
    {
        DocumentContent document = CreateDocument(
            "Alpha beta gamma delta epsilon zeta eta theta");

        IReadOnlyList<DocumentChunk> chunks = chunker.Chunk(
            document,
            chunkSize: 18,
            chunkOverlap: 5);

        Assert.Equal(
            ["Alpha beta gamma", "delta epsilon", "zeta eta theta"],
            chunks.Select(chunk => chunk.Text));
        Assert.Equal([0, 17, 31], chunks.Select(chunk => chunk.StartOffset));
        Assert.Equal([16, 30, 45], chunks.Select(chunk => chunk.EndOffset));
        Assert.All(chunks, chunk =>
        {
            Assert.Equal("policy.txt", chunk.FileName);
            Assert.Equal(document.Source, chunk.Source);
            Assert.Equal(64, chunk.ContentHash.Length);
            Assert.Equal(chunk.Index, Array.IndexOf(chunks.ToArray(), chunk));
        });
        AssertSourceSlicesMatch(document, chunks);
    }

    [Fact]
    public void Chunk_SameDocument_IsDeterministicAndSourceSpecific()
    {
        DocumentContent document = CreateDocument("A policy with enough words to split.");

        IReadOnlyList<DocumentChunk> first = chunker.Chunk(document, 16, 2);
        IReadOnlyList<DocumentChunk> repeated = chunker.Chunk(document, 16, 2);
        IReadOnlyList<DocumentChunk> otherSource = chunker.Chunk(
            document with { Source = "sample://another-policy" },
            16,
            2);

        Assert.Equal(first.Select(chunk => chunk.Id), repeated.Select(chunk => chunk.Id));
        Assert.Equal(first.Select(chunk => chunk.SourceId), repeated.Select(chunk => chunk.SourceId));
        Assert.NotEqual(first[0].SourceId, otherSource[0].SourceId);
        Assert.NotEqual(first[0].Id, otherSource[0].Id);
    }

    [Theory]
    [InlineData(0, 0, "chunkSize")]
    [InlineData(8, -1, "chunkOverlap")]
    [InlineData(8, 8, "chunkOverlap")]
    public void Chunk_InvalidSizes_ThrowsArgumentOutOfRangeException(
        int chunkSize,
        int chunkOverlap,
        string parameterName)
    {
        ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => chunker.Chunk(CreateDocument("some text"), chunkSize, chunkOverlap));

        Assert.Equal(parameterName, exception.ParamName);
    }

    private static DocumentContent CreateDocument(string text) =>
        new("policy.txt", "sample://employee-policy", text);

    private static void AssertSourceSlicesMatch(
        DocumentContent document,
        IReadOnlyList<DocumentChunk> chunks)
    {
        foreach (DocumentChunk chunk in chunks)
        {
            Assert.Equal(
                document.Text[chunk.StartOffset..chunk.EndOffset],
                chunk.Text);
        }
    }
}
