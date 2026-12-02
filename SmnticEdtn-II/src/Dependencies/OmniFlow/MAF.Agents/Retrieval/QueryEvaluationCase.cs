using OmniFlow.MAF.Agents.Embeddings;

namespace OmniFlow.MAF.Agents.Retrieval;

/// <summary>A known query vector and the chunk IDs judged relevant to it.</summary>
public sealed record QueryEvaluationCase(
    string Name,
    EmbeddingVector Query,
    IReadOnlySet<string> RelevantChunkIds,
    int K = 5);
