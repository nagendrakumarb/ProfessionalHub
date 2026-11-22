namespace OmniFlow.MAF.Agents;

public sealed class AgentOptions
{
    public const string SectionName = "Agents";

    public string Provider { get; set; } = "Ollama";
    public string Endpoint { get; set; } = "http://localhost:11434";
    public string Model { get; set; } = "llama3.2";
    public string SystemPrompt { get; set; } =
       "You are a helpful OmniFlow.MAF AI agent.";
}

