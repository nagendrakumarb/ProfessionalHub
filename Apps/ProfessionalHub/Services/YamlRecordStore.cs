using System.Collections.Concurrent;
using System.Globalization;
using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>
/// Metadata envelope shared by the canonical browser storage reader and the
/// feature shelf service. The feature record remains the payload.
/// </summary>
public sealed class YamlRecordMetadata
{
    public string ModuleName { get; set; } = "";
    public string EntityFolder { get; set; } = "";
    public string EntityId { get; set; } = "";
    public string LastModifiedUtc { get; set; } = "";
}

public sealed class YamlRecordDocument<T>
{
    public YamlRecordMetadata Canonical { get; set; } = new();
    public T Record { get; set; } = default!;
}

/// <summary>
/// Per-record module record store. It uses deterministic entity paths and
/// optimistic storage versions; it never copies data between storage formats.
/// </summary>
public sealed record YamlCollectionPage<T>(IReadOnlyList<T> Items,int? Total,bool HasMore,IReadOnlyDictionary<string,string?> Versions);
public sealed record YamlRecordWriteRequest<T>(T Record, string RecordId, string? ExpectedVersionToken) where T : class;

public sealed class YamlRecordStore(
    SessionYamlStore sessionStore,
    IYamlRecordProvider storage,
    IYamlRecordSerializer serializer)
{
    private sealed record ActiveLease(IDisposable Lease, string Module, string EntityFolder);
    private readonly ConcurrentDictionary<Guid, ActiveLease> activeLeases = new();

    /// <summary>Resolves one entity by its deterministic canonical path; unrelated records are never enumerated.</summary>
    public async Task<T?> LocateAsync<T>(string module, string entityFolder, string id, CancellationToken cancellationToken = default)
        where T : class
    {
        var entry = await ReadOneAsync<T>(module, entityFolder, id, cancellationToken);
        return entry?.Item;
    }

    /// <summary>Creates an isolated working copy and tracks its lease until returned or released.</summary>
    public async Task<CheckoutLease<string, T>> CheckoutAsync<T>(
        string module, string entityFolder, string id, string borrowerComponent, CancellationToken cancellationToken = default)
        where T : class
    {
        var entry = await ReadOneAsync<T>(module, entityFolder, id, cancellationToken)
            ?? throw new KeyNotFoundException($"Canonical record '{id}' was not found.");
        var lease = new CheckoutLease<string, T>(
            Guid.NewGuid(), id, entry.Item, entry.VersionToken ?? string.Empty,
            leaseId => activeLeases.TryRemove(leaseId, out _), borrowerComponent);
        activeLeases[lease.LeaseId] = new ActiveLease(lease, module, entityFolder);
        return lease;
    }

    /// <summary>Returns a checked-out working copy using its checkout version for conflict detection.</summary>
    public async Task<ReturnResult> ReturnAsync<T>(
        string module, string entityFolder, CheckoutLease<string, T> lease, T updated,
        Func<T, string> idSelector, CancellationToken cancellationToken = default)
        where T : class
    {
        if (lease.IsReleased
            || !activeLeases.TryGetValue(lease.LeaseId, out var registration)
            || !ReferenceEquals(registration.Lease, lease))
            throw new InvalidOperationException("The canonical checkout lease is no longer active.");

        // A checkout is bound to the collection from which it was opened.
        // Reject a cross-collection return without consuming the lease, so the
        // caller can still return it to the correct collection.
        if (!string.Equals(registration.Module, module, StringComparison.Ordinal)
            || !string.Equals(registration.EntityFolder, entityFolder, StringComparison.Ordinal))
            throw new InvalidOperationException("A canonical checkout must be returned to the collection from which it was opened.");

        if (!activeLeases.TryRemove(lease.LeaseId, out _))
            throw new InvalidOperationException("The canonical checkout lease is no longer active.");

        try
        {
            if (!string.Equals(idSelector(updated), lease.EntityId, StringComparison.Ordinal))
                throw new InvalidOperationException("A canonical entity cannot change its identity while checked out.");
            ValidateOwnership(updated, module, entityFolder, lease.EntityId);
            await EnsureReadyAsyncForCollection(module, entityFolder, cancellationToken);
            var result = await storage.WriteAsync(
                BuildPath(module, entityFolder, lease.EntityId),
                serializer.Serialize(CreateDocument(module, entityFolder, lease.EntityId, updated)),
                lease.CheckoutVersionToken,
                cancellationToken);
            return new ReturnResult(result.Success, result.ConflictDetected, result.NewVersionToken);
        }
        finally
        {
            lease.Dispose();
        }
    }

    public ValueTask ReleaseWithoutChangesAsync<T>(CheckoutLease<string, T> lease)
    {
        ArgumentNullException.ThrowIfNull(lease);
        if (lease.IsReleased)
            return ValueTask.CompletedTask;

        if (!activeLeases.TryGetValue(lease.LeaseId, out var registration)
            || !ReferenceEquals(registration.Lease, lease))
            throw new InvalidOperationException("The canonical checkout lease does not belong to this store or is no longer active.");

        // Remove only this exact registration. A foreign lease must never be
        // disposed here because its callback owns another store's state.
        var key = new KeyValuePair<Guid, ActiveLease>(lease.LeaseId, registration);
        if (!((ICollection<KeyValuePair<Guid, ActiveLease>>)activeLeases).Remove(key))
            throw new InvalidOperationException("The canonical checkout lease is no longer active.");

        lease.Dispose();
        return ValueTask.CompletedTask;
    }

    public int ActiveLeaseCount => activeLeases.Count;

    // The browser provider completes a write only after it has read the exact
    // YAML payload back from the canonical path and returns its version token.
    // Do not repeat that verification here: a second read/retry loop adds latency
    // to every CRUD operation without increasing the provider's durability guarantee.

    private async Task<(T Item, string? VersionToken)?> ReadOneAsync<T>(
        string module, string entityFolder, string id, CancellationToken cancellationToken)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A stable record ID is required.", nameof(id));
        await EnsureReadyAsyncForCollection(module, entityFolder, cancellationToken);
        var path = BuildPath(module, entityFolder, id);
        var read = await storage.ReadAsync(path, cancellationToken);
        if (string.IsNullOrWhiteSpace(read.Yaml)) return null;
        var document = serializer.Deserialize<YamlRecordDocument<T>>(read.Yaml);
        if (document?.Record is null || document.Canonical is null)
            throw new InvalidDataException($"Canonical record '{path}' contains an invalid document.");
        if (!string.Equals(document.Canonical.ModuleName, module, StringComparison.Ordinal)
            || !string.Equals(document.Canonical.EntityFolder, entityFolder, StringComparison.Ordinal)
            || !string.Equals(document.Canonical.EntityId, id, StringComparison.Ordinal))
            throw new InvalidDataException($"Canonical record '{path}' has inconsistent canonical identity.");
        ValidateOwnership(document.Record, module, entityFolder, id);
        return (document.Record, read.VersionToken);
    }

    private async Task EnsureReadyAsyncForCollection(string module, string entityFolder, CancellationToken cancellationToken)
    {
        var featureFile = ModuleCollectionRegistry.GetRequiredFeatureFile(module, entityFolder);
        if (!await sessionStore.IsFeatureEnabledAsync(featureFile))
            throw new StorageFeatureDisabledException(featureFile);
        if (!await storage.IsReadyAsync(cancellationToken))
            throw new StorageProviderNotReadyException();
    }

    public sealed record Snapshot<T>(IReadOnlyList<T> Items, IReadOnlyDictionary<string, string?> Versions);

    /// <summary>Reads only one bounded page from a module collection. No other record payloads are opened.</summary>
    public async Task<YamlCollectionPage<T>> LoadPageAsync<T>(
        string featureFile, string module, string entityFolder, Func<T, string> idSelector,
        int offset = 0, int pageSize = 30, string? minimumModifiedUtc = null,
        CancellationToken cancellationToken = default)
    {
        var registeredFeatureFile = ModuleCollectionRegistry.GetRequiredFeatureFile(module, entityFolder);
        if (!string.Equals(featureFile, registeredFeatureFile, StringComparison.Ordinal))
            throw new InvalidOperationException($"Collection feature mapping mismatch for {module}/{entityFolder}.");
        // The browser paging operation checks the feature flag itself; avoid
        // reading the same settings file twice on a page navigation.
        if (!await storage.IsReadyAsync(cancellationToken))
            throw new StorageProviderNotReadyException();
        if (storage is not IPagedYamlRecordProvider pagedStorage)
            throw new NotSupportedException("The selected canonical provider does not support bounded collection paging.");

        var page = await pagedStorage.ReadCollectionPageAsync<T>(
            featureFile, Math.Max(0, offset), Math.Clamp(pageSize, 1, 100), minimumModifiedUtc, cancellationToken);
        var versions = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var item in page.Items)
        {
            ArgumentNullException.ThrowIfNull(item);
            var id = idSelector(item);
            if (string.IsNullOrWhiteSpace(id))
                throw new InvalidDataException($"Canonical collection '{module}/{entityFolder}' contains an item without a stable ID.");
            var expectedPath = BuildPath(module, entityFolder, id);
            ValidateOwnership(item, module, entityFolder, id);

            // A page must represent each canonical entity exactly once. Duplicate
            // IDs make row selection, version tokens and subsequent writes ambiguous.
            if (versions.ContainsKey(id))
                throw new InvalidDataException($"Canonical page contains duplicate entity ID '{id}' in '{module}/{entityFolder}'.");

            var versionToken = page.Versions.GetValueOrDefault(id);
            if (string.IsNullOrWhiteSpace(versionToken))
                throw new InvalidDataException($"Canonical page did not return a version token for '{expectedPath}'.");
            versions.Add(id, versionToken);
        }
        return new YamlCollectionPage<T>(page.Items, page.Total, page.HasMore, versions);
    }

    public async Task<Snapshot<T>> LoadAsync<T>(
        string featureFile,
        string module,
        string entityFolder,
        Func<T, string> idSelector,
        CancellationToken cancellationToken = default)
    {
        var registeredFeatureFile = ModuleCollectionRegistry.GetRequiredFeatureFile(module, entityFolder);
        if (!string.Equals(featureFile, registeredFeatureFile, StringComparison.Ordinal))
            throw new InvalidOperationException($"Collection feature mapping mismatch for {module}/{entityFolder}.");
        await EnsureReadyAsync(featureFile,cancellationToken);

        var paths = await storage.ListAsync($"{module}/{entityFolder}/", cancellationToken);
        var entries = new List<(T Item, DateTimeOffset ModifiedUtc, string Id, string? VersionToken)>(paths.Count);
        var versions = new Dictionary<string, string?>(StringComparer.Ordinal);

        // File-system and Drive reads are asynchronous I/O. The previous code
        // awaited every record serially, so page startup accumulated every file
        // latency. Use small bounded batches to keep provider pressure controlled.
        const int readBatchSize = 12;
        for (var offset = 0; offset < paths.Count; offset += readBatchSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var batch = paths.Skip(offset).Take(readBatchSize);
            var results = await Task.WhenAll(batch.Select(ReadEntryAsync));
            foreach (var result in results)
            {
                if (result is null) continue;
                entries.Add((result.Value.Item, result.Value.ModifiedUtc, result.Value.Id, result.Value.VersionToken));
                versions[result.Value.Id] = result.Value.VersionToken;
            }
        }

        return new Snapshot<T>(
            entries.OrderByDescending(entry => entry.ModifiedUtc).Select(entry => entry.Item).ToArray(),
            versions);

        async Task<(T Item, DateTimeOffset ModifiedUtc, string Id, string? VersionToken)?> ReadEntryAsync(string path)
        {
            var read = await storage.ReadAsync(path, cancellationToken);
            if (string.IsNullOrWhiteSpace(read.Yaml)) return null;
            var document = serializer.Deserialize<YamlRecordDocument<T>>(read.Yaml);
            if (document is null || document.Canonical is null || document.Record is null) return null;
            if (!string.Equals(document.Canonical.ModuleName,module,StringComparison.Ordinal)
                || !string.Equals(document.Canonical.EntityFolder,entityFolder,StringComparison.Ordinal))
                throw new InvalidDataException($"Canonical collection record '{path}' has mismatched collection metadata.");
            var id = document.Canonical.EntityId;
            if (string.IsNullOrWhiteSpace(id) || !string.Equals(idSelector(document.Record), id, StringComparison.Ordinal))
                throw new InvalidDataException($"Canonical collection record '{path}' has inconsistent identity metadata.");
            if (!string.Equals(path, BuildPath(module, entityFolder, id), StringComparison.Ordinal))
                throw new InvalidDataException($"Canonical collection record '{path}' does not match its deterministic key.");
            ValidateOwnership(document.Record, module, entityFolder, id);
            var modified = DateTimeOffset.TryParse(document.Canonical.LastModifiedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var timestamp)
                ? timestamp : DateTimeOffset.MinValue;
            return (document.Record, modified, id, read.VersionToken);
        }
    }

    private async Task EnsureReadyAsync(string featureFile,CancellationToken cancellationToken)
    {
        if (!await sessionStore.IsFeatureEnabledAsync(featureFile))
            throw new StorageFeatureDisabledException(featureFile);
        if (!await storage.IsReadyAsync(cancellationToken))
            throw new StorageProviderNotReadyException();
    }

    public async Task<string?> SaveAsync<T>(
        string module,
        string entityFolder,
        T item,
        string id,
        string? expectedVersionToken,
        CancellationToken cancellationToken = default)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A stable record ID is required.", nameof(id));
        ArgumentNullException.ThrowIfNull(item);
        ValidateOwnership(item, module, entityFolder, id);
        await EnsureReadyAsyncForCollection(module, entityFolder, cancellationToken);
        var result = await storage.WriteAsync(BuildPath(module, entityFolder, id), serializer.Serialize(CreateDocument(module, entityFolder, id, item)), expectedVersionToken, cancellationToken);
        if (result.ConflictDetected) throw new RecordConcurrencyConflictException(id);
        if (!result.Success) throw new IOException($"Could not save module record '{id}'.");
        return result.NewVersionToken;
    }

    public async Task DeleteAsync(
        string module,
        string entityFolder,
        string id,
        string? expectedVersionToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A stable record ID is required.", nameof(id));
        if (string.IsNullOrWhiteSpace(expectedVersionToken))
            throw new InvalidOperationException("A version token is required before deleting a module record. Reload the record and try again.");
        await EnsureReadyAsyncForCollection(module, entityFolder, cancellationToken);
        await storage.DeleteAsync(BuildPath(module, entityFolder, id), expectedVersionToken, cancellationToken);
    }

    /// <summary>Creates exactly one module record; it never rewrites the containing collection.</summary>
    public async Task<ReturnResult> CreateAsync<T>(
        string module, string entityFolder, T item, Func<T, string> idSelector,
        CancellationToken cancellationToken = default)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(idSelector);
        var id = idSelector(item);
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("A stable record ID is required.", nameof(item));
        ValidateOwnership(item, module, entityFolder, id);
        await EnsureReadyAsyncForCollection(module, entityFolder, cancellationToken);
        var result = await storage.WriteAsync(
            BuildPath(module, entityFolder, id),
            serializer.Serialize(CreateDocument(module, entityFolder, id, item)),
            null,
            cancellationToken);
        return new ReturnResult(result.Success, result.ConflictDetected, result.NewVersionToken);
    }

    /// <summary>Writes many independent records through one provider batch call.</summary>
    public async Task<IReadOnlyList<YamlRecordBatchResult>> WriteBatchAsync<T>(
        string module, string entityFolder, IReadOnlyCollection<YamlRecordWriteRequest<T>> requests,
        CancellationToken cancellationToken = default) where T : class
    {
        if (requests.Count == 0) return [];
        await EnsureReadyAsyncForCollection(module, entityFolder, cancellationToken);
        var writes = requests.Select(request =>
        {
            if (string.IsNullOrWhiteSpace(request.RecordId)) throw new ArgumentException("A stable record ID is required.");
            ArgumentNullException.ThrowIfNull(request.Record);
            ValidateOwnership(request.Record, module, entityFolder, request.RecordId);
            return new YamlRecordBatchWrite(BuildPath(module, entityFolder, request.RecordId),
                serializer.Serialize(CreateDocument(module, entityFolder, request.RecordId, request.Record)),
                request.ExpectedVersionToken);
        }).ToArray();
        if (storage is IYamlRecordBatchProvider batch)
            return await batch.WriteBatchAsync(writes, cancellationToken);
        var fallback = await Task.WhenAll(writes.Select(async write =>
        {
            try { var result = await storage.WriteAsync(write.RelativePath, write.Yaml, write.ExpectedVersionToken, cancellationToken);
                return new YamlRecordBatchResult(write.RelativePath, result.Success, result.ConflictDetected, result.NewVersionToken); }
            catch (Exception ex) when (ex is not OperationCanceledException) { return new YamlRecordBatchResult(write.RelativePath, false, false, Error: ex.Message); }
        }));
        return fallback;
    }

    public async Task<IReadOnlyList<YamlRecordBatchResult>> DeleteBatchAsync(
        string module, string entityFolder, IReadOnlyCollection<(string RecordId, string? ExpectedVersionToken)> requests,
        CancellationToken cancellationToken = default)
    {
        if (requests.Count == 0) return [];
        await EnsureReadyAsyncForCollection(module, entityFolder, cancellationToken);
        if (requests.Any(request => string.IsNullOrWhiteSpace(request.ExpectedVersionToken)))
            throw new InvalidOperationException("A version token is required before deleting a module record.");
        var deletes = requests.Select(request => new YamlRecordBatchDelete(
            BuildPath(module, entityFolder, request.RecordId), request.ExpectedVersionToken)).ToArray();
        if (storage is IYamlRecordBatchProvider batch)
            return await batch.DeleteBatchAsync(deletes, cancellationToken);
        return await Task.WhenAll(deletes.Select(async item =>
        {
            try { await storage.DeleteAsync(item.RelativePath, item.ExpectedVersionToken, cancellationToken);
                return new YamlRecordBatchResult(item.RelativePath, true, false); }
            catch (Exception ex) when (ex is not OperationCanceledException) { return new YamlRecordBatchResult(item.RelativePath, false, ex.Message.Contains("changed", StringComparison.OrdinalIgnoreCase), Error: ex.Message); }
        }));
    }

    private async Task EnsureFeatureEnabledAsync(string module, string entityFolder)
    {
        var fileName = ModuleCollectionRegistry.GetRequiredFeatureFile(module, entityFolder);
        if(!await sessionStore.IsFeatureEnabledAsync(fileName))
            throw new StorageFeatureDisabledException(fileName);
    }

    private static void ValidateOwnership<T>(T item, string module, string entityFolder, string id)
    {
        if (item is ICanonicalEntity<string> entity
            && (!string.Equals(entity.ModuleName, module, StringComparison.Ordinal)
                || !string.Equals(entity.EntityFolder, entityFolder, StringComparison.Ordinal)
                || !string.Equals(entity.Id, id, StringComparison.Ordinal)))
            throw new InvalidDataException($"Record '{id}' does not belong to module collection {module}/{entityFolder}.");
    }

    private static YamlRecordDocument<T> CreateDocument<T>(string module, string entityFolder, string id, T item) => new()
    {
        Canonical = new YamlRecordMetadata
        {
            ModuleName = module,
            EntityFolder = entityFolder,
            EntityId = id,
            LastModifiedUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)
        },
        Record = item
    };

    private static string BuildPath(string module, string entityFolder, string id)
        => YamlRecordPath.Build(module, entityFolder, id);
}


