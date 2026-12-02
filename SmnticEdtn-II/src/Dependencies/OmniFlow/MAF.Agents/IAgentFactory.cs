using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace OmniFlow.MAF.Agents;

public interface IAgentFactory
{
    AIAgent CreateAgent(
    string name,
    string instructions,
    IEnumerable<AITool>? tools = null);

    IAgentRuntime CreateRuntime(
     string name,
     string instructions,
     IEnumerable<AITool>? tools = null);

    IAgentRuntime CreateRuntime(
        string name,
        string instructions,
        AgentOptions connection,
        IEnumerable<AITool>? tools = null);
}
