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
        IProgress<DocumentImportProgress>? progress = null,
        IProgress<DocumentImportRecord>? recordProgress = null,
        bool oneQuestionPerEmbeddedPdfImage = false,
        bool forceFreshExtraction = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        if (mode == BulkQuestionImportMode.ManualEntryAndStandardTemplate)
            return await _coordinator.PreviewAsync(sourcePath, mode, cancellationToken);

        var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
        // Image-only PDFs must use the same progressive Python pipeline as every other
        // supported document. Its question policy recognizes a single visual-only
        // question, and the CSnakes adapter invokes local Qwen before publishing the
        // completed record. The legacy C# image shortcut bypassed that entire path.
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
        if (forceFreshExtraction && File.Exists(checkpointPath))
        {
            // An explicit Upload is a fresh extraction request, not a resume.
            // Keep Creator's corrected review drafts, but discard the engine checkpoint
            // so the selected source is actually processed again.
            File.Delete(checkpointPath);
        }
        var stopwatch = Stopwatch.StartNew();
        if (extension is ".pdf" or ".docx" or ".pptx" or ".xlsx" or ".xlsm"
            or ".csv" or ".txt" or ".md" or ".markdown")
        {
            return await PreviewProgressiveDocumentAsync(
                sourcePath, progressPath, stopPath, checkpointPath,
                stopwatch, cancellationToken, progress, recordProgress);
        }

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
                                progress?.Report(new DocumentImportProgress(stage, completed, total, detail, stopwatch.Elapsed)
                    {
                        RawEventJson = item.GetRawText()
                    });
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

    /// <summary>
    /// Rebuilds an editable review preview from records already delivered to the
    /// Creator UI when the extraction call exits exceptionally or is cancelled.
    /// </summary>
    public BulkImportPreview PreviewFromCompletedRecords(
        string sourcePath,
        IReadOnlyCollection<DocumentImportRecord> records)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentNullException.ThrowIfNull(records);

        var progressiveRecords = records
            .Where(record => !string.IsNullOrWhiteSpace(record.RecordId))
            .GroupBy(record => record.RecordId, StringComparer.Ordinal)
            .Select(group => group.First())
            .Select(record => new ProgressiveQuestionRecord(
                record.Ordinal, record.Text, record.Options, record.Answers,
                record.Explanations, record.SourceLocation, record.RequiresHumanReview, record.Images))
            .ToList();
        var preview = _coordinator.PreviewFromProgressiveRecords(
            sourcePath, progressiveRecords, []);
        var warnings = preview.Warnings.ToList();
        warnings.Add("Extraction ended before normal completion. Records already delivered by the extractor are preserved for review.");
        return preview with { Warnings = warnings.Distinct(StringComparer.Ordinal).ToList() };
    }

    private async Task<BulkImportPreview> PreviewProgressiveDocumentAsync(
        string sourcePath,
        string progressPath,
        string stopPath,
        string checkpointPath,
        Stopwatch stopwatch,
        CancellationToken cancellationToken,
        IProgress<DocumentImportProgress>? progress,
        IProgress<DocumentImportRecord>? recordProgress)
    {
        var reviewFlags = new List<bool>();
        var textParts = new List<string>();
        var images = new List<PuzzleImageAsset>();
        var completedRecords = new List<DocumentImportRecord>();
        var seenRecordIds = new HashSet<string>(StringComparer.Ordinal);
        long processedBytes = 0;
        var pendingLineBytes = new List<byte>();
        var requiresReview = false;
        string response = "{}";
        Exception? extractionTaskFailure = null;
        var stopRequested = false;
        try
        {
            var extractionTask = Task.Run(
                () => _python.ExtractQuestionsJsonlWithProgress(
                    sourcePath, progressPath, stopPath, checkpointPath),
                CancellationToken.None);

            while (!extractionTask.IsCompleted)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    await File.WriteAllTextAsync(stopPath, "stop");
                    try
                    {
                        response = await extractionTask;
                    }
                    catch (Exception exception)
                    {
                        // A worker failure must not prevent us from draining records
                        // already durably written to the progress stream.
                        extractionTaskFailure = exception;
                    }
                    stopRequested = true;
                    break;
                }

                // Cancellation is a safe-stop request, not permission to abandon
                // already-written events. Keep draining the progress stream until
                // Python confirms its boundary and returns its partial result.
                processedBytes = await ConsumeProgressiveDocumentEventsAsync(
                    sourcePath, progressPath, reviewFlags, textParts, images, completedRecords, seenRecordIds,
                    processedBytes, pendingLineBytes, stopwatch, progress, recordProgress,
                    CancellationToken.None);
                await Task.WhenAny(extractionTask, Task.Delay(250));
            }

            if (!stopRequested)
            {
                try
                {
                    response = await extractionTask;
                }
                catch (Exception exception)
                {
                    extractionTaskFailure = exception;
                }
            }

            // Always drain the final complete JSONL events, even if the Python
            // worker faulted after publishing earlier completed records.
            processedBytes = await ConsumeProgressiveDocumentEventsAsync(
                sourcePath, progressPath, reviewFlags, textParts, images, completedRecords, seenRecordIds,
                processedBytes, pendingLineBytes, stopwatch, progress, recordProgress,
                CancellationToken.None);
        }
        finally
        {
            TryDelete(progressPath);
            TryDelete(stopPath);
            TryDelete(progressPath + ".tmp");
        }

        using var responseDocument = JsonDocument.Parse(response);
        var root = responseDocument.RootElement;
        var extractionSucceeded = extractionTaskFailure is null
            && root.TryGetProperty("success", out var success)
            && success.ValueKind == JsonValueKind.True;
        string? extractionFailure = null;
        if (!extractionSucceeded)
        {
            if (extractionTaskFailure is not null)
            {
                // Preserve the complete managed/Python interop exception chain.
                // GetBaseException().Message alone hides the CSnakes boundary and
                // makes runtime-version mismatches indistinguishable from core bugs.
                extractionFailure =
                    $"Python worker exception ({extractionTaskFailure.GetType().FullName}):"
                    + Environment.NewLine + extractionTaskFailure;
            }
            else
            {
                var error = root.TryGetProperty("error", out var errorElement)
                    ? errorElement : default;
                var errorType = error.ValueKind == JsonValueKind.Object
                    && error.TryGetProperty("type", out var typeValue)
                    ? typeValue.GetString() : "PythonExtractionError";
                var errorMessage = error.ValueKind == JsonValueKind.Object
                    && error.TryGetProperty("message", out var messageValue)
                    ? messageValue.GetString() : "Progressive document extraction failed.";
                extractionFailure = $"{errorType}: {errorMessage}";
                // Preserve the pinned Python bridge's traceback and runtime identity
                // in Task Center; source-unit ordering failures need their exact indices.
                if (error.ValueKind == JsonValueKind.Object
                    && error.TryGetProperty("traceback", out var tracebackValue)
                    && tracebackValue.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(tracebackValue.GetString()))
                {
                    extractionFailure += Environment.NewLine
                        + "Python traceback:" + Environment.NewLine
                        + tracebackValue.GetString();
                }
                if (error.ValueKind == JsonValueKind.Object
                    && error.TryGetProperty("runtime", out var runtimeValue)
                    && runtimeValue.ValueKind == JsonValueKind.Object)
                {
                    extractionFailure += Environment.NewLine
                        + "Python runtime identity:" + Environment.NewLine
                        + runtimeValue.GetRawText();
                }
            }

            // A later source unit may fail after earlier records have been durably
            // published. Never discard those completed records because of that failure.
            if (completedRecords.Count == 0 && textParts.Count == 0 && images.Count == 0)
                throw new InvalidOperationException(extractionFailure);
        }

        requiresReview = reviewFlags.Any(flag => flag);

        var progressiveRecords = completedRecords.Select(record => new ProgressiveQuestionRecord(
            record.Ordinal, record.Text, record.Options, record.Answers,
            record.Explanations, record.SourceLocation, record.RequiresHumanReview, record.Images)).ToList();
        // Progressive images stay attached to their completed record. Do not pass
        // the flattened diagnostic collection through the legacy text matcher.
        var preview = _coordinator.PreviewFromProgressiveRecords(
            sourcePath, progressiveRecords, []);
        var warnings = preview.Warnings.ToList();
        if (requiresReview)
            warnings.Add("One or more progressively detected questions require human review. Verify wording, options, answers and image associations.");
        if (!string.IsNullOrWhiteSpace(extractionFailure))
            warnings.Add($"Extraction stopped after a later processing error. Previously completed records are preserved for review: {extractionFailure}");
        if (stopRequested || (root.TryGetProperty("stopped", out var stopped) && stopped.ValueKind == JsonValueKind.True))
            warnings.Add("Processing stopped at a safe boundary. Completed questions are available below for review and import; resume to continue the remaining source.");
        return preview with { Warnings = warnings.Distinct(StringComparer.Ordinal).ToList() };
    }

    internal static DocumentImportProgress CreateProgress(JsonElement item, TimeSpan elapsed)
    {
        var stage = item.TryGetProperty("stage", out var stageValue)
            ? stageValue.GetString() ?? "Processing" : "Processing";
        int? completed = item.TryGetProperty("completed", out var completedValue)
            && completedValue.TryGetInt32(out var completedNumber) ? completedNumber : null;
        int? total = item.TryGetProperty("total", out var totalValue)
            && totalValue.TryGetInt32(out var totalNumber) ? totalNumber : null;
        var detailParts = new List<string>();
        if (item.TryGetProperty("detail", out var detailValue)
            && detailValue.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(detailValue.GetString()))
            detailParts.Add(detailValue.GetString()!);
        foreach (var property in item.EnumerateObject())
        {
            if (property.Name is "event" or "stage" or "detail" or "completed" or "total"
                or "raw_extraction" or "_diagnostic") continue;
            var value = property.Value.ValueKind switch
            {
                JsonValueKind.String => property.Value.GetString(),
                JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => property.Value.ToString(),
                JsonValueKind.Array => string.Join(", ", property.Value.EnumerateArray().Select(value => value.ToString())),
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                _ => property.Value.GetRawText()
            };
            if (!string.IsNullOrWhiteSpace(value))
                detailParts.Add($"{property.Name.Replace("_", " ")}: {value}");
        }
        return new DocumentImportProgress(stage, completed, total,
            detailParts.Count == 0 ? null : string.Join(" · ", detailParts), elapsed)
        {
            RawEventJson = item.GetRawText()
        };
    }

    internal async Task<long> ConsumeProgressiveDocumentEventsAsync(
        string sourcePath,
        string progressPath,
        List<bool> reviewFlags,
        List<string> textParts,
        List<PuzzleImageAsset> images,
        List<DocumentImportRecord> completedRecords,
        HashSet<string> seenRecordIds,
        long alreadyProcessedBytes,
        List<byte> pendingLineBytes,
        Stopwatch stopwatch,
        IProgress<DocumentImportProgress>? progress,
        IProgress<DocumentImportRecord>? recordProgress,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(progressPath))
            return alreadyProcessedBytes;

        var completeLines = new List<string>();
        try
        {
            await using var stream = new FileStream(
                progressPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite,
                8192, FileOptions.Asynchronous);
            if (stream.Length < alreadyProcessedBytes)
            {
                alreadyProcessedBytes = 0;
                pendingLineBytes.Clear();
            }

            stream.Seek(alreadyProcessedBytes, SeekOrigin.Begin);
            var buffer = new byte[8192];
            while (true)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken);
                if (read == 0)
                    break;

                alreadyProcessedBytes += read;
                for (var index = 0; index < read; index++)
                {
                    var value = buffer[index];
                    if (value == (byte)'\n')
                    {
                        completeLines.Add(Encoding.UTF8.GetString(pendingLineBytes.ToArray()));
                        pendingLineBytes.Clear();
                    }
                    else
                    {
                        pendingLineBytes.Add(value);
                    }
                }
            }
        }
        catch (IOException)
        {
            return alreadyProcessedBytes;
        }

        foreach (var line in completeLines)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(line))
                continue;

            JsonDocument parsed;
            try { parsed = JsonDocument.Parse(line); }
            catch (JsonException exception)
            {
                progress?.Report(new DocumentImportProgress(
                    "diagnostic_jsonl_invalid", null, null,
                    $"Invalid Python progress JSONL: {exception.Message}", stopwatch.Elapsed)
                {
                    RawEventJson = JsonSerializer.Serialize(new
                    {
                        @event = "diagnostic_error",
                        stage = "diagnostic_jsonl_invalid",
                        error = exception.Message
                    })
                });
                continue;
            }

            using (parsed)
            {
                var item = parsed.RootElement;
                var eventName = item.TryGetProperty("event", out var eventValue)
                    ? eventValue.GetString()
                    : null;
                if (eventName == "progress")
                {
                    progress?.Report(CreateProgress(item, stopwatch.Elapsed));
                }
                else if (eventName is "visual_understanding_started"
                    or "visual_understanding_completed"
                    or "visual_understanding_skipped"
                    or "visual_understanding_failed")
                {
                    var recordId = item.TryGetProperty("record_id", out var visualRecordId)
                        ? visualRecordId.GetString()
                        : null;
                    var ordinal = item.TryGetProperty("ordinal", out var visualOrdinal)
                        && visualOrdinal.TryGetInt32(out var visualOrdinalValue)
                            ? visualOrdinalValue
                            : (int?)null;
                    var status = item.TryGetProperty("status", out var visualStatus)
                        ? visualStatus.GetString()
                        : null;
                    var reason = item.TryGetProperty("reason", out var reasonValue)
                        ? reasonValue.GetString()
                        : null;
                    var error = item.TryGetProperty("error", out var errorValue)
                        ? errorValue.GetString()
                        : null;
                    var assetCount = item.TryGetProperty("visual_asset_count", out var assetCountValue)
                        && assetCountValue.TryGetInt32(out var parsedAssetCount)
                            ? parsedAssetCount
                            : (int?)null;
                    var observations = item.TryGetProperty("observation_count", out var observationValue)
                        && observationValue.TryGetInt32(out var parsedObservationCount)
                            ? parsedObservationCount
                            : (int?)null;
                    var questionLabel = $"Question {ordinal?.ToString() ?? recordId}";
                    var detail = eventName switch
                    {
                        "visual_understanding_started" =>
                            $"{questionLabel}: analysing {assetCount ?? 0} source visual(s) with local Qwen2.5-VL.",
                        "visual_understanding_completed" =>
                            $"{questionLabel}: visual analysis {status ?? "finished"}; {observations ?? 0} observation(s).",
                        "visual_understanding_skipped" =>
                            $"{questionLabel}: local Qwen analysis skipped ({reason ?? "not configured"}). Check DOCINTEL_VISION_MODEL_PATH and DOCINTEL_VISION_MMPROJ_PATH.",
                        _ =>
                            $"{questionLabel}: local Qwen analysis failed: {error ?? "unknown runtime error"}"
                    };
                    progress?.Report(new DocumentImportProgress(
                        eventName, null, null, detail, stopwatch.Elapsed)
                    {
                        RawEventJson = item.GetRawText()
                    });
                }
                else if (eventName == "record_completed"
                    && item.TryGetProperty("record", out var record)
                    && record.ValueKind == JsonValueKind.Object)
                {
                    // Checkpoint replay and recovery may surface the same completed
                    // record more than once. Keep the Python identity in Creator and
                    // make event consumption idempotent as a second safety boundary.
                    var recordId = record.TryGetProperty("record_id", out var recordIdValue)
                        && recordIdValue.ValueKind == JsonValueKind.String
                        && !string.IsNullOrWhiteSpace(recordIdValue.GetString())
                            ? recordIdValue.GetString()!
                            : "content:" + Convert.ToHexString(SHA256.HashData(
                                Encoding.UTF8.GetBytes(record.GetRawText())));
                    if (item.TryGetProperty("restored", out var restoredValue)
                        && restoredValue.ValueKind == JsonValueKind.True)
                    {
                        progress?.Report(new DocumentImportProgress(
                            "checkpoint_restored", null, null,
                            $"Restored previously completed question record {recordId}.",
                            stopwatch.Elapsed)
                        {
                            RawEventJson = item.GetRawText()
                        });
                    }
                    if (!seenRecordIds.Add(recordId))
                        continue;

                    var sourceOrdinal = record.TryGetProperty("ordinal", out var ordinalValue)
                        && ordinalValue.TryGetInt32(out var parsedOrdinal) && parsedOrdinal > 0
                            ? parsedOrdinal
                            : reviewFlags.Count + 1;
                    var text = record.TryGetProperty("text", out var textValue)
                        ? textValue.GetString() ?? string.Empty
                        : string.Empty;
                    if (!string.IsNullOrWhiteSpace(text))
                        textParts.Add(text);
                    var recordImages = new List<ImportedQuestionImage>();
                    if (record.TryGetProperty("images", out var imageArray)
                        && imageArray.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var image in imageArray.EnumerateArray())
                        {
                            if (!image.TryGetProperty("data_base64", out var data)
                                || data.ValueKind != JsonValueKind.String
                                || string.IsNullOrWhiteSpace(data.GetString()))
                                continue;
                            var bytes = Convert.FromBase64String(data.GetString()!);
                            if (bytes.Length == 0) continue;
                            var assetId = image.TryGetProperty("id", out var idValue)
                                && idValue.ValueKind == JsonValueKind.String ? idValue.GetString() : null;
                            int? page = image.TryGetProperty("source_page", out var pageValue)
                                && pageValue.TryGetInt32(out var pageNumber) ? pageNumber : null;
                            var targetName = image.TryGetProperty("target", out var targetValue)
                                && targetValue.ValueKind == JsonValueKind.String ? targetValue.GetString() : null;
                            // Reconstructed composites are the review-facing visual.
                            // Their source fragments remain in the raw Python record for
                            // provenance and diagnostics, but must not appear as duplicate
                            // question images beside the composite.
                            if (string.Equals(targetName, "source_fragment", StringComparison.OrdinalIgnoreCase))
                                continue;
                            var target = string.Equals(targetName, "option", StringComparison.OrdinalIgnoreCase)
                                ? ImportImageTarget.Option : ImportImageTarget.Question;
                            var optionKey = image.TryGetProperty("option_key", out var optionValue)
                                && optionValue.ValueKind == JsonValueKind.String ? optionValue.GetString() : null;
                            var region = image.TryGetProperty("source_region", out var regionValue)
                                && regionValue.ValueKind == JsonValueKind.String ? regionValue.GetString() : assetId;
                            recordImages.Add(new ImportedQuestionImage(bytes, target, optionKey, page, region));
                            // Keep aggregate diagnostics only; recordImages owns association.
                            images.Add(new PuzzleImageAsset(
                                Path.GetFileName(sourcePath), images.Count + 1, bytes,
                                SourcePage: page, SourceRegion: region));
                        }
                    }

                    var requiresReview = record.TryGetProperty("requires_human_review", out var reviewValue)
                        && reviewValue.ValueKind == JsonValueKind.True;
                    var representation = record.TryGetProperty("representation", out var representationValue)
                        ? representationValue.GetString() ?? "unclassified"
                        : "unclassified";
                    var reviewReasons = ReadStringArray(record, "review_reasons");
                    var boundaryConfidence = record.TryGetProperty("boundary_confidence", out var confidenceValue)
                        ? confidenceValue.GetString() ?? string.Empty
                        : string.Empty;
                    var options = ReadStringArray(record, "options");
                    var answers = ReadStringArray(record, "answers");
                    var explanations = ReadStringArray(record, "explanations");
                    var sourceLocation = ReadRecordSourceLocation(record);
                    reviewFlags.Add(requiresReview);
                    var ordinal = sourceOrdinal;
                    var completedRecord = new DocumentImportRecord(
                        ordinal, text, requiresReview, options, answers, explanations, sourceLocation)
                    {
                        RecordId = recordId,
                        Representation = representation,
                        ReviewReasons = reviewReasons,
                        BoundaryConfidence = boundaryConfidence,
                        Images = recordImages,
                        RawJson = record.GetRawText()
                    };
                    completedRecords.Add(completedRecord);
                    recordProgress?.Report(completedRecord);
                    progress?.Report(new DocumentImportProgress(
                        "record_completed", reviewFlags.Count, null,
                        $"Question {ordinal}: {representation} representation; " +
                        (reviewReasons.Count == 0 ? "no explicit review flags." : string.Join(" ", reviewReasons)),
                        stopwatch.Elapsed)
                    {
                        RawEventJson = item.GetRawText()
                    });
                }
            }
        }

        return alreadyProcessedBytes;
    }

    private static IReadOnlyList<string> ReadStringArray(JsonElement record, string propertyName)
    {
        if (!record.TryGetProperty(propertyName, out var value)
            || value.ValueKind != JsonValueKind.Array)
            return [];
        return value.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString())
            .OfType<string>()
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .ToList();
    }

    private static string ReadRecordSourceLocation(JsonElement record)
    {
        if (!record.TryGetProperty("source_units", out var units)
            || units.ValueKind != JsonValueKind.Array)
            return string.Empty;
        var locations = new List<string>();
        foreach (var unit in units.EnumerateArray())
        {
            if (!unit.TryGetProperty("location", out var location)
                || location.ValueKind != JsonValueKind.Object)
                continue;
            foreach (var key in new[] { "page_number", "sheet_name", "slide_number", "row_number" })
            {
                if (location.TryGetProperty(key, out var value)
                    && value.ValueKind is JsonValueKind.String or JsonValueKind.Number)
                {
                    var label = key switch
                    {
                        "page_number" => "Page",
                        "sheet_name" => "Sheet",
                        "slide_number" => "Slide",
                        "row_number" => "Row",
                        _ => key
                    };
                    var item = value.ToString();
                    if (!string.IsNullOrWhiteSpace(item))
                        locations.Add($"{label} {item}");
                }
            }
        }
        return string.Join(", ", locations.Distinct(StringComparer.Ordinal));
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
    TimeSpan Elapsed)
{
    /// <summary>Exact JSONL event emitted by Python, before Creator formats it for display.</summary>
    public string? RawEventJson { get; init; }
}

public sealed record DocumentImportRecord(
    int Ordinal,
    string Text,
    bool RequiresHumanReview,
    IReadOnlyList<string> Options,
    IReadOnlyList<string> Answers,
    IReadOnlyList<string> Explanations,
    string SourceLocation)
{
    /// <summary>Stable Python checkpoint identity used to prevent duplicate review entries.</summary>
    public string RecordId { get; init; } = string.Empty;
    public string Representation { get; init; } = "unclassified";
    public IReadOnlyList<string> ReviewReasons { get; init; } = [];
    public string BoundaryConfidence { get; init; } = string.Empty;
    public IReadOnlyList<ImportedQuestionImage> Images { get; init; } = [];
    /// <summary>Exact JSON emitted by Python, retained for diagnostic export.</summary>
    public string RawJson { get; init; } = string.Empty;

    public string OptionsSummary => Options.Count == 0
        ? "Options: not confidently identified"
        : "Options: " + string.Join(" · ", Options);
    public string AnswersSummary => Answers.Count == 0
        ? "Answer: not explicitly identified"
        : "Answer: " + string.Join(" · ", Answers);
}
