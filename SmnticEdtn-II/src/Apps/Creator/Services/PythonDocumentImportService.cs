using System.Text.Json;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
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
        CancellationToken cancellationToken = default,
        IProgress<DocumentImportProgress>? progress = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        if (mode == BulkQuestionImportMode.ManualEntryAndStandardTemplate)
            return await _coordinator.PreviewAsync(sourcePath, mode, cancellationToken);

        var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (extension is ".doc" or ".xls")
            return await _coordinator.PreviewAsync(sourcePath, mode, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        var progressPath = Path.Combine(Path.GetTempPath(), $"creator-import-{Guid.NewGuid():N}.progress.jsonl");
        var stopPath = Path.Combine(Path.GetTempPath(), $"creator-import-{Guid.NewGuid():N}.stop");
        var checkpointRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OpenExamSuite", "Creator", "ImportCheckpoints");
        var sourceIdentity = Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(Path.GetFullPath(sourcePath).ToUpperInvariant())));
        var checkpointPath = Path.Combine(checkpointRoot, $"{sourceIdentity}.checkpoint.json");
        var stopwatch = Stopwatch.StartNew();
        string json;
        var processedProgressLines = 0;
        try
        {
            var extractionTask = Task.Run(
                () => _python.ExtractDocumentJsonWithProgress(sourcePath, progressPath, stopPath, checkpointPath),
                CancellationToken.None);

            while (!extractionTask.IsCompleted)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    await File.WriteAllTextAsync(stopPath, "stop");
                    await extractionTask;
                    cancellationToken.ThrowIfCancellationRequested();
                }

                if (File.Exists(progressPath))
                {
                    try
                    {
                        // Python appends one JSON event per line. Consume every
                        // complete unseen event, not merely the latest snapshot.
                        var lines = await File.ReadAllLinesAsync(progressPath, CancellationToken.None);
                        while (processedProgressLines < lines.Length)
                        {
                            var line = lines[processedProgressLines++];
                            if (string.IsNullOrWhiteSpace(line))
                                continue;
                            try
                            {
                                using var eventDocument = JsonDocument.Parse(line);
                                var item = eventDocument.RootElement;
                                var stage = item.TryGetProperty("stage", out var stageValue)
                                    ? stageValue.GetString() ?? "Processing"
                                    : "Processing";
                                int? completed = item.TryGetProperty("completed", out var completedValue)
                                    && completedValue.TryGetInt32(out var completedNumber) ? completedNumber : null;
                                int? total = item.TryGetProperty("total", out var totalValue)
                                    && totalValue.TryGetInt32(out var totalNumber) ? totalNumber : null;
                                var detail = item.TryGetProperty("detail", out var detailValue)
                                    ? detailValue.GetString()
                                    : null;
                                progress?.Report(new DocumentImportProgress(stage, completed, total, detail, stopwatch.Elapsed));
                            }
                            catch (JsonException)
                            {
                                // The final line may be in the middle of a write.
                                processedProgressLines--;
                                break;
                            }
                        }
                    }
                    catch (IOException) { }
                }

                await Task.WhenAny(extractionTask, Task.Delay(300));
            }

            json = await extractionTask;
        }
        finally
        {
            TryDelete(progressPath);
            TryDelete(stopPath);
            TryDelete(progressPath + ".tmp");
        }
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

        var preview = _coordinator.PreviewFromExtractedData(
            sourcePath,
            extractedText,
            tabularText,
            images);
        var warnings = ReadWarnings(result);
        if (RequiresHumanReview(result))
            warnings.Add("Visual content was processed with OCR. Verify recognized text and image-question associations before importing.");
        return preview with { Warnings = warnings };
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static List<string> ReadWarnings(JsonElement result)
    {
        var warnings = new List<string>();
        if (result.TryGetProperty("warnings", out var extractionWarnings)
            && extractionWarnings.ValueKind == JsonValueKind.Array)
        {
            warnings.AddRange(extractionWarnings.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString())
                .OfType<string>());
        }

        if (result.TryGetProperty("processing_plan", out var plan)
            && plan.TryGetProperty("warnings", out var planWarnings)
            && planWarnings.ValueKind == JsonValueKind.Array)
        {
            warnings.AddRange(planWarnings.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString())
                .OfType<string>());
        }

        if (result.TryGetProperty("ocr_confidence_assessments", out var assessments)
            && assessments.ValueKind == JsonValueKind.Object)
        {
            foreach (var block in assessments.EnumerateObject())
            {
                if (block.Value.ValueKind != JsonValueKind.Array)
                    continue;
                foreach (var assessment in block.Value.EnumerateArray())
                {
                    if (!assessment.TryGetProperty("requires_human_review", out var required)
                        || required.ValueKind != JsonValueKind.True)
                        continue;

                    var band = assessment.TryGetProperty("band", out var bandValue)
                        ? bandValue.GetString() ?? "unavailable"
                        : "unavailable";
                    var rationale = assessment.TryGetProperty("rationale", out var rationaleValue)
                        ? rationaleValue.GetString()
                        : null;
                    var score = assessment.TryGetProperty("raw_score", out var scoreValue)
                        && scoreValue.ValueKind == JsonValueKind.Number
                            ? scoreValue.GetDouble().ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                            : "unavailable";
                    warnings.Add(
                        $"OCR review required for visual asset {block.Name} ({band}; engine score {score}): {rationale} Raw engine scores are not calibrated probabilities.");
                }
            }
        }

        return warnings.Distinct(StringComparer.Ordinal).ToList();
    }

    private static bool RequiresHumanReview(JsonElement result)
    {
        if (!result.TryGetProperty("processing_plan", out var plan)
            || !plan.TryGetProperty("decisions", out var decisions)
            || decisions.ValueKind != JsonValueKind.Array)
            return false;

        return decisions.EnumerateArray().Any(decision =>
            decision.TryGetProperty("requires_human_review", out var required)
            && required.ValueKind == JsonValueKind.True
            && decision.TryGetProperty("actions", out var actions)
            && actions.ValueKind == JsonValueKind.Array
            && actions.EnumerateArray().Any(action =>
                action.ValueKind == JsonValueKind.String && action.GetString() == "ocr"));
    }

    private static string ReadExtractedText(JsonElement result)
    {
        if (result.TryGetProperty("blocks", out var blocks)
            && blocks.ValueKind == JsonValueKind.Array)
        {
            var orderedText = new List<(int Sequence, int Order, string Text)>();
            foreach (var block in blocks.EnumerateArray())
            {
                var sequence = block.TryGetProperty("sequence", out var sequenceValue)
                    && sequenceValue.TryGetInt32(out var parsedSequence)
                    ? parsedSequence
                    : int.MaxValue;

                if (block.TryGetProperty("text", out var blockText)
                    && blockText.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(blockText.GetString()))
                    orderedText.Add((sequence, 0, blockText.GetString()!));

                if (block.TryGetProperty("text_observations", out var observations)
                    && observations.ValueKind == JsonValueKind.Array)
                {
                    foreach (var observation in observations.EnumerateArray())
                    {
                        if (observation.TryGetProperty("text", out var observedText)
                            && observedText.ValueKind == JsonValueKind.String
                            && !string.IsNullOrWhiteSpace(observedText.GetString()))
                            orderedText.Add((sequence, 1, observedText.GetString()!));
                    }
                }
            }

            if (orderedText.Count > 0)
                return string.Join(
                    Environment.NewLine,
                    orderedText.OrderBy(item => item.Sequence).ThenBy(item => item.Order)
                        .Select(item => item.Text));
        }

        if (result.TryGetProperty("full_text", out var fullText)
            && fullText.ValueKind == JsonValueKind.String)
            return fullText.GetString() ?? string.Empty;

        return string.Empty;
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
        var sourceBlocks = result.TryGetProperty("blocks", out var blockArray)
            && blockArray.ValueKind == JsonValueKind.Array
                ? blockArray.EnumerateArray().ToArray()
                : [];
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
                SourceRegion: assetId,
                NearbyText: ReadNearbyText(sourceBlocks, assetId)));
        }
        return assets;
    }

    private static string? ReadNearbyText(JsonElement[] blocks, string? assetId)
    {
        if (string.IsNullOrWhiteSpace(assetId))
            return null;

        var imageBlock = blocks.FirstOrDefault(block =>
            block.TryGetProperty("asset_id", out var asset)
            && asset.ValueKind == JsonValueKind.String
            && asset.GetString() == assetId);
        if (imageBlock.ValueKind != JsonValueKind.Object
            || !imageBlock.TryGetProperty("sequence", out var imageSequenceValue)
            || !imageSequenceValue.TryGetInt32(out var imageSequence))
            return null;

        return blocks
            .Where(block => block.TryGetProperty("sequence", out var sequence)
                && sequence.TryGetInt32(out var value)
                && value < imageSequence)
            .OrderByDescending(block => block.GetProperty("sequence").GetInt32())
            .Select(ReadBlockText)
            .FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
    }

    private static string? ReadBlockText(JsonElement block)
    {
        var parts = new List<string>();
        if (block.TryGetProperty("text", out var text)
            && text.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(text.GetString()))
            parts.Add(text.GetString()!);

        if (block.TryGetProperty("text_observations", out var observations)
            && observations.ValueKind == JsonValueKind.Array)
        {
            parts.AddRange(observations.EnumerateArray()
                .Where(item => item.TryGetProperty("text", out var value)
                    && value.ValueKind == JsonValueKind.String)
                .Select(item => item.GetProperty("text").GetString())
                .OfType<string>()
                .Where(value => !string.IsNullOrWhiteSpace(value)));
        }

        return parts.Count == 0 ? null : string.Join(Environment.NewLine, parts);
    }
}

public sealed record DocumentImportProgress(
    string Stage,
    int? Completed,
    int? Total,
    string? Detail,
    TimeSpan Elapsed);
