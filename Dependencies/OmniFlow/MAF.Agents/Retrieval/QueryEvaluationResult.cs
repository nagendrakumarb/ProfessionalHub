namespace OmniFlow.MAF.Agents.Retrieval;

/// <summary>Per-query retrieval quality metrics at the configured K.</summary>
public sealed record QueryEvaluationResult(
    string Name,
    int K,
    double RecallAtK,
    double PrecisionAtK,
    double ReciprocalRank,
    IReadOnlyList<string> RetrievedChunkIds);

/// <summary>Aggregate retrieval metrics for a fixed evaluation set.</summary>
public sealed record RetrievalEvaluationReport(
    IReadOnlyList<QueryEvaluationResult> Queries,
    double MeanRecallAtK,
    double MeanPrecisionAtK,
    double MeanReciprocalRank);
