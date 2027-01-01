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
    public ValueTask<ReturnResult> ReturnAsync(CheckoutLease<string,CareerDocument> lease,CareerDocument updated,CancellationToken ct=default)=>home.ReturnAsync(lease,updated with{LastModifiedUtc=DateTimeOffset.UtcNow},ct);
    public ValueTask ReleaseWithoutChangesAsync(CheckoutLease<string,CareerDocument> lease)=>home.ReleaseWithoutChangesAsync(lease);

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
        if(result.ConflictDetected)return;
        if(!result.Success)throw new IOException("The document could not be initialized in the canonical data source.");
    }
}
