using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>
/// Typed compatibility adapter for existing shelf consumers. All physical
/// storage, YAML envelopes, feature checks, checkout leases and version checks
/// are owned by CanonicalCollectionStore.
/// </summary>
public sealed class CanonicalShelfHome<T>(
    CanonicalCollectionStore canonical,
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
    public ValueTask<T?> LocateAsync(string key, CancellationToken ct = default)
        => canonical.LocateAsync<T>(moduleName, entityFolder, key, ct);

    public Task<CheckoutLease<string, T>> CheckoutAsync(string key, CancellationToken ct = default)
        => canonical.CheckoutAsync<T>(moduleName, entityFolder, key, $"{moduleName}/{entityFolder}", ct);

    public Task<CheckoutLease<string, T>> CheckoutAsync(string key, string borrowerComponent, CancellationToken ct = default)
        => canonical.CheckoutAsync<T>(moduleName, entityFolder, key, borrowerComponent, ct);

    public Task<ReturnResult> ReturnAsync(CheckoutLease<string, T> lease, T updated, CancellationToken ct = default)
        => canonical.ReturnAsync(moduleName, entityFolder, lease, updated, idSelector, ct);

    public ValueTask ReleaseWithoutChangesAsync(CheckoutLease<string, T> lease)
        => canonical.ReleaseWithoutChangesAsync(lease);

    public Task<ReturnResult> CreateAsync(T item, CancellationToken ct = default)
        => canonical.CreateAsync(moduleName, entityFolder, item, idSelector, ct);

    public Task DeleteAsync(string key, string? expectedVersionToken, CancellationToken ct = default)
        => canonical.DeleteAsync(moduleName, entityFolder, key, expectedVersionToken, ct);

    public async ValueTask<CanonicalStoragePage<T>> ReadPageAsync(
        int offset = 0, int limit = 30, CancellationToken ct = default)
    {
        var page = await canonical.LoadPageAsync(
            featureFile, moduleName, entityFolder, idSelector,
            offset, limit, cancellationToken: ct);
        return new CanonicalStoragePage<T>(page.Items, page.Total, page.HasMore, page.Versions);
    }

    // Kept for existing diagnostics; the common store owns all leases.
    public int ActiveLeaseCount => canonical.ActiveLeaseCount;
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

