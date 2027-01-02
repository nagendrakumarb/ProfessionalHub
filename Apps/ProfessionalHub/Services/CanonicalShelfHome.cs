using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>
/// Typed compatibility adapter for existing shelf consumers. All physical
/// storage, YAML envelopes, feature checks, checkout leases and version checks
/// are owned by ModuleRecordRepository.
/// </summary>
public sealed class CanonicalShelfHome<T>(
    ModuleRecordRepository records,
    string moduleName,
    string entityFolder,
    string featureFile,
    Func<T, string> idSelector)
    : ICanonicalHome<string, T>,
      ICanonicalDeletableHome<string, T>,
      ICanonicalCreatableHome<string, T>,
      ICanonicalShelfCatalog<T>
    where T : class, ICanonicalEntity<string>
{
    public async ValueTask<T?> LocateAsync(string key, CancellationToken ct = default)
        => await records.GetAsync<T>(moduleName, entityFolder, key, ct);

    public async ValueTask<CheckoutLease<string, T>> CheckoutAsync(string key, CancellationToken ct = default)
        => await records.CheckoutAsync<T>(moduleName, entityFolder, key, $"{moduleName}/{entityFolder}", ct);

    public async ValueTask<CheckoutLease<string, T>> CheckoutAsync(string key, string borrowerComponent, CancellationToken ct = default)
        => await records.CheckoutAsync<T>(moduleName, entityFolder, key, borrowerComponent, ct);

    public async ValueTask<ReturnResult> ReturnAsync(CheckoutLease<string, T> lease, T updated, CancellationToken ct = default)
        => await records.ReturnAsync(moduleName, entityFolder, lease, updated, idSelector, ct);

    public ValueTask ReleaseWithoutChangesAsync(CheckoutLease<string, T> lease)
        => records.ReleaseWithoutChangesAsync(lease);

    public async ValueTask<ReturnResult> CreateAsync(T item, CancellationToken ct = default)
        => await CreateThroughRepositoryAsync(item, ct);

    public async ValueTask DeleteAsync(string key, string? expectedVersionToken, CancellationToken ct = default)
        => await DeleteThroughRepositoryAsync(key, expectedVersionToken, ct);

    public async ValueTask<CanonicalStoragePage<T>> ReadPageAsync(
        int offset = 0, int limit = 30, CancellationToken ct = default)
    {
        var registeredFeatureFile = CanonicalCollectionRegistry.GetRequiredFeatureFile(moduleName, entityFolder);
        if (!string.Equals(featureFile, registeredFeatureFile, StringComparison.Ordinal))
            throw new InvalidOperationException($"Shelf feature mapping mismatch for {moduleName}/{entityFolder}.");
        var page = await records.ListPageAsync(
            registeredFeatureFile, moduleName, entityFolder, idSelector,
            offset, limit, cancellationToken: ct);
        return new CanonicalStoragePage<T>(page.Items, page.Total, page.HasMore, page.Versions);
    }

    private async ValueTask<ReturnResult> CreateThroughRepositoryAsync(T item, CancellationToken ct)
    {
        var result = await records.CreateAsync(moduleName, entityFolder, item, idSelector, ct);
        return new ReturnResult(result.IsSuccess, result.Status == RecordSaveStatus.Conflict, result.VersionToken);
    }

    private async ValueTask DeleteThroughRepositoryAsync(string key, string? expectedVersionToken, CancellationToken ct)
    {
        var result = await records.DeleteAsync(moduleName, entityFolder, key, expectedVersionToken, ct);
        if (!result.IsSuccess)
            throw new IOException(result.Error ?? $"Could not delete canonical record '{key}'.");
    }

    public int ActiveLeaseCount => records.ActiveLeaseCount;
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

