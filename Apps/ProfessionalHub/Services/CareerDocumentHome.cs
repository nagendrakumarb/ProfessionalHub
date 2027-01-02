using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

public interface ICareerDocumentCatalog
{
    Task<HashSet<string>> ListKeysAsync();
    Task EnsureAsync(CareerDocument document);
}

/// <summary>
/// Career documents use the same canonical per-record envelope and stable-ID
/// storage contract as every other module collection.
/// </summary>
public sealed class CareerDocumentHome : ICanonicalHome<string, CareerDocument>, ICareerDocumentCatalog
{
    private readonly CanonicalShelfHome<CareerDocument> home;

    public CareerDocumentHome(
        ICanonicalStorageProvider storage,
        ICanonicalYamlSerializer serializer,
        SessionYamlStore sessionStore)
    {
        home = new CanonicalShelfHome<CareerDocument>(
            storage, serializer, sessionStore, "Career", "Documents", "career-documents.yaml",
            document => NormalizeKey(document.Key));
    }

    private static string NormalizeKey(string key) =>
        key.StartsWith("career/", StringComparison.OrdinalIgnoreCase) ? key : "career/" + key;

    public ValueTask<CareerDocument?> LocateAsync(string key, CancellationToken ct = default) =>
        home.LocateAsync(NormalizeKey(key), ct);

    public ValueTask<CheckoutLease<string, CareerDocument>> CheckoutAsync(string key, CancellationToken ct = default) =>
        home.CheckoutAsync(NormalizeKey(key), ct);

    public ValueTask<CheckoutLease<string, CareerDocument>> CheckoutAsync(string key, string borrowerComponent, CancellationToken ct = default) =>
        home.CheckoutAsync(NormalizeKey(key), borrowerComponent, ct);

    public ValueTask<ReturnResult> ReturnAsync(CheckoutLease<string, CareerDocument> lease, CareerDocument updated, CancellationToken ct = default) =>
        home.ReturnAsync(lease, updated with { Key = NormalizeKey(updated.Key), LastModifiedUtc = DateTimeOffset.UtcNow }, ct);

    public ValueTask ReleaseWithoutChangesAsync(CheckoutLease<string, CareerDocument> lease) =>
        home.ReleaseWithoutChangesAsync(lease);

    public async Task<HashSet<string>> ListKeysAsync() =>
        (await home.ReadAllPagesAsync()).Select(document => document.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public async Task EnsureAsync(CareerDocument document)
    {
        var normalized = document with { Key = NormalizeKey(document.Key) };
        if (await home.LocateAsync(normalized.Key) is not null) return;
        var result = await home.CreateAsync(normalized);
        if (!result.Success && !result.ConflictDetected)
            throw new IOException("The document could not be initialized in the canonical data source.");
        if (result.ConflictDetected && await home.LocateAsync(normalized.Key) is null)
            throw new IOException("The document creation conflicted, but the canonical record could not be read back.");
    }
}
