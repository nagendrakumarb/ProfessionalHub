using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

public interface ICareerDocumentCatalog
{
    Task<HashSet<string>> ListKeysAsync();
    Task EnsureAsync(CareerDocument document);
}

/// <summary>Canonical shelf for career documents. Each record is stored at Career/Documents/{id}.yaml.</summary>
public sealed class CareerDocumentHome : ICanonicalHome<string,CareerDocument>, ICareerDocumentCatalog
{
    private readonly CanonicalYamlHome<string,CareerDocument> home;
    private readonly ICanonicalStorageProvider storage;
    private readonly ICanonicalYamlSerializer serializer;
    public CareerDocumentHome(ICanonicalStorageProvider storage,ICanonicalYamlSerializer serializer)
    {
        this.storage=storage;this.serializer=serializer;
        home=new(storage,serializer,PathFor,record=>record.Key.StartsWith("career/",StringComparison.OrdinalIgnoreCase)?record.Key[7..]:record.Key);
    }
    private static string PathFor(string key)
    {
        var id=key.StartsWith("career/",StringComparison.OrdinalIgnoreCase)?key[7..]:key;
        return CanonicalRecordPath.Build("Career","Documents",id);
    }
    public ValueTask<CareerDocument?> LocateAsync(string key,CancellationToken ct=default)=>home.LocateAsync(key,ct);
    public ValueTask<CheckoutLease<string,CareerDocument>> CheckoutAsync(string key,CancellationToken ct=default)=>home.CheckoutAsync(key,ct);
    public ValueTask<CheckoutLease<string,CareerDocument>> CheckoutAsync(string key,string borrowerComponent,CancellationToken ct=default)=>home.CheckoutAsync(key,borrowerComponent,ct);
    public async ValueTask<ReturnResult> ReturnAsync(CheckoutLease<string,CareerDocument> lease,CareerDocument updated,CancellationToken ct=default)
    {
        var saved = updated with { LastModifiedUtc = DateTimeOffset.UtcNow };
        var result = await home.ReturnAsync(lease, saved, ct);
        if (result.Success) await VerifyPersistedAsync(lease.EntityId, saved, requireExactContent: true, ct: ct);
        return result;
    }
    public ValueTask ReleaseWithoutChangesAsync(CheckoutLease<string,CareerDocument> lease)=>home.ReleaseWithoutChangesAsync(lease);

    private async Task VerifyPersistedAsync(string key, CareerDocument? expected, bool requireExactContent, CancellationToken ct)
    {
        Exception? lastError = null;
        var expectedYaml = expected is null ? null : serializer.Serialize(expected);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                var read = await storage.ReadAsync(PathFor(key), ct);
                if (!string.IsNullOrWhiteSpace(read.Yaml))
                {
                    var persisted = serializer.Deserialize<CareerDocument>(read.Yaml);
                    if (persisted is not null
                        && string.Equals(persisted.Key, key, StringComparison.OrdinalIgnoreCase)
                        && (!requireExactContent || string.Equals(serializer.Serialize(persisted), expectedYaml, StringComparison.Ordinal)))
                        return;
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { lastError = ex; }
            if (attempt < 4) await Task.Delay(TimeSpan.FromMilliseconds(150 * (attempt + 1)), ct);
        }
        throw new IOException($"Career document '{key}' was written but could not be read back from its canonical path.", lastError);
    }

    public async Task<HashSet<string>> ListKeysAsync()
    {
        var paths=await storage.ListAsync("Career/Documents");
        return paths.Where(path=>path.EndsWith(".yaml",StringComparison.OrdinalIgnoreCase))
            .Select(path=>Path.GetFileNameWithoutExtension(path))
            .Select(id=>$"career/{id}").ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
    public async Task EnsureAsync(CareerDocument document)
    {
        if(await home.LocateAsync(document.Key) is not null)return;
        var result=await storage.WriteAsync(PathFor(document.Key),serializer.Serialize(document),null);
        if(!result.Success && !result.ConflictDetected)throw new IOException("The document could not be initialized in the canonical data source.");
        await VerifyPersistedAsync(document.Key, document, requireExactContent: !result.ConflictDetected, ct: CancellationToken.None);
    }
}

