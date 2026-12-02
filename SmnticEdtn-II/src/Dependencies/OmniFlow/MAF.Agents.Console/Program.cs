
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OmniFlow.MAF.Agents;
using OmniFlow.MAF.Agents.Chunking;
using OmniFlow.MAF.Agents.Documents;
using OmniFlow.MAF.Agents.Documents.Chunking;
using OmniFlow.MAF.Agents.Embeddings;
using OmniFlow.MAF.Agents.ExamAuthoring;
using OmniFlow.MAF.Agents.Retrieval;
using OmniFlow.MAF.Agents.Extensions;
using OmniFlow.MAF.Agents.ConsoleApp;
using OpenExamSuite.Shared.Utilities;

var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

var services = new ServiceCollection();

services.AddOmniFlowMAFAgents(configuration);

// Register the runtime using the configured agent options.
services.AddSingleton<IAgentRuntime>(serviceProvider =>
{
    var factory =
        serviceProvider.GetRequiredService<IAgentFactory>();

    var toolProvider =
        serviceProvider.GetRequiredService<IAgentToolProvider>();

    var options =
        serviceProvider.GetRequiredService<IOptions<AgentOptions>>().Value;

    return factory.CreateRuntime(
        name: "OmniFlow.MAFAgent",
        instructions: options.SystemPrompt,
        tools: toolProvider.GetTools());
});

// Register the session service.
services.AddSingleton<AgentSessionService>();

if (args.Contains("--chunker-only", StringComparer.OrdinalIgnoreCase))
{
    var chunker = new TextChunker();
    VerifyChunks(
        chunker,
        new DocumentContent("sample.txt", "sample://letters", "ABCDEFGHIJ"),
        chunkSize: 4,
        chunkOverlap: 2,
        expected: ["ABCD", "CDEF", "EFGH", "GHIJ"]);
    VerifyChunks(
        chunker,
        new DocumentContent(
            "policy.txt",
            "sample://policy",
            "Alpha beta gamma delta epsilon zeta eta theta"),
        chunkSize: 18,
        chunkOverlap: 5,
        expected: ["Alpha beta gamma", "delta epsilon", "zeta eta theta"]);

    return;
}

if (args.Contains("--rag-prompt-only", StringComparer.OrdinalIgnoreCase))
{
    var promptBuilder = new RagPromptBuilder();
    var result = new RetrievalResult(
        new DocumentChunk("chunk-1", "source-1", "sample://policy", "policy.txt", 0,
            "Employees may request annual leave through their manager.", "hash", 0, 58),
        0.91f);
    RagPrompt prompt = promptBuilder.Build("How do I request leave?", [result], maxContextCharacters: 500);
    if (prompt.Sources.Count != 1 || prompt.Sources[0].CitationId != "S1"
        || !prompt.Text.Contains("untrusted reference data", StringComparison.Ordinal)
        || prompt.ContextCharacters != result.Chunk.Text.Length)
        throw new InvalidOperationException("The grounded prompt verification failed.");

    Console.WriteLine(prompt.Text);
    Console.WriteLine($"Verified {prompt.Sources.Count} source citation(s), {prompt.ContextCharacters} context characters.");
    return;
}

if (args.Contains("--retrieval-eval-only", StringComparer.OrdinalIgnoreCase))
{
    var evaluationIndex = new InMemoryEmbeddingIndex();
    evaluationIndex.Upsert(
    [
        EvaluationVector("annual-leave", [1f, 0f]),
        EvaluationVector("mixed-policy", [0.8f, 0.6f]),
        EvaluationVector("security-policy", [0f, 1f]),
    ]);
    QueryEvaluationCase[] evaluationCases =
    [
        new("leave questions", new EmbeddingVector("demo-model", new float[] { 1f, 0f }),
            new HashSet<string>(["annual-leave", "security-policy"]), K: 2),
        new("security questions", new EmbeddingVector("demo-model", new float[] { 0f, 1f }),
            new HashSet<string>(["security-policy"]), K: 3),
    ];
    RetrievalEvaluationReport report = new RetrievalEvaluator().Evaluate(evaluationIndex, evaluationCases);
    foreach (QueryEvaluationResult query in report.Queries)
        Console.WriteLine($"{query.Name}: Recall@{query.K}={query.RecallAtK:F2}, Precision@{query.K}={query.PrecisionAtK:F2}, RR={query.ReciprocalRank:F2}; got {string.Join(", ", query.RetrievedChunkIds)}");
    Console.WriteLine($"Mean Recall={report.MeanRecallAtK:F2}, Mean Precision={report.MeanPrecisionAtK:F2}, MRR={report.MeanReciprocalRank:F2}");
    return;

    static EmbeddedDocumentChunk EvaluationVector(string id, float[] values)
    {
        var chunk = new DocumentChunk(id, "evaluation-source", "sample://evaluation", "evaluation.txt", 0, id, "hash", 0, id.Length);
        return new EmbeddedDocumentChunk(chunk, new EmbeddingVector("demo-model", values));
    }
}

if (args.Contains("--oef-export-check-only", StringComparer.OrdinalIgnoreCase))
{
    var authored = new AuthoredExamQuestionSet(
        new ExamQuestionSetDraft
        {
            Title = "Export Check",
            Section = "Basics",
            Questions =
            [
                new ExamQuestionDraft
                {
                    Text = "Who approves a leave request?",
                    LearningObjective = "Find the approver",
                    Difficulty = "Easy",
                    Options =
                    [
                        new ExamOptionDraft { Key = "A", Text = "Manager" },
                        new ExamOptionDraft { Key = "B", Text = "Visitor" },
                        new ExamOptionDraft { Key = "C", Text = "Customer" },
                        new ExamOptionDraft { Key = "D", Text = "Nobody" },
                    ],
                    CorrectOption = "A",
                    Explanation = "The policy identifies the manager as the approver.",
                    SourceCitationIds = ["S1"],
                },
            ],
        },
        [new RagCitation("S1", "policy.txt", 0, 40, "chunk-1")]);
    var exporter = new OefExamExporter();
    byte[] oefBytes = exporter.ToOefBytes(exporter.ToOpenExam(authored, "EXPORT-CHECK"));
    var readBack = new Reader().FromOef(new MemoryStream(oefBytes));
    if (!readBack.Success || readBack.Exam?.NumberOfQuestions != 1
        || readBack.Exam.Sections[0].Questions[0].Answer != 'A')
        throw new InvalidOperationException("The generated OEF file did not round-trip through the Professional Hub exam reader.");
    Console.WriteLine($"Verified .oef round-trip: {readBack.Exam.Properties.Title}, {readBack.Exam.NumberOfQuestions} question, correct option A.");
    return;
}

using var serviceProvider =
    services.BuildServiceProvider();

if (args.Contains("--embedding-only", StringComparer.OrdinalIgnoreCase))
{
    ITextEmbeddingService embeddingService = serviceProvider.GetRequiredService<ITextEmbeddingService>();
    var embeddingReader = new TextDocumentReader();
    string embeddingFile = Path.Combine(AppContext.BaseDirectory, "SampleDocuments", "EmployeeLeavePolicy.txt");
    DocumentContent embeddingDocument = await embeddingReader.ReadAsync(embeddingFile);
    IReadOnlyList<DocumentChunk> embeddingChunks = new TextChunker().Chunk(embeddingDocument, 500, 80);
    IReadOnlyList<EmbeddedDocumentChunk> embeddedChunks = await embeddingService.EmbedChunksAsync(embeddingChunks);
    EmbeddingVector queryVector = await embeddingService.EmbedQueryAsync("What is the leave policy?");
    Console.WriteLine($"Embedded {embeddedChunks.Count} chunks and one query with {queryVector.ModelId} ({queryVector.Dimensions} dimensions).");
    return;
}

if (args.Contains("--rag-search-only", StringComparer.OrdinalIgnoreCase))
{
    IRetrievalService retrieval = serviceProvider.GetRequiredService<IRetrievalService>();
    var ragReader = new TextDocumentReader();
    string ragFile = Path.Combine(AppContext.BaseDirectory, "SampleDocuments", "EmployeeLeavePolicy.txt");
    DocumentContent ragDocument = await ragReader.ReadAsync(ragFile);
    IReadOnlyList<DocumentChunk> ragChunks = new TextChunker().Chunk(ragDocument, 500, 80);
    await retrieval.IndexChunksAsync(ragChunks);
    IReadOnlyList<RetrievalResult> results = await retrieval.SearchAsync("What is the leave policy?", topK: 3);
    foreach (RetrievalResult result in results)
        Console.WriteLine($"[{result.Similarity:F3}] {result.Chunk.FileName} ({result.Chunk.StartOffset}..{result.Chunk.EndOffset}): {result.Chunk.Text}");
    return;
}

if (args.Contains("--rag-answer-only", StringComparer.OrdinalIgnoreCase))
{
    var answerReader = new TextDocumentReader();
    string answerFile = Path.Combine(AppContext.BaseDirectory, "SampleDocuments", "EmployeeLeavePolicy.txt");
    DocumentContent answerDocument = await answerReader.ReadAsync(answerFile);
    IReadOnlyList<DocumentChunk> answerChunks = new TextChunker().Chunk(answerDocument, 500, 80);
    IRetrievalService answerRetrieval = serviceProvider.GetRequiredService<IRetrievalService>();
    await answerRetrieval.IndexChunksAsync(answerChunks);
    IAgentRuntime answerRuntime = serviceProvider.GetRequiredService<IAgentRuntime>();
    AgentSession answerSession = await answerRuntime.CreateSessionAsync();
    IRagAnswerService answerService = serviceProvider.GetRequiredService<IRagAnswerService>();
    RagAnswer answer = await answerService.AnswerAsync("What is the leave policy?", answerSession);
    Console.WriteLine(answer.Answer);
    Console.WriteLine("Sources:");
    foreach (RagCitation source in answer.Sources)
        Console.WriteLine($"[{source.CitationId}] {source.FileName} ({source.StartOffset}..{source.EndOffset})");
    return;
}

if (args.Contains("--author-exam", StringComparer.OrdinalIgnoreCase))
{
    string topic = ReadArgument("--topic") ?? "Employee leave policy";
    int questionCount = int.TryParse(ReadArgument("--count"), out int parsedCount) ? parsedCount : 5;
    string outputPath = Path.GetFullPath(ReadArgument("--output")
        ?? Path.Combine(Environment.CurrentDirectory, "artifacts", "exams", "Employee-Leave-RAG.oef"));
    string authoringFile = Path.Combine(AppContext.BaseDirectory, "SampleDocuments", "EmployeeLeavePolicy.txt");
    DocumentContent sourceDocument = await new TextDocumentReader().ReadAsync(authoringFile);
    IReadOnlyList<DocumentChunk> sourceChunks = new TextChunker().Chunk(sourceDocument, 500, 80);
    IRetrievalService authoringRetrieval = serviceProvider.GetRequiredService<IRetrievalService>();
    await authoringRetrieval.IndexChunksAsync(sourceChunks);
    IAgentRuntime authoringRuntime = serviceProvider.GetRequiredService<IAgentRuntime>();
    AgentSession authoringSession = await authoringRuntime.CreateSessionAsync();
    IExamQuestionAuthoringService authoring = serviceProvider.GetRequiredService<IExamQuestionAuthoringService>();
    AuthoredExamQuestionSet authoredSet = await authoring.GenerateAsync(topic, questionCount, authoringSession);
    var exporter = new OefExamExporter();
    var exam = exporter.ToOpenExam(authoredSet, "EMP-LEAVE-RAG", passmark: 70, timeLimitMinutes: 20);
    byte[] oef = exporter.ToOefBytes(exam);
    var roundTrip = new Reader().FromOef(new MemoryStream(oef));
    if (!roundTrip.Success || roundTrip.Exam?.NumberOfQuestions != questionCount)
        throw new InvalidDataException("Generated exam did not pass the Professional Hub .oef reader check.");

    Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
    await File.WriteAllBytesAsync(outputPath, oef);
    string provenancePath = Path.ChangeExtension(outputPath, ".sources.json");
    await File.WriteAllTextAsync(provenancePath, exporter.ToProvenanceJson(authoredSet));
    Console.WriteLine($"Created {questionCount} question(s): {outputPath}");
    Console.WriteLine($"Authoring provenance: {provenancePath}");
    Console.WriteLine("Review every question and answer before publishing. Use Windows Creator → Publish to GitHub so the exam is added to the site's published manifest.");
    return;
}

var runtime =
    serviceProvider.GetRequiredService<IAgentRuntime>();

var sessionService =
    serviceProvider.GetRequiredService<AgentSessionService>();

// Create a new conversation.
var sessionId = Guid.NewGuid().ToString();

Console.WriteLine("=== SESSION ===");
Console.WriteLine($"Session ID: {sessionId}");

// First prompt.
var session = await runtime.CreateSessionAsync();

var response1 = await runtime.RunAsync(
    "My project is called OmniFlow.",
    session);

Console.WriteLine();
Console.WriteLine("=== RESPONSE 1 ===");
Console.WriteLine(response1.Text);

// Save the conversation.
await sessionService.SaveAsync(
    sessionId,
    session);

// Restore the conversation.
var restoredSession =
    await sessionService.RestoreAsync(sessionId);

if (restoredSession is null)
{
    throw new InvalidOperationException(
        "Could not restore the agent session.");
}

// Second prompt using the restored conversation.
var response2 = await runtime.RunAsync(
    "What is my project called?",
    restoredSession);

Console.WriteLine();
Console.WriteLine("=== RESPONSE 2 ===");
Console.WriteLine(response2.Text);

// Save the updated conversation.
await sessionService.SaveAsync(
    sessionId,
    restoredSession);

Console.WriteLine();
Console.WriteLine("=== SESSION TEST COMPLETED ===");


// ------------------------------------------------------------
// P2.1 Document Ingestion — TXT document reading
// ------------------------------------------------------------

// Define the path of the sample document.
var filePath = Path.Combine(
    AppContext.BaseDirectory,
    "SampleDocuments",
    "EmployeeLeavePolicy.txt");

// Create the document reader.
var reader = new TextDocumentReader();

// Read the document and extract its content.
var document = await reader.ReadAsync(filePath);

// Display the extracted document information.
Console.WriteLine();
Console.WriteLine("=== DOCUMENT INGESTION ===");
Console.WriteLine($"File: {document.FileName}");
Console.WriteLine($"Source: {document.Source}");
Console.WriteLine();
Console.WriteLine("=== EXTRACTED DOCUMENT CONTENT ===");
Console.WriteLine(document.Text);
Console.WriteLine("===============================");

static void VerifyChunks(
    ITextChunker chunker,
    DocumentContent document,
    int chunkSize,
    int chunkOverlap,
    IReadOnlyList<string> expected)
{
    IReadOnlyList<DocumentChunk> chunks = chunker.Chunk(document, chunkSize, chunkOverlap);
    if (!chunks.Select(chunk => chunk.Text).SequenceEqual(expected))
    {
        throw new InvalidOperationException(
            $"Chunk output did not match the expected result: {string.Join(" | ", chunks.Select(chunk => chunk.Text))}");
    }

    IReadOnlyList<DocumentChunk> repeated = chunker.Chunk(document, chunkSize, chunkOverlap);
    if (!chunks.Select(chunk => chunk.Id).SequenceEqual(repeated.Select(chunk => chunk.Id)))
    {
        throw new InvalidOperationException("Chunk IDs were not stable across repeated ingestion.");
    }

    if (chunks.Select(chunk => chunk.Id).Distinct().Count() != chunks.Count)
    {
        throw new InvalidOperationException("Chunk IDs must be unique within a document.");
    }

    if (chunks.Count > 0)
    {
        DocumentContent alternateSource = document with
        {
            Source = $"{document.Source}/alternate"
        };
        DocumentChunk alternateChunk = chunker
            .Chunk(alternateSource, chunkSize, chunkOverlap)
            .First();
        if (chunks[0].SourceId == alternateChunk.SourceId
            || chunks[0].Id == alternateChunk.Id)
        {
            throw new InvalidOperationException("Chunk identity must include its source.");
        }
    }

    foreach (DocumentChunk chunk in chunks)
    {
        string sourceSlice = document.Text[chunk.StartOffset..chunk.EndOffset];
        string expectedHash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(chunk.Text)))
            .ToLowerInvariant();
        if (sourceSlice != chunk.Text
            || chunk.Source != document.Source
            || chunk.ContentHash != expectedHash)
        {
            throw new InvalidOperationException(
                $"Chunk {chunk.Index} did not preserve source offsets, locator, and content hash.");
        }
    }

    Console.WriteLine($"Verified {chunks.Count} chunks from {document.FileName}:");
    foreach (DocumentChunk chunk in chunks)
    {
        Console.WriteLine($"- [{chunk.StartOffset}..{chunk.EndOffset}] {chunk.Text}");
    }
}

string? ReadArgument(string name)
{
    int index = Array.FindIndex(args, value => string.Equals(value, name, StringComparison.OrdinalIgnoreCase));
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}


// ------------------------------------------------------------
// P1.6 Structured Output — retained for later training/testing
// ------------------------------------------------------------

// AgentResponse<AgentDecision> agentResponse =
//     await agent.RunAsync<AgentDecision>(
//         """
//         Evaluate this rule:
//
//         "A job must have a salary listed to be considered valid."
//
//         Return a decision, a confidence value between 0 and 1,
//         and a short reason.
//         """,
//         session);
//
// AgentDecision decision = agentResponse.Result;
//
// Console.WriteLine("=== STRUCTURED DECISION ===");
// Console.WriteLine($"Decision: {decision.Decision}");
// Console.WriteLine($"Confidence: {decision.Confidence}");
// Console.WriteLine($"Reason: {decision.Reason}");
// Console.WriteLine("============================");


// ------------------------------------------------------------
// P1.5 Streaming — retained for later training/testing
// ------------------------------------------------------------

// await foreach (AgentResponseUpdate update in
//     agent.RunStreamingAsync(
//         "Tell me a short story about a developer building an AI application.",
//         session))
// {
//     Console.Write(update.Text);
// }


// ------------------------------------------------------------
// P1.4 Session / Memory — retained for later training/testing
// ------------------------------------------------------------

// var response1 = await agent.RunAsync(
//     "My name is Alex. Remember that for this conversation.",
//     session);
//
// Console.WriteLine();
// Console.WriteLine("=== RESPONSE 1 ===");
// Console.WriteLine(response1);
//
// AgentResponse response2 = await agent.RunAsync(
//     "What is my name?",
//     session);
//
// Console.WriteLine();
// Console.WriteLine("=== RESPONSE 2 ===");
// Console.WriteLine(response2);
