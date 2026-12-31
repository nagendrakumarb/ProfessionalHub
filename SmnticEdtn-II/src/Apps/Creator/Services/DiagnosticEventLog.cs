using System.Text.Json;

namespace OpenExamSuite.Creator.Services;

/// <summary>Ordered diagnostic persistence shared by the importer and Task Center.</summary>
internal sealed class DiagnosticEventLog
{
    private readonly object _gate = new();
    private readonly List<string> _errors = [];
    private Task _tail = Task.CompletedTask;

    public string LogPath { get; }

    public DiagnosticEventLog(string? path = null)
    {
        LogPath = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OpenExamSuite", "Creator", "Diagnostics", $"raw-extraction-{Guid.NewGuid():N}.jsonl");
    }

    public Task ClearAsync()
    {
        lock (_gate)
        {
            // Place the clear operation in the same ordered chain as appends and
            // snapshots. Later events cannot be deleted by an earlier reset.
            var clear = ClearAfterAsync(_tail);
            _tail = clear;
            return clear;
        }
    }

    private async Task ClearAfterAsync(Task previous)
    {
        // Ensure the caller releases _gate before this continuation can reacquire it.
        await Task.Yield();
        await previous.ConfigureAwait(false);
        try
        {
            if (File.Exists(LogPath))
                File.Delete(LogPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            lock (_gate)
                _errors.Add($"Diagnostic reset failed: {ex.GetType().Name}: {ex.Message}");
            return;
        }

        lock (_gate)
            _errors.Clear();
    }

    public void Append(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return;
        lock (_gate) _tail = AppendAfterAsync(_tail, json);
    }

    private async Task AppendAfterAsync(Task previous, string json)
    {
        await previous.ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            await File.AppendAllTextAsync(LogPath, json + Environment.NewLine).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _errors.Add($"Diagnostic write failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    public Task<DiagnosticSnapshot> SnapshotAsync()
    {
        lock (_gate)
        {
            var previous = _tail;
            // The file read is asynchronous I/O; wrapping it in Task.Run only
            // consumes a thread-pool thread and adds scheduling overhead.
            // Keep it in the ordered tail so the snapshot includes all prior appends.
            var snapshot = ReadAfterAsync(previous);
            _tail = snapshot;
            return snapshot;
        }
    }

    /// <summary>
    /// Streams the raw event array directly into an export writer. The operation is
    /// ordered with appends, but does not retain the complete JSONL file in memory.
    /// </summary>
    public Task<DiagnosticSnapshotSummary> WriteEventsAsync(Utf8JsonWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        lock (_gate)
        {
            var export = WriteEventsAfterAsync(_tail, writer);
            _tail = export;
            return export;
        }
    }

    private async Task<DiagnosticSnapshotSummary> WriteEventsAfterAsync(Task previous, Utf8JsonWriter writer)
    {
        await Task.Yield();
        await previous.ConfigureAwait(false);
        var errors = new List<string>(_errors);
        int eventCount = 0, captured = 0, missing = 0, serializationFailed = 0;

        try
        {
            if (File.Exists(LogPath))
            {
                await foreach (var line in File.ReadLinesAsync(LogPath).ConfigureAwait(false))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    try
                    {
                        using var document = JsonDocument.Parse(line);
                        eventCount++;
                        AccumulatePageCounts(document.RootElement, ref captured, ref missing, ref serializationFailed);
                    }
                    catch (JsonException ex)
                    {
                        errors.Add($"Invalid diagnostic JSONL: {ex.Message}");
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add($"Diagnostic read failed: {ex.GetType().Name}: {ex.Message}");
        }

        writer.WriteStartArray();
        try
        {
            if (File.Exists(LogPath))
            {
                await foreach (var line in File.ReadLinesAsync(LogPath).ConfigureAwait(false))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    try
                    {
                        using var document = JsonDocument.Parse(line);
                        document.RootElement.WriteTo(writer);
                    }
                    catch (JsonException) { /* Counted and reported in the first pass. */ }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add($"Diagnostic export read failed: {ex.GetType().Name}: {ex.Message}");
        }
        writer.WriteEndArray();

        return new DiagnosticSnapshotSummary(eventCount, captured, missing, serializationFailed, errors.ToArray());
    }

    private static void AccumulatePageCounts(JsonElement item, ref int captured, ref int missing, ref int serializationFailed)
    {
        if (item.ValueKind != JsonValueKind.Object ||
            !item.TryGetProperty("stage", out var stage) ||
            stage.ValueKind != JsonValueKind.String ||
            stage.GetString() != "source_unit_completed") return;

        // Older Python runtimes reported PDF completion without page_number.
        var hasPageNumber = item.TryGetProperty("page_number", out _);
        var legacyPdf = item.TryGetProperty("detail", out var detail) &&
            detail.ValueKind == JsonValueKind.String &&
            detail.GetString()!.StartsWith("PDF page ", StringComparison.OrdinalIgnoreCase);
        if (!hasPageNumber && !legacyPdf) return;

        if (item.TryGetProperty("_diagnostic", out var diagnostic) &&
            diagnostic.ValueKind == JsonValueKind.Object &&
            diagnostic.TryGetProperty("raw_extraction_status", out var status) &&
            status.ValueKind == JsonValueKind.String &&
            status.GetString() == "serialization_failed")
            serializationFailed++;
        else if (item.TryGetProperty("raw_extraction", out var raw) && raw.ValueKind == JsonValueKind.Object)
            captured++;
        else
            missing++;
    }

    private async Task<DiagnosticSnapshot> ReadAfterAsync(Task previous)
    {
        await Task.Yield();
        await previous.ConfigureAwait(false);
        var events = new List<JsonElement>();
        var errors = new List<string>(_errors);
        int captured = 0, missing = 0, serializationFailed = 0;
        try
        {
            if (File.Exists(LogPath))
            {
                await foreach (var line in File.ReadLinesAsync(LogPath).ConfigureAwait(false))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    try
                    {
                        using var document = JsonDocument.Parse(line);
                        var item = document.RootElement;
                        events.Add(item.Clone());
                        if (item.ValueKind != JsonValueKind.Object ||
                            !item.TryGetProperty("stage", out var stage) ||
                            stage.ValueKind != JsonValueKind.String ||
                            stage.GetString() != "source_unit_completed") continue;
                        // Older Python runtimes reported PDF completion without page_number.
                        // Count those events as missing instead of silently ignoring them.
                        var hasPageNumber = item.TryGetProperty("page_number", out _);
                        var legacyPdf = item.TryGetProperty("detail", out var detail) &&
                            detail.ValueKind == JsonValueKind.String &&
                            detail.GetString()!.StartsWith("PDF page ", StringComparison.OrdinalIgnoreCase);
                        if (!hasPageNumber && !legacyPdf) continue;
                        if (item.TryGetProperty("_diagnostic", out var diagnostic) &&
                            diagnostic.ValueKind == JsonValueKind.Object &&
                            diagnostic.TryGetProperty("raw_extraction_status", out var status) &&
                            status.ValueKind == JsonValueKind.String &&
                            status.GetString() == "serialization_failed")
                            serializationFailed++;
                        else if (item.TryGetProperty("raw_extraction", out var raw) &&
                                 raw.ValueKind == JsonValueKind.Object)
                            captured++;
                        else
                            missing++;
                    }
                    catch (JsonException ex)
                    {
                        errors.Add($"Invalid diagnostic JSONL: {ex.Message}");
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add($"Diagnostic read failed: {ex.GetType().Name}: {ex.Message}");
        }
        return new DiagnosticSnapshot(events.ToArray(), captured, missing, serializationFailed, errors.ToArray());
    }
}

internal sealed record DiagnosticSnapshot(
    JsonElement[] Events, int CapturedPages, int MissingPages,
    int SerializationFailedPages, string[] Errors);

internal sealed record DiagnosticSnapshotSummary(
    int EventCount, int CapturedPages, int MissingPages,
    int SerializationFailedPages, string[] Errors);
