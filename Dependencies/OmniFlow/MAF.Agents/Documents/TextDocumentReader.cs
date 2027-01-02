namespace OmniFlow.MAF.Agents.Documents;

public sealed class TextDocumentReader : IDocumentReader
{
    public async Task<DocumentContent> ReadAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException(
                "File path cannot be empty.",
                nameof(filePath));
        }

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException(
                "Document was not found.",
                filePath);
        }

        var text = await File.ReadAllTextAsync(
            filePath,
            cancellationToken);

        return new DocumentContent(
            FileName: Path.GetFileName(filePath),
            Source: filePath,
            Text: text);
    }
}