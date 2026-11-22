namespace OmniFlow.MAF.Agents.Documents;

public interface IDocumentReader
{
    Task<DocumentContent> ReadAsync(
        string filePath,
        CancellationToken cancellationToken = default);
}
