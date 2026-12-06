using System.Text.Json;
using ProfessionalHub.Models;
using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

public sealed class AnalysisHistoryService(
    ICanonicalShelfCatalog<AnalysisRecord> catalog,
    ICanonicalHome<string,AnalysisRecord> home,
    ICanonicalCreatableHome<string,AnalysisRecord> createHome,
    ICanonicalDeletableHome<string,AnalysisRecord> deleteHome)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static string Key(AnalysisRecord record) => JsonSerializer.Serialize(record.CreatedAt, JsonOptions).Trim('"');

    public async ValueTask SaveAsync(AnalysisRecord record)
    {
        var id=Key(record);
        if(await home.LocateAsync(id) is null)
        {
            var created=await createHome.CreateAsync(record);
            if(!created.Success)
            {
                if(!created.ConflictDetected)throw new IOException($"Could not save analysis record '{id}'.");
                await UpdateExistingAsync(id,record);
            }
        }
        else
        {
            await UpdateExistingAsync(id,record);
        }

        var all=await catalog.ReadAllPagesAsync();
        var keep=all.OrderByDescending(x=>x.CreatedAt).Take(100).Select(Key).ToHashSet(StringComparer.Ordinal);
        foreach(var removed in all.Where(x=>!keep.Contains(Key(x))))
        {
            var removedId=Key(removed);
            var deleteLease=await home.CheckoutAsync(removedId,"Resume analysis history retention");
            var version=deleteLease.CheckoutVersionToken;
            try { await home.ReleaseWithoutChangesAsync(deleteLease); }
            finally { if(!deleteLease.IsReleased) await home.ReleaseWithoutChangesAsync(deleteLease); }
            await deleteHome.DeleteAsync(removedId,version);
        }
    }

    private async Task UpdateExistingAsync(string id,AnalysisRecord record)
    {
        var lease=await home.CheckoutAsync(id,"Resume analysis history");
        try
        {
            CopyInto(record,lease.WorkingCopy);
            var returned=await home.ReturnAsync(lease,lease.WorkingCopy);
            if(!returned.Success)throw new CanonicalConflictException(id);
        }
        finally
        {
            if(!lease.IsReleased)await home.ReleaseWithoutChangesAsync(lease);
        }
    }

    public async ValueTask<AnalysisRecord[]> GetAllAsync() =>
        (await catalog.ReadAllPagesAsync()).OrderByDescending(x=>x.CreatedAt).ToArray();

    private static void CopyInto(AnalysisRecord source,AnalysisRecord target)
    {
        var copy=JsonSerializer.Deserialize<AnalysisRecord>(JsonSerializer.Serialize(source,JsonOptions),JsonOptions)
            ?? throw new InvalidDataException("The analysis record could not be copied into its checkout lease.");
        foreach(var property in typeof(AnalysisRecord).GetProperties(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance))
            if(property.CanRead&&property.CanWrite)property.SetValue(target,property.GetValue(copy));
    }
}
