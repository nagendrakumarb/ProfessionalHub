namespace OmniFlow.MAF.Agents.Razor.Contracts;

/// <summary>Structured assistant response that the reusable chat UI can render safely.</summary>
public sealed class AgentAssistantTurn
{
    public string Message { get; set; } = string.Empty;
    public List<string> SuggestedPrompts { get; set; } = [];
    public AgentInteraction? Interaction { get; set; }
    public List<AgentCitation> Citations { get; set; } = [];
}

public enum AgentInteractionKind
{
    SingleChoice,
    MultiSelect,
    Form,
    Confirmation
}

public sealed class AgentInteraction
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public AgentInteractionKind Kind { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string SubmitLabel { get; set; } = "Continue";
    public List<AgentInteractionOption> Options { get; set; } = [];
    public List<AgentInteractionField> Fields { get; set; } = [];
}

public sealed class AgentInteractionOption
{
    public string Value { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public enum AgentInteractionFieldKind
{
    Text,
    TextArea,
    Number,
    Date,
    Select,
    Checkbox
}

public sealed class AgentInteractionField
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public AgentInteractionFieldKind Kind { get; set; }
    public string? Placeholder { get; set; }
    public bool Required { get; set; }
    public List<AgentInteractionOption> Options { get; set; } = [];
}

public sealed class AgentCitation
{
    public string Label { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string? Excerpt { get; set; }
    public string? Uri { get; set; }
}

public sealed record AgentInteractionSubmission(string InteractionId, IReadOnlyDictionary<string, string> Answers);

public sealed record AgentAttachmentContent(
    string FileName,
    string MediaType,
    long Length,
    string? ExtractedText,
    byte[]? ImageBytes);

public sealed record AgentToolActivity(string Name, string Summary, string Status);
