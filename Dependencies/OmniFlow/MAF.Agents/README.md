# OmniFlow.MAF.Agents

Reusable Microsoft Agent Framework foundation for OmniFlow.MAF.

## V1 foundation

- Provider-neutral `IAgentFactory` application boundary.
- Microsoft Agent Framework `AIAgent` as the agent runtime abstraction.
- Ollama as the first local provider.
- Configuration-driven endpoint/model selection.
- No dependency on Blazor, SupaBackend, PGMQ, Workflow Foundation, or frontend transport.

This project is a class library. The runnable local smoke-test consumer lives in
`../MAF.Agents.Console`, and deterministic unit tests live in
`../../../Tests/OmniFlow/MAF.Agents`.

## Run the local console demo

Ensure Ollama is running and that the model configured in the console project's
`appsettings.json` is installed. Then run from the repository root:

```powershell
dotnet run --project src/Dependencies/OmniFlow/MAF.Agents.Console/OmniFlow.MAF.Agents.Console.csproj
```

The console project is a consumer of the library. Features remain available as
ordinary in-process C# methods; no HTTP API is required for these exercises.

## RAG groundwork

`IDocumentReader.ReadAsync` returns a `DocumentContent`. Pass that value to
`ITextChunker.Chunk(document, chunkSize, chunkOverlap)` to produce
`DocumentChunk` records with deterministic IDs, an opaque source ID, source locator,
display filename, SHA-256 content hash, and start/end offsets. Offsets are
zero-based UTF-16 positions into the original text, with an exclusive end.

`chunkSize` and `chunkOverlap` currently count UTF-16 code units, not model
tokens. The source locator is metadata and must not be copied into a model prompt.
`ITextEmbeddingService` generates vectors for document chunks and queries using
the configured `Agents:EmbeddingModel` through Microsoft.Extensions.AI's
`IEmbeddingGenerator<string, Embedding<float>>`. Ollama's chat model and embedding
model are separate settings; install the configured embedding model locally with
`ollama pull nomic-embed-text` before running this feature.

`IRetrievalService` uses the embedding service plus `IEmbeddingIndex` to index
chunks and return the top matches by cosine similarity. The default
`InMemoryEmbeddingIndex` is process-local and intended for learning or small
single-process scenarios; it is not durable, distributed, or suitable as the
production Professional Hub index. Search results retain filenames and offsets
for source citations.

`IRagAnswerService.AnswerAsync` combines retrieval with the existing
`IAgentRuntime.RunAsync` method. It escapes question and passage text, labels
passages as untrusted data, applies a character budget, and returns citation
metadata separately from model output. The model is asked to cite IDs such as
`[S1]`; citation metadata itself comes from retrieved chunks. The character
budget is a simple guard, not an exact tokenizer budget.

`RetrievalEvaluator` compares ranked chunk IDs with manually judged relevant
chunk IDs. It reports Recall@K, Precision@K, and reciprocal rank per question,
then averages them. This measures retrieval separately from answer quality and
requires a representative, human-reviewed evaluation set to be meaningful.

Run the deterministic chunking and provenance demonstration without Ollama:

```powershell
dotnet run --project src/Dependencies/OmniFlow/MAF.Agents.Console/OmniFlow.MAF.Agents.Console.csproj -- --chunker-only
```

To call Ollama for chunk and query embeddings:

```powershell
dotnet run --project src/Dependencies/OmniFlow/MAF.Agents.Console/OmniFlow.MAF.Agents.Console.csproj -- --embedding-only
```

To index the sample policy and retrieve its closest passages (Ollama required):

```powershell
dotnet run --project src/Dependencies/OmniFlow/MAF.Agents.Console/OmniFlow.MAF.Agents.Console.csproj -- --rag-search-only
```

To inspect the bounded, escaped prompt and citation labels without calling Ollama:

```powershell
dotnet run --project src/Dependencies/OmniFlow/MAF.Agents.Console/OmniFlow.MAF.Agents.Console.csproj -- --rag-prompt-only
```

To run the deterministic vector ranking evaluation without Ollama:

```powershell
dotnet run --project src/Dependencies/OmniFlow/MAF.Agents.Console/OmniFlow.MAF.Agents.Console.csproj -- --retrieval-eval-only
```

To run end-to-end RAG against Ollama, including answer generation:

```powershell
dotnet run --project src/Dependencies/OmniFlow/MAF.Agents.Console/OmniFlow.MAF.Agents.Console.csproj -- --rag-answer-only
```

## Current scope

The current learning scope now includes document reading, chunk provenance,
Ollama embeddings, in-memory similarity retrieval, and grounded answer assembly.
Durable persistence, token-aware context packing, answer-quality evaluation,
and hosting integration remain later milestones.
