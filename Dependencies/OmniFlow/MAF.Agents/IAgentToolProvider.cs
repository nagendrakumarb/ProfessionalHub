namespace OmniFlow.MAF.Agents
{
    using Microsoft.Extensions.AI;

    public interface IAgentToolProvider
    {
        IReadOnlyCollection<AITool> GetTools();
    }
}
