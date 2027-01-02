using OmniFlow.MAF.Agents.Documents;
using OmniFlow.MAF.Agents.Embeddings;

namespace OmniFlow.MAF.Agents.Retrieval;

/// <summary>A source passage and its cosine similarity to the search query.</summary>
public sealed record RetrievalResult(DocumentChunk Chunk, float Similarity);
