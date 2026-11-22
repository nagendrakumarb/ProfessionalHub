
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OmniFlow.MAF.Agents;
using OmniFlow.MAF.Agents.Chunking;
using OmniFlow.MAF.Agents.Documents;
using OmniFlow.MAF.Agents.Extensions;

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

var chunker = new TextChunker();

var result = chunker.Chunk("ABCDEFGHIJ", 4, 2);

Console.WriteLine("Generated chunks:");

foreach (var chunk in result)
{
    Console.WriteLine(chunk);
}
//return;

using var serviceProvider =
    services.BuildServiceProvider();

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
