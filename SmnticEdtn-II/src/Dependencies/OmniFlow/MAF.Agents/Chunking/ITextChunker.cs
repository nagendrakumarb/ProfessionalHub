namespace OmniFlow.MAF.Agents.Documents.Chunking;

public interface ITextChunker
{
    IReadOnlyList<string> Chunk(
        string text,
        int chunkSize,
        int chunkOverlap);
}