namespace OmniFlow.MAF.Agents
{
    using Microsoft.Extensions.AI;
    using OmniFlow.MAF.Agents.Tools;

    public sealed class ProjectToolProvider : IAgentToolProvider
    {
        public IReadOnlyCollection<AITool> GetTools()
        {
            return
            [
                ProjectTools.CreateProjectTool(),
            ProjectTools.CreateProjectStatusTool()
            ];
        }
    }
}
