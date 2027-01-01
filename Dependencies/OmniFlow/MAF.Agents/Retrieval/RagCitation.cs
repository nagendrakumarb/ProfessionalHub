using OmniFlow.MAF.Agents.Documents;

namespace OmniFlow.MAF.Agents.Retrieval;

/// <summary>Stable source metadata attached to a grounded answer.</summary>
public sealed record RagCitation(
    string CitationId,
    string FileName,
    int StartOffset,
    int EndOffset,
    string ChunkId);
