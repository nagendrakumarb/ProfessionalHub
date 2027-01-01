namespace OmniFlow.MAF.Agents.Documents;

/// <summary>A text passage with provenance for retrieval and source citations.</summary>
/// <param name="Id">Deterministic identifier for the source, position, offsets, and content.</param>
/// <param name="SourceId">Deterministic opaque identifier derived from the source locator.</param>
/// <param name="Source">Original locator; keep this value out of model prompts.</param>
/// <param name="FileName">Display name suitable for a citation label.</param>
/// <param name="Index">Zero-based position in the document.</param>
/// <param name="Text">Trimmed passage text.</param>
/// <param name="ContentHash">Lowercase hexadecimal SHA-256 hash of <paramref name="Text"/>.</param>
/// <param name="StartOffset">Inclusive UTF-16 offset in the original document text.</param>
/// <param name="EndOffset">Exclusive UTF-16 offset in the original document text.</param>
public sealed record DocumentChunk(
    string Id,
    string SourceId,
    string Source,
    string FileName,
    int Index,
    string Text,
    string ContentHash,
    int StartOffset,
    int EndOffset);
