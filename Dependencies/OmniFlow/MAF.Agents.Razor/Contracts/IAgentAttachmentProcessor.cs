using Microsoft.AspNetCore.Components.Forms;

namespace OmniFlow.MAF.Agents.Razor.Contracts;

/// <summary>Consumer-provided, bounded parser for browser-selected files.</summary>
public interface IAgentAttachmentProcessor
{
    Task<AgentAttachmentContent> ProcessAsync(IBrowserFile file, CancellationToken cancellationToken = default);
}
