using OmniFlow.MAF.Agents.Documents;
using OmniFlow.MAF.Agents.Embeddings;
using OmniFlow.MAF.Agents.Retrieval;

namespace OmniFlow.MAF.Agents.Tests;

public sealed class RetrievalEvaluatorTests
{
    [Fact]
    public void Evaluate_ReportsRecallPrecisionAndMeanReciprocalRank()
    {
        var index = new InMemoryEmbeddingIndex();
        index.Upsert(
        [
            Embedded("a", [1f, 0f]),
            Embedded("b", [0.8f, 0.6f]),
            Embedded("c", [0f, 1f]),
        ]);
        QueryEvaluationCase[] cases =
        [
            new("leave top one", new EmbeddingVector("model", new float[] { 1f, 0f }),
                new HashSet<string>(["a", "c"]), K: 2),
            new("security", new EmbeddingVector("model", new float[] { 0f, 1f }),
                new HashSet<string>(["c"]), K: 3),
        ];

        RetrievalEvaluationReport report = new RetrievalEvaluator().Evaluate(index, cases);

        Assert.Equal(0.75, report.MeanRecallAtK, precision: 6);
        Assert.Equal(5d / 12d, report.MeanPrecisionAtK, precision: 6);
        Assert.Equal(1d, report.MeanReciprocalRank, precision: 6);
        Assert.Equal(["a", "b"], report.Queries[0].RetrievedChunkIds);
        Assert.Equal(0.5, report.Queries[0].RecallAtK, precision: 6);
    }

    [Fact]
    public void Evaluate_RequiresRelevantChunkIds()
    {
        var index = new InMemoryEmbeddingIndex();
        var evaluationCase = new QueryEvaluationCase(
            "empty relevance",
            new EmbeddingVector("model", new float[] { 1f, 0f }),
            new HashSet<string>(),
            1);

        Assert.Throws<ArgumentException>(() => new RetrievalEvaluator().Evaluate(index, [evaluationCase]));
    }

    private static EmbeddedDocumentChunk Embedded(string id, float[] vector)
    {
        var chunk = new DocumentChunk(id, "source", "sample://doc", "doc.txt", 0, id, "hash", 0, id.Length);
        return new EmbeddedDocumentChunk(chunk, new EmbeddingVector("model", vector));
    }
}
