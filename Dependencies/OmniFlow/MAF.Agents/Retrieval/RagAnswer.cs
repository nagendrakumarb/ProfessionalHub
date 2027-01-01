namespace OmniFlow.MAF.Agents.Retrieval;

/// <summary>An agent response accompanied by the source passages supplied to it.</summary>
public sealed record RagAnswer(
    string Answer,
    IReadOnlyList<RagCitation> Sources,
    int ContextCharacters);
