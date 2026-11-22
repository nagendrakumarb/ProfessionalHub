using Microsoft.Extensions.AI;

namespace OmniFlow.MAF.Agents.Tools;

public static class ProjectTools
{
    public static AITool CreateProjectTool()
    {
        return AIFunctionFactory.Create(
            GetCurrentProject);
    }

    public static AITool CreateProjectStatusTool()
    {
        return AIFunctionFactory.Create(
            GetProjectStatus);
    }

    private static string GetCurrentProject()
    {
        Console.WriteLine(
            ">>> GetCurrentProject() EXECUTED <<<");

        return "OmniFlow.MAF";
    }

    private static string GetProjectStatus()
    {
        Console.WriteLine(
            ">>> GetProjectStatus() EXECUTED <<<");

        return "Development";
    }
}