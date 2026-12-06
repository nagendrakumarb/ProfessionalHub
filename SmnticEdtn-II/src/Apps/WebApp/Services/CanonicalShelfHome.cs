using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>
/// A scoped, shelf-specific canonical home. Register one instance per module/entity pair;
/// do not share an instance across shelves.
/// </summary>
public sealed class CanonicalShelfHome<T>(
    CanonicalCollectionStore store,
    string moduleName,
    string entityFolder,
    Func<T, string> idSelector) : ICanonicalHome<string, T> where T : class
{
    public ValueTask<T?> LocateAsync(string key, CancellationToken ct = default)
        => new(store.LocateAsync<T>(moduleName, entityFolder, key, ct));

    public async ValueTask<CheckoutLease<string, T>> CheckoutAsync(string key, CancellationToken ct = default)
        => await CheckoutAsync(key, $"{moduleName}/{entityFolder}", ct);

    public async ValueTask<CheckoutLease<string, T>> CheckoutAsync(string key, string borrowerComponent, CancellationToken ct = default)
        => await store.CheckoutAsync<T>(moduleName, entityFolder, key, borrowerComponent, ct);

    public ValueTask<ReturnResult> ReturnAsync(CheckoutLease<string, T> lease, T updated, CancellationToken ct = default)
        => new(store.ReturnAsync(moduleName, entityFolder, lease, updated, idSelector, ct));

    public ValueTask ReleaseWithoutChangesAsync(CheckoutLease<string, T> lease)
        => store.ReleaseWithoutChangesAsync(lease);
}