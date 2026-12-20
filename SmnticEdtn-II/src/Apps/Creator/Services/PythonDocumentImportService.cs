using System.Text;
using System.Text.Json;
using OpenExamSuite.Creator.Engine.Services;

namespace OpenExamSuite.Creator.Services;

/// <summary>
/// Adapts the domain-neutral Python extraction result into Creator's editable question-review model.
/// Question interpretation remains in Creator; parsing and document structure come from Python.
/// </summary>
public sealed class PythonDocumentImportService
{
    private readonly PythonDocumentIntelligenceService _python;
    private readonly BulkQuestionImportCoordinator _coordinator = new();

    public PythonDocumentImportService(PythonDocumentIntelligenceService python)
    {
        _python = python;
    }

    public async Task<BulkImportPreview> PreviewAsync(
        string sourcePath,
        BulkQuestionImportMode mode,
        CancellationToken cancellationToken = default)
    {
        if (mode == BulkQuestionImportMode.ManualEntryAndStandardTemplate)
            return await _coordinator.PreviewAsync(sourcePath, mode, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        var json = await Task.Run(
            () => _python.ExtractDocumentJson(sourcePath),
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("success", out var success) || !success.GetBoolean())
        {
            var error = root.TryGetProperty("error", out var errorElement)
                ? errorElement
                : default;
            var type = error.ValueKind == JsonValueKind.Object
                && error.TryGetProperty("type", out var typeElement)
                ? typeElement.GetString()
                : "PythonExtractionError";
            var message = error.ValueKind == JsonValueKind.Object
                && error.TryGetProperty("message", out var messageElement)
                ? messageElement.GetString()
                : "The Python document engine did not return an extraction result.";
            throw new InvalidOperationException($"{type}: {message}");
        }

        var result = root.GetProperty("result");
        var extractedText = ReadExtractedText(result);
        var tabularText = ReadTabularText(result);
        var images = ReadImages(result, sourcePath);

        return _coordinator.PreviewFromExtractedData(
            sourcePath,
            extractedText,
            tabularText,
            images);
    }

    private static string ReadExtractedText(JsonElement result)
    {
        if (result.TryGetProperty("full_text", out var fullText)
            && fullText.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(fullText.GetString()))
            return fullText.GetString()!;

        if (!result.TryGetProperty("text", out var segments)
            || segments.ValueKind != JsonValueKind.Array)
            return string.Empty;

        return string.Join(
            Environment.NewLine,
            segments.EnumerateArray()
                .Where(segment => segment.TryGetProperty("text", out var value)
                    && value.ValueKind == JsonValueKind.String)
                .Select(segment => segment.GetProperty("text").GetString())
                .Where(value => !string.IsNullOrWhiteSpace(value)));
    }

    private static string ReadTabularText(JsonElement result)
    {
        if (!result.TryGetProperty("tables", out var tables)
            || tables.ValueKind != JsonValueKind.Array)
            return string.Empty;

        var renderedTables = new List<string>();
        foreach (var table in tables.EnumerateArray())
        {
            if (!table.TryGetProperty("cells", out var cells)
                || cells.ValueKind != JsonValueKind.Array)
                continue;

            var values = new Dictionary<(int Row, int Column), string>();
            foreach (var cell in cells.EnumerateArray())
            {
                var row = ReadInt(cell, "start_row");
                var column = ReadInt(cell, "start_column");
                if (row is null || column is null
                    || !cell.TryGetProperty("text", out var text)
                    || text.ValueKind != JsonValueKind.String)
                    continue;
                values[(row.Value, column.Value)] = text.GetString() ?? string.Empty;
            }

            if (values.Count == 0)
                continue;

            var maxRow = values.Keys.Max(key => key.Row);
            var maxColumn = values.Keys.Max(key => key.Column);
            var lines = new List<string>();
            for (var row = 0; row <= maxRow; row++)
            {
                var columns = new string[maxColumn + 1];
                for (var column = 0; column <= maxColumn; column++)
                    columns[column] = values.GetValueOrDefault((row, column), string.Empty);
                lines.Add(string.Join('\t', columns));
            }
            renderedTables.Add(string.Join(Environment.NewLine, lines));
        }

        return string.Join(Environment.NewLine + Environment.NewLine, renderedTables);
    }

    private static int? ReadInt(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt32(out var result))
            return null;
        return result;
    }

    private static IReadOnlyList<PuzzleImageAsset> ReadImages(JsonElement result, string sourcePath)
    {
        if (!result.TryGetProperty("images", out var images)
            || images.ValueKind != JsonValueKind.Array)
            return [];

        var sourceName = Path.GetFileName(sourcePath);
        var assets = new List<PuzzleImageAsset>();
        foreach (var image in images.EnumerateArray())
        {
            if (!image.TryGetProperty("data_base64", out var data)
                || data.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(data.GetString()))
                continue;

            var bytes = Convert.FromBase64String(data.GetString()!);
            if (bytes.Length == 0)
                continue;

            var assetId = image.TryGetProperty("id", out var id)
                ? id.GetString()
                : null;
            assets.Add(new PuzzleImageAsset(
                sourceName,
                assets.Count + 1,
                bytes,
                SourceRegion: assetId));
        }
        return assets;
    }
}
