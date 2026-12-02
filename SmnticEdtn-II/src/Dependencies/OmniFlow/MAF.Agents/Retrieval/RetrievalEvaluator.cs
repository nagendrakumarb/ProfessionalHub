namespace OmniFlow.MAF.Agents.Retrieval;

/// <summary>Measures ranking quality against manually judged relevant chunk IDs.</summary>
public sealed class RetrievalEvaluator
{
    public RetrievalEvaluationReport Evaluate(
        IEmbeddingIndex index,
        IEnumerable<QueryEvaluationCase> cases)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(cases);
        QueryEvaluationCase[] evaluationCases = cases.ToArray();
        if (evaluationCases.Length == 0)
            throw new ArgumentException("At least one evaluation case is required.", nameof(cases));

        var results = new List<QueryEvaluationResult>(evaluationCases.Length);
        foreach (QueryEvaluationCase evaluationCase in evaluationCases)
        {
            if (evaluationCase is null)
                throw new ArgumentException("Evaluation cases cannot contain null entries.", nameof(cases));
            if (string.IsNullOrWhiteSpace(evaluationCase.Name))
                throw new ArgumentException("Each evaluation case needs a name.", nameof(cases));
            ArgumentNullException.ThrowIfNull(evaluationCase.Query);
            ArgumentNullException.ThrowIfNull(evaluationCase.RelevantChunkIds);
            if (evaluationCase.RelevantChunkIds.Count == 0)
                throw new ArgumentException("Each evaluation case needs at least one relevant chunk ID.", nameof(cases));
            if (evaluationCase.K <= 0)
                throw new ArgumentOutOfRangeException(nameof(cases), "Each K value must be positive.");

            IReadOnlyList<RetrievalResult> retrieved = index.Search(evaluationCase.Query, evaluationCase.K);
            string[] retrievedIds = retrieved.Select(result => result.Chunk.Id).ToArray();
            int relevantRetrieved = retrievedIds.Count(evaluationCase.RelevantChunkIds.Contains);
            double recall = (double)relevantRetrieved / evaluationCase.RelevantChunkIds.Count;
            double precision = (double)relevantRetrieved / evaluationCase.K;
            int firstRelevantRank = Array.FindIndex(retrievedIds, evaluationCase.RelevantChunkIds.Contains);
            double reciprocalRank = firstRelevantRank < 0 ? 0 : 1d / (firstRelevantRank + 1);

            results.Add(new QueryEvaluationResult(
                evaluationCase.Name,
                evaluationCase.K,
                recall,
                precision,
                reciprocalRank,
                retrievedIds));
        }

        return new RetrievalEvaluationReport(
            results,
            results.Average(result => result.RecallAtK),
            results.Average(result => result.PrecisionAtK),
            results.Average(result => result.ReciprocalRank));
    }
}
