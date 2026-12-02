namespace OmniFlow.MAF.Agents.Documents.Chunking;

public interface ITextChunker
{
    IReadOnlyList<DocumentChunk> Chunk(
        DocumentContent document,
        int chunkSize,
        int chunkOverlap);
}
