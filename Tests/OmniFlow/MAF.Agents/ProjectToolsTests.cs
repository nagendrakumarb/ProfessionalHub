namespace OmniFlow.MAF.Agents.Tests
{
    using global::OmniFlow.MAF.Agents.Tools;
    using Microsoft.Extensions.AI;

    public sealed class ProjectToolsTests
    {
        [Fact]
        public void CreateProjectTool_ReturnsTool()
        {
            AITool tool = ProjectTools.CreateProjectTool();

            Assert.NotNull(tool);
        }

        [Fact]
        public void CreateProjectStatusTool_ReturnsTool()
        {
            AITool tool = ProjectTools.CreateProjectStatusTool();

            Assert.NotNull(tool);
        }
    }
}
