namespace OmniFlow.MAF.Agents.Retrieval;

/// <summary>A prepared bounded prompt and the citations corresponding to its context.</summary>
public sealed record RagPrompt(
    string Text,
    IReadOnlyList<RagCitation> Sources,
    int ContextCharacters);
