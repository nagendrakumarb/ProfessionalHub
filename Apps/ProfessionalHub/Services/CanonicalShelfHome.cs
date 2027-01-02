using System.Collections.Concurrent;
using System.Globalization;
using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>
/// Shelf-specific physical custodian for one canonical entity collection.
/// Register a separate scoped instance for every module/entity pair.
/// </summary>
public sealed class CanonicalShelfHome<T>(
    ICanonicalStorageProvider storage,
    ICanonicalYamlSerializer serializer,
    SessionYamlStore sessionStore,
    string moduleName,
    string entityFolder,
    string featureFile,
    Func<T, string> idSelector) : ICanonicalHome<string, T>, ICanonicalDeletableHome<string, T>, ICanonicalCreatableHome<string, T>, ICanonicalShelfCatalog<T> where T : class, ICanonicalEntity<string>
{
    private readonly ConcurrentDictionary<Guid, CheckoutLease<string, T>> leases = new();

    public async ValueTask<T?> LocateAsync(string key, CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct);
        var read = await storage.ReadAsync(PathFor(key), ct);
        if (string.IsNullOrWhiteSpace(read.Yaml)) return null;
        return ReadDocument(read.Yaml, key).Record;
    }

    public async ValueTask<CheckoutLease<string, T>> CheckoutAsync(string key, CancellationToken ct = default)
        => await CheckoutAsync(key, $"{moduleName}/{entityFolder}", ct);

    public async ValueTask<CheckoutLease<string, T>> CheckoutAsync(string key, string borrowerComponent, CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct);
        var read = await storage.ReadAsync(PathFor(key), ct);
        if (string.IsNullOrWhiteSpace(read.Yaml))
            throw new KeyNotFoundException($"Canonical record '{key}' was not found in {moduleName}/{entityFolder}.");

        var record = ReadDocument(read.Yaml, key).Record;
        var lease = new CheckoutLease<string, T>(
            Guid.NewGuid(), key, record, read.VersionToken ?? string.Empty,
            id => leases.TryRemove(id, out _), borrowerComponent);
        leases[lease.LeaseId] = lease;
        return lease;
    }

    public async ValueTask<ReturnResult> ReturnAsync(CheckoutLease<string, T> lease, T updated, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(lease);
        if (lease.IsReleased
            || !leases.TryGetValue(lease.LeaseId, out var registered)
            || !ReferenceEquals(registered, lease))
            throw new InvalidOperationException("The canonical checkout lease is no longer active or belongs to another shelf.");

        var registration = new KeyValuePair<Guid, CheckoutLease<string, T>>(lease.LeaseId, registered);
        if (!((ICollection<KeyValuePair<Guid, CheckoutLease<string, T>>>)leases).Remove(registration))
            throw new InvalidOperationException("The canonical checkout lease is no longer active.");

        try
        {
            ValidateEntity(updated, lease.EntityId);
            if (!string.Equals(idSelector(updated), lease.EntityId, StringComparison.Ordinal))
                throw new InvalidOperationException("A canonical entity cannot change its identity while checked out.");

            var document = new CanonicalCollectionDocument<T>
            {
                Canonical = new CanonicalCollectionMetadata
                {
                    ModuleName = moduleName,
                    EntityFolder = entityFolder,
                    EntityId = lease.EntityId,
                    LastModifiedUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)
                },
                Record = updated
            };
            var result = await storage.WriteAsync(PathFor(lease.EntityId), serializer.Serialize(document), lease.CheckoutVersionToken, ct);
            if (result.Success) await VerifyPersistedAsync(lease.EntityId, updated, ct);
            return new ReturnResult(result.Success, result.ConflictDetected, result.NewVersionToken);
        }
        finally
        {
            lease.Dispose();
        }
    }

    public ValueTask ReleaseWithoutChangesAsync(CheckoutLease<string, T> lease)
    {
        ArgumentNullException.ThrowIfNull(lease);
        if (lease.IsReleased
            || !leases.TryGetValue(lease.LeaseId, out var registered)
            || !ReferenceEquals(registered, lease))
            throw new InvalidOperationException("The canonical checkout lease does not belong to this shelf or is no longer active.");

        var registration = new KeyValuePair<Guid, CheckoutLease<string, T>>(lease.LeaseId, registered);
        if (!((ICollection<KeyValuePair<Guid, CheckoutLease<string, T>>>)leases).Remove(registration))
            throw new InvalidOperationException("The canonical checkout lease is no longer active.");

        lease.Dispose();
        return ValueTask.CompletedTask;
    }

    public async ValueTask<ReturnResult> CreateAsync(T item, CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct);
        var id = idSelector(item);
        ValidateEntity(item, id);
        var document = new CanonicalCollectionDocument<T>
        {
            Canonical = new CanonicalCollectionMetadata
            {
                ModuleName = moduleName,
                EntityFolder = entityFolder,
                EntityId = id,
                LastModifiedUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)
            },
            Record = item
        };
        var result = await storage.WriteAsync(PathFor(id), serializer.Serialize(document), null, ct);
        if (result.Success) await VerifyPersistedAsync(id, item, ct);
        return new ReturnResult(result.Success, result.ConflictDetected, result.NewVersionToken);
    }

    public async ValueTask DeleteAsync(string key, string? expectedVersionToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("A stable canonical entity ID is required.", nameof(key));
        if (string.IsNullOrWhiteSpace(expectedVersionToken))
            throw new InvalidOperationException("A version token is required before deleting a canonical record. Reload the record and try again.");
        await EnsureReadyAsync(ct);
        await storage.DeleteAsync(PathFor(key), expectedVersionToken, ct);
    }

    public async ValueTask<CanonicalStoragePage<T>> ReadPageAsync(int offset = 0, int limit = 30, CancellationToken ct = default)
    {
        // The browser paging operation validates the feature flag itself. Avoid a
        // second feature-settings round trip for every page request.
        if (!await storage.IsReadyAsync(ct))
            throw new InvalidOperationException("The selected canonical data source is not ready.");
        if (storage is not ICanonicalPagedStorageProvider paged)
            throw new NotSupportedException("The selected canonical provider does not support bounded shelf paging.");

        var page = await paged.ReadCollectionPageAsync<T>(featureFile, Math.Max(0, offset), Math.Clamp(limit, 1, 100), null, ct);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in page.Items)
        {
            ArgumentNullException.ThrowIfNull(item);
            var id = idSelector(item);
            if (string.IsNullOrWhiteSpace(id))
                throw new InvalidDataException($"The {moduleName}/{entityFolder} shelf contains a record without a stable ID.");
            ValidateEntity(item, id);
            if (!seenIds.Add(id))
                throw new InvalidDataException($"The {moduleName}/{entityFolder} shelf page contains duplicate entity ID '{id}'.");
            if (!page.Versions.TryGetValue(id, out var version) || string.IsNullOrWhiteSpace(version))
                throw new InvalidDataException($"The canonical page did not return a version token for '{id}'.");
        }
        return page;
    }

    public int ActiveLeaseCount => leases.Count;

    private async Task EnsureReadyAsync(CancellationToken ct)
    {
        if (!await sessionStore.IsFeatureEnabledAsync(featureFile))
            throw new InvalidOperationException($"The {moduleName}/{entityFolder} feature is disabled in Data Source Settings.");
        if (!await storage.IsReadyAsync(ct))
            throw new InvalidOperationException("The selected canonical data source is not ready.");
    }

    private async Task VerifyPersistedAsync(string id, T expected, CancellationToken ct)
    {
        Exception? lastError = null;
        var expectedYaml = serializer.Serialize(expected);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                var read = await storage.ReadAsync(PathFor(id), ct);
                if (!string.IsNullOrWhiteSpace(read.Yaml))
                {
                    var persisted = ReadDocument(read.Yaml, id).Record;
                    if (string.Equals(serializer.Serialize(persisted), expectedYaml, StringComparison.Ordinal))
                        return;
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { lastError = ex; }
            if (attempt < 4) await Task.Delay(TimeSpan.FromMilliseconds(150 * (attempt + 1)), ct);
        }
        throw new IOException($"The {moduleName}/{entityFolder} record '{id}' was written but could not be read back from its canonical path.", lastError);
    }

    private CanonicalCollectionDocument<T> ReadDocument(string yaml, string id)
    {
        var document = serializer.Deserialize<CanonicalCollectionDocument<T>>(yaml);
        if (document?.Record is null || document.Canonical is null)
            throw new InvalidDataException($"Canonical record '{PathFor(id)}' contains an invalid document.");
        if (!string.Equals(document.Canonical.ModuleName, moduleName, StringComparison.Ordinal)
            || !string.Equals(document.Canonical.EntityFolder, entityFolder, StringComparison.Ordinal)
            || !string.Equals(document.Canonical.EntityId, id, StringComparison.Ordinal)
            || !string.Equals(idSelector(document.Record), id, StringComparison.Ordinal))
            throw new InvalidDataException($"Canonical record '{PathFor(id)}' has inconsistent identity metadata.");
        ValidateEntity(document.Record, id);
        return document;
    }

    private void ValidateEntity(T record, string id)
    {
        if (!string.Equals(record.Id, id, StringComparison.Ordinal)
            || !string.Equals(record.ModuleName, moduleName, StringComparison.Ordinal)
            || !string.Equals(record.EntityFolder, entityFolder, StringComparison.Ordinal))
            throw new InvalidDataException($"Entity '{id}' does not belong to its registered canonical shelf {moduleName}/{entityFolder}.");
    }

    private string PathFor(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A stable canonical entity ID is required.", nameof(id));
        return CanonicalRecordPath.Build(moduleName, entityFolder, id);
    }
}

public static class CanonicalShelfCatalogExtensions
{
    /// <summary>Reads a complete catalog as bounded pages for report calculations and explicit full exports.</summary>
    public static async Task<List<T>> ReadAllPagesAsync<T>(this ICanonicalShelfCatalog<T> catalog, int pageSize = 10, CancellationToken ct = default)
    {
        var all = new List<T>();
        var offset = 0;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var page = await catalog.ReadPageAsync(offset, pageSize, ct);
            all.AddRange(page.Items);
            offset += page.Items.Count;
            if (!page.HasMore || page.Items.Count == 0) return all;
        }
    }
}

