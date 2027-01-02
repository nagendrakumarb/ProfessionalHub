using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

public interface ICareerDocumentCatalog
{
    Task<HashSet<string>> ListKeysAsync();
    Task EnsureAsync(CareerDocument document);
}

/// <summary>Career document catalog operations over module-owned record CRUD.</summary>
public sealed class CareerDocumentHome(ModuleRecordRepository records) : ICanonicalHome<string, CareerDocument>, ICareerDocumentCatalog
{
    private const string Module = "Career";
    private const string Entity = "Documents";
    private static string NormalizeKey(string key) => key.StartsWith("career/", StringComparison.OrdinalIgnoreCase) ? key : "career/" + key;

    public async ValueTask<CareerDocument?> LocateAsync(string key, CancellationToken ct = default) =>
        await records.GetAsync<CareerDocument>(Module, Entity, NormalizeKey(key), ct);

    public async ValueTask<CheckoutLease<string, CareerDocument>> CheckoutAsync(string key, CancellationToken ct = default) =>
        await records.CheckoutAsync<CareerDocument>(Module, Entity, NormalizeKey(key), "Career document editor", ct);

    public async ValueTask<CheckoutLease<string, CareerDocument>> CheckoutAsync(string key, string borrowerComponent, CancellationToken ct = default) =>
        await records.CheckoutAsync<CareerDocument>(Module, Entity, NormalizeKey(key), borrowerComponent, ct);

    public async ValueTask<ReturnResult> ReturnAsync(CheckoutLease<string, CareerDocument> lease, CareerDocument updated, CancellationToken ct = default) =>
        await records.ReturnAsync(Module, Entity, lease,
            updated with { Key = NormalizeKey(updated.Key), LastModifiedUtc = DateTimeOffset.UtcNow },
            item => NormalizeKey(item.Key), ct);

    public ValueTask ReleaseWithoutChangesAsync(CheckoutLease<string, CareerDocument> lease) =>
        records.ReleaseWithoutChangesAsync(lease);

    public async Task<HashSet<string>> ListKeysAsync()
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var offset = 0;
        while (true)
        {
            var page = await records.ListPageAsync<CareerDocument>(ModuleCollectionRegistry.GetRequiredFeatureFile(Module, Entity), Module, Entity, x => NormalizeKey(x.Key), offset, 100);
            foreach (var item in page.Items) keys.Add(NormalizeKey(item.Key));
            if (!page.HasMore || page.Items.Count == 0) return keys;
            offset += page.Items.Count;
        }
    }

    public async Task EnsureAsync(CareerDocument document)
    {
        var item = document with { Key = NormalizeKey(document.Key), LastModifiedUtc = DateTimeOffset.UtcNow };
        if (await records.GetAsync<CareerDocument>(Module, Entity, item.Key) is not null) return;
        var result = await records.CreateAsync(Module, Entity, item, x => NormalizeKey(x.Key));
        if (!result.IsSuccess && result.Status != RecordSaveStatus.Conflict)
            throw new IOException(result.Error ?? "The document could not be initialized in the module data source.");
    }
}
