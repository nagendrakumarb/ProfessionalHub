# OmniFlow.MAF.Agents

Reusable Microsoft Agent Framework foundation for OmniFlow.MAF.

## V1 foundation

- Provider-neutral `IAgentFactory` application boundary.
- Microsoft Agent Framework `AIAgent` as the agent runtime abstraction.
- Ollama as the first local provider.
- Configuration-driven endpoint/model selection.
- No dependency on Blazor, SupaBackend, PGMQ, Workflow Foundation, or frontend transport.

## Current scope

This project intentionally starts with the smallest useful Agent Framework boundary. Tools, sessions, structured output,
middleware, skills, workflows, memory, RAG, hosting, and additional model providers are subsequent milestones.
