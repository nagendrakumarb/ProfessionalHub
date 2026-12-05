using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>
/// Per-record bridge for feature collections. It copies legacy YAML rows to stable
/// canonical record paths without modifying or deleting the source collection.
/// Subsequent writes use provider version tokens so concurrent editors cannot
/// silently overwrite one another.
/// </summary>
public sealed class CanonicalCollectionStore(
    SessionYamlStore legacyStore,
    ICanonicalStorageProvider storage,
    ICanonicalYamlSerializer serializer)
{
    public sealed record Snapshot<T>(IReadOnlyList<T> Items, IReadOnlyDictionary<string, string?> Versions);
    private sealed record Document<T>(string Id, T Item, DateTimeOffset LastModifiedUtc);

    public async Task<Snapshot<T>> LoadAsync<T>(
        string legacyFile,
        string module,
        string entityFolder,
        Func<T, string> idSelector,
        CancellationToken cancellationToken = default)
    {
        if (!await storage.IsReadyAsync(cancellationToken))
            throw new InvalidOperationException("The selected canonical data source is not ready.");

        // Import is additive and idempotent: an existing canonical record is never
        // replaced by an older collection snapshot.
        var legacy = await legacyStore.ReadAsync<List<T>>(legacyFile) ?? [];
        foreach (var item in legacy)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id = idSelector(item);
            if (string.IsNullOrWhiteSpace(id)) continue;
            var path = CanonicalRecordPath.Build(module, entityFolder, id);
            var existing = await storage.ReadAsync(path, cancellationToken);
            if (existing.Yaml is not null) continue;

            var document = new Document<T>(id, item, DateTimeOffset.UtcNow);
            var created = await storage.WriteAsync(path, serializer.Serialize(document), null, cancellationToken);
            if (!created.Success && !created.ConflictDetected)
                throw new IOException($"Could not import canonical record '{id}'.");
        }

        var paths = await storage.ListAsync($"{module}/{entityFolder}/", cancellationToken);
        var items = new List<T>();
        var versions = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var read = await storage.ReadAsync(path, cancellationToken);
            if (string.IsNullOrWhiteSpace(read.Yaml)) continue;
            var document = serializer.Deserialize<Document<T>>(read.Yaml);
            if (document is null || string.IsNullOrWhiteSpace(document.Id)) continue;
            items.Add(document.Item);
            versions[document.Id] = read.VersionToken;
        }

        return new Snapshot<T>(
            items.OrderByDescending(item => GetModifiedUtc(item)).ToArray(),
            versions);
    }

    public async Task<string?> SaveAsync<T>(
        string module,
        string entityFolder,
        T item,
        string id,
        string? expectedVersionToken,
        CancellationToken cancellationToken = default)
    {
        var path = CanonicalRecordPath.Build(module, entityFolder, id);
        var document = new Document<T>(id, item, DateTimeOffset.UtcNow);
        var result = await storage.WriteAsync(path, serializer.Serialize(document), expectedVersionToken, cancellationToken);
        if (result.ConflictDetected) throw new CanonicalConflictException(id);
        if (!result.Success) throw new IOException($"Could not save canonical record '{id}'.");
        return result.NewVersionToken;
    }

    public async Task DeleteAsync(
        string module,
        string entityFolder,
        string id,
        string? expectedVersionToken,
        CancellationToken cancellationToken = default)
    {
        var path = CanonicalRecordPath.Build(module, entityFolder, id);
        await storage.DeleteAsync(path, expectedVersionToken, cancellationToken);
    }

    private static DateTimeOffset GetModifiedUtc<T>(T item)
    {
        var property = typeof(T).GetProperty("UpdatedUtc")
            ?? typeof(T).GetProperty("CapturedUtc")
            ?? typeof(T).GetProperty("CreatedUtc");
        return property?.GetValue(item) switch
        {
            DateTimeOffset value => value,
            DateTime value => new DateTimeOffset(value),
            _ => DateTimeOffset.MinValue
        };
    }
}
