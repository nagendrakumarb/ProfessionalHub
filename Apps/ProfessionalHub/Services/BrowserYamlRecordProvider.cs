using Microsoft.JSInterop;
using System.Globalization;
using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>Browser-only canonical storage bridge. The session-folder adapter selects mapped YAML storage or isolated IndexedDB/localStorage.</summary>
public sealed class BrowserYamlRecordProvider(IJSRuntime js) : IPagedYamlRecordProvider
{
    public string ProviderName => "Browser canonical vault";
    public async ValueTask<bool> IsReadyAsync(CancellationToken ct=default) =>
        await js.InvokeAsync<bool>("professionalHub.sessionFolder.canonicalStorageReady",ct);
    public async ValueTask<YamlRecordRead> ReadAsync(string relativePath,CancellationToken ct=default) =>
        await js.InvokeAsync<YamlRecordRead>("professionalHub.sessionFolder.readCanonicalYaml",ct,relativePath) ?? new(null,null);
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
            "professionalHub.sessionFolder.writeCanonicalYaml",
            ct, relativePath, yaml, expectedVersionToken, attemptIndexRecord);
    }
    public ValueTask DeleteAsync(string relativePath,string? expectedVersionToken=null,CancellationToken ct=default) =>
        js.InvokeVoidAsync("professionalHub.sessionFolder.deleteCanonicalYaml",ct,relativePath,expectedVersionToken);

    public async ValueTask<YamlRecordPage<T>> ReadCollectionPageAsync<T>(
        string fileName, int offset, int limit, string? minimumModifiedUtc = null, CancellationToken ct = default)
    {
        var page = await js.InvokeAsync<YamlRecordPage<T>>(
            "professionalHub.sessionFolder.readCanonicalCollectionPage",
            ct, fileName, offset, limit, minimumModifiedUtc ?? string.Empty);
        return page ?? new YamlRecordPage<T>([], 0, false, new Dictionary<string, string?>());
    }

    public async ValueTask<IReadOnlyList<string>> ListAsync(string folderPrefix,CancellationToken ct=default) =>
        await js.InvokeAsync<string[]>("professionalHub.sessionFolder.listCanonicalYaml",ct,folderPrefix) ?? [];
}
