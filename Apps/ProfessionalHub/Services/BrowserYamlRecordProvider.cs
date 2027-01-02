using Microsoft.JSInterop;
using System.Globalization;
using ProfessionalHub.Storage;

namespace ProfessionalHub.Services;

/// <summary>Browser-only YAML record storage bridge. The session-folder adapter selects mapped YAML storage or isolated IndexedDB/localStorage.</summary>
public sealed class BrowserYamlRecordProvider(IJSRuntime js) : IPagedYamlRecordProvider, IYamlRecordBatchProvider
{
    public string ProviderName => "Browser YAML record provider";
    public async ValueTask<bool> IsReadyAsync(CancellationToken ct=default) =>
        await js.InvokeAsync<bool>("professionalHub.sessionFolder.yamlRecordStorageReady",ct);
    public async ValueTask<YamlRecordRead> ReadAsync(string relativePath,CancellationToken ct=default) =>
        await js.InvokeAsync<YamlRecordRead>("professionalHub.sessionFolder.readYamlRecord",ct,relativePath) ?? new(null,null);
    public ValueTask<YamlRecordWrite> WriteAsync(string relativePath,string yaml,string? expectedVersionToken,CancellationToken ct=default)
    {
        object? attemptIndexRecord = null;
        if (relativePath.StartsWith("Exams/Attempts/", StringComparison.Ordinal)
            && relativePath.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase))
        {
            var fileName = relativePath[(relativePath.LastIndexOf('/') + 1)..];
            var id = Uri.UnescapeDataString(fileName[..^5]);
            attemptIndexRecord = new
            {
                id,
                completedUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)
            };
        }

        return js.InvokeAsync<YamlRecordWrite>(
            "professionalHub.sessionFolder.writeYamlRecord",
            ct, relativePath, yaml, expectedVersionToken, attemptIndexRecord);
    }
    public async ValueTask DeleteAsync(string relativePath, string? expectedVersionToken = null, CancellationToken ct = default)
    {
        try { await js.InvokeVoidAsync("professionalHub.sessionFolder.deleteYamlRecord", ct, relativePath, expectedVersionToken); }
        catch (JSException ex) when (ex.Message.Contains("changed", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("conflict", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("version", StringComparison.OrdinalIgnoreCase))
        { throw new RecordConcurrencyConflictException(relativePath); }
    }

    public async ValueTask<YamlRecordPage<T>> ReadCollectionPageAsync<T>(
        string module, string entity, string fileName, int offset, int limit, string? minimumModifiedUtc = null, CancellationToken ct = default)
    {
        var page = await js.InvokeAsync<YamlRecordPage<T>>(
            "professionalHub.sessionFolder.readYamlRecordPage",
            ct, module, entity, fileName, offset, limit, minimumModifiedUtc ?? string.Empty);
        return page ?? new YamlRecordPage<T>([], 0, false, new Dictionary<string, string?>());
    }

    public async ValueTask<IReadOnlyList<YamlRecordBatchResult>> WriteBatchAsync(IReadOnlyList<YamlRecordBatchWrite> requests, CancellationToken ct = default)
        => await js.InvokeAsync<YamlRecordBatchResult[]>("professionalHub.sessionFolder.writeYamlRecordBatch", ct, requests) ?? [];

    public async ValueTask<IReadOnlyList<YamlRecordBatchResult>> DeleteBatchAsync(IReadOnlyList<YamlRecordBatchDelete> requests, CancellationToken ct = default)
        => await js.InvokeAsync<YamlRecordBatchResult[]>("professionalHub.sessionFolder.deleteYamlRecordBatch", ct, requests) ?? [];

    public async ValueTask<IReadOnlyList<string>> ListAsync(string folderPrefix,CancellationToken ct=default) =>
        await js.InvokeAsync<string[]>("professionalHub.sessionFolder.listYamlRecords",ct,folderPrefix) ?? [];
}
