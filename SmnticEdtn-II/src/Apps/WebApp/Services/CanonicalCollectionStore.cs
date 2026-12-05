using System.Globalization;
using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>
/// Metadata envelope compatible with the browser's existing canonical collection
/// reader. The feature record remains the payload, so legacy collection APIs and
/// canonical paging can read the same per-record files.
/// </summary>
public sealed class CanonicalCollectionMetadata
{
    public string ModuleName { get; set; } = "";
    public string EntityFolder { get; set; } = "";
    public string EntityId { get; set; } = "";
    public string LastModifiedUtc { get; set; } = "";
}

public sealed class CanonicalCollectionDocument<T>
{
    public CanonicalCollectionMetadata Canonical { get; set; } = new();
    public T Record { get; set; } = default!;
}

/// <summary>
/// Per-record bridge for feature collections. It additively imports existing YAML
/// records, then uses stable canonical paths and optimistic storage versions. The
/// browser's canonical collection APIs use the same envelope and paths.
/// </summary>
public sealed record CanonicalCollectionPage<T>(IReadOnlyList<T> Items,int Total,bool HasMore,IReadOnlyDictionary<string,string?> Versions);

public sealed class CanonicalCollectionStore(
    SessionYamlStore legacyStore,
    ICanonicalStorageProvider storage,
    ICanonicalYamlSerializer serializer)
{
    public sealed record Snapshot<T>(IReadOnlyList<T> Items, IReadOnlyDictionary<string, string?> Versions);

    public async Task<Snapshot<T>> LoadAsync<T>(
        string legacyFile,
        string module,
        string entityFolder,
        Func<T, string> idSelector,
        CancellationToken cancellationToken = default)
    {
        await EnsureMigratedAsync(legacyFile,module,entityFolder,idSelector,cancellationToken);

        var paths = await storage.ListAsync($"{module}/{entityFolder}/", cancellationToken);
        var entries = new List<(T Item, DateTimeOffset ModifiedUtc)>();
        var versions = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var read = await storage.ReadAsync(path, cancellationToken);
            if (string.IsNullOrWhiteSpace(read.Yaml)) continue;
            var document = serializer.Deserialize<CanonicalCollectionDocument<T>>(read.Yaml);
            if (document is null || document.Canonical is null || document.Record is null) continue;
            if (!string.Equals(document.Canonical.ModuleName,module,StringComparison.Ordinal)
                || !string.Equals(document.Canonical.EntityFolder,entityFolder,StringComparison.Ordinal))
                throw new InvalidDataException($"Canonical collection record '{path}' has mismatched collection metadata.");
            var id = document.Canonical.EntityId;
            if (string.IsNullOrWhiteSpace(id) || !string.Equals(idSelector(document.Record), id, StringComparison.Ordinal))
                throw new InvalidDataException($"Canonical collection record '{path}' has inconsistent identity metadata.");
            if (!string.Equals(path, BuildPath(module, entityFolder, id), StringComparison.Ordinal))
                throw new InvalidDataException($"Canonical collection record '{path}' does not match its deterministic key.");
            var modified = DateTimeOffset.TryParse(document.Canonical.LastModifiedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var timestamp)
                ? timestamp : DateTimeOffset.MinValue;
            entries.Add((document.Record, modified));
            versions[id] = read.VersionToken;
        }

        return new Snapshot<T>(
            entries.OrderByDescending(entry => entry.ModifiedUtc).Select(entry => entry.Item).ToArray(),
            versions);
    }

    public async Task<CanonicalCollectionPage<T>> LoadPageAsync<T>(
        string legacyFile,
        string module,
        string entityFolder,
        Func<T, string> idSelector,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        await EnsureMigratedAsync(legacyFile,module,entityFolder,idSelector,cancellationToken);
        var page=await legacyStore.ReadCanonicalPageAsync<T>(legacyFile,Math.Max(0,offset),Math.Clamp(limit,1,100));
        var versions=new Dictionary<string,string?>(StringComparer.Ordinal);
        foreach(var item in page.Items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id=idSelector(item);
            if(string.IsNullOrWhiteSpace(id))continue;
            var read=await storage.ReadAsync(BuildPath(module,entityFolder,id),cancellationToken);
            if(string.IsNullOrWhiteSpace(read.Yaml))throw new CanonicalConflictException(id);
            versions[id]=read.VersionToken;
        }
        return new CanonicalCollectionPage<T>(page.Items,page.Total,page.HasMore,versions);
    }

    private async Task EnsureMigratedAsync<T>(
        string legacyFile,
        string module,
        string entityFolder,
        Func<T, string> idSelector,
        CancellationToken cancellationToken)
    {
            if (!await legacyStore.IsFeatureEnabledAsync(legacyFile))
                throw new InvalidOperationException("This feature is turned off in Data Source Settings.");
            if (!await storage.IsReadyAsync(cancellationToken))
                throw new InvalidOperationException("The selected canonical data source is not ready.");
    
            var markerPath = CanonicalRecordPath.Build("ProfessionalHubMigration", "Markers", $"{module}-{entityFolder}");
            var marker = await storage.ReadAsync(markerPath, cancellationToken);
            if (marker.Yaml is null)
            {
                // readYaml routes registered collections through the existing canonical
                // collection reader. Each source item is copied only when its stable path
                // is absent; the source collection is never rewritten or deleted.
                var legacy = await legacyStore.ReadAsync<List<T>>(legacyFile) ?? [];
                foreach (var item in legacy)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var id = idSelector(item);
                    if (string.IsNullOrWhiteSpace(id)) continue;
                    var path = BuildPath(module, entityFolder, id);
                    var existing = await storage.ReadAsync(path, cancellationToken);
                    if (existing.Yaml is not null) continue;
    
                    var created = await storage.WriteAsync(path, serializer.Serialize(CreateDocument(module, entityFolder, id, item)), null, cancellationToken);
                    if (!created.Success && !created.ConflictDetected)
                        throw new IOException($"Could not import canonical record '{id}'.");
                }
                var marked = await storage.WriteAsync(markerPath, serializer.Serialize("completed"), null, cancellationToken);
                if (!marked.Success && !marked.ConflictDetected)
                    throw new IOException($"Could not finalize the legacy import marker for '{legacyFile}'.");
            }
    }

    public async Task<string?> SaveAsync<T>(
        string module,
        string entityFolder,
        T item,
        string id,
        string? expectedVersionToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A stable record ID is required.", nameof(id));
        await EnsureFeatureEnabledAsync(module, entityFolder);
        var result = await storage.WriteAsync(BuildPath(module, entityFolder, id), serializer.Serialize(CreateDocument(module, entityFolder, id, item)), expectedVersionToken, cancellationToken);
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
        await EnsureFeatureEnabledAsync(module, entityFolder);
        await storage.DeleteAsync(BuildPath(module, entityFolder, id), expectedVersionToken, cancellationToken);
    }

    private async Task EnsureFeatureEnabledAsync(string module, string entityFolder)
    {
        var fileName=(module,entityFolder) switch
        {
            ("Notes","Captures")=>"quick-capture.yaml",
            ("Reminders","Sticky")=>"sticky-reminders.yaml",
            ("Directory","People")=>"people-directory.yaml",
            ("Stock","Items")=>"household-stock.yaml",
            ("Vault","Entries")=>"personal-vault.yaml",
            ("Vault","ReminderState")=>"vault-reminder-state.yaml",
            ("Health","Prescriptions")=>"prescriptions.yaml",
            _=>throw new ArgumentException($"Unknown canonical collection '{module}/{entityFolder}'.")
        };
        if(!await legacyStore.IsFeatureEnabledAsync(fileName))
            throw new InvalidOperationException("This feature is turned off in Data Source Settings.");
    }

    private static CanonicalCollectionDocument<T> CreateDocument<T>(string module, string entityFolder, string id, T item) => new()
    {
        Canonical = new CanonicalCollectionMetadata
        {
            ModuleName = module,
            EntityFolder = entityFolder,
            EntityId = id,
            LastModifiedUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)
        },
        Record = item
    };

    private static string BuildPath(string module, string entityFolder, string id)
    {
        _ = CanonicalRecordPath.Build(module, entityFolder, "validation");
        var segment = Uri.EscapeDataString(id)
            .Replace("!", "%21", StringComparison.Ordinal)
            .Replace("'", "%27", StringComparison.Ordinal)
            .Replace("(", "%28", StringComparison.Ordinal)
            .Replace(")", "%29", StringComparison.Ordinal)
            .Replace("*", "%2A", StringComparison.Ordinal);
        return $"{module}/{entityFolder}/{segment}.yaml";
    }
}
