using System.Text.Json;
using ProfessionalHub.Models;

namespace ProfessionalHub.Services;

public sealed class AnalysisHistoryService(ModuleRecordRepository records)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static string Key(AnalysisRecord record) => record.Id;

    public async ValueTask SaveAsync(AnalysisRecord record)
    {
        var id = Key(record);
        if (await records.GetAsync<AnalysisRecord>("Career", "ResumeAnalysis", id) is null)
        {
            var created = await records.CreateAsync("Career", "ResumeAnalysis", record, Key);
            if (!created.IsSuccess && created.Status != RecordSaveStatus.Conflict)
                throw new IOException(created.Error ?? $"Could not save analysis record '{id}'.");
            if (created.Status == RecordSaveStatus.Conflict) await UpdateExistingAsync(id, record);
        }
        else await UpdateExistingAsync(id, record);

        var all = await ReadAllWithVersionsAsync();
        var keep = all.OrderByDescending(x => x.Record.CreatedAt).Take(100)
            .Select(x => Key(x.Record)).ToHashSet(StringComparer.Ordinal);
        foreach (var removed in all.Where(x => !keep.Contains(Key(x.Record))))
        {
            var removedId = Key(removed.Record);
            var deleted = await records.DeleteAsync("Career", "ResumeAnalysis", removedId, removed.Version);
            if (!deleted.IsSuccess) throw new IOException(deleted.Error ?? $"Could not delete analysis record '{removedId}'.");
        }
    }

    private async Task UpdateExistingAsync(string id, AnalysisRecord record)
    {
        var lease = await records.CheckoutAsync<AnalysisRecord>("Career", "ResumeAnalysis", id, "Resume analysis history");
        try
        {
            CopyInto(record, lease.WorkingCopy);
            var returned = await records.ReturnAsync("Career", "ResumeAnalysis", lease, lease.WorkingCopy, Key);
            if (!returned.Success) throw new RecordConcurrencyConflictException(id);
        }
        finally { if (!lease.IsReleased) await records.ReleaseWithoutChangesAsync(lease); }
    }

    public async ValueTask<AnalysisRecord[]> GetAllAsync() =>
        (await ReadAllWithVersionsAsync()).Select(x => x.Record).OrderByDescending(x => x.CreatedAt).ToArray();

    private async Task<List<(AnalysisRecord Record, string Version)>> ReadAllWithVersionsAsync()
    {
        var all = new List<(AnalysisRecord, string)>();
        var offset = 0;
        while (true)
        {
            var page = await records.ListPageAsync<AnalysisRecord>("resume-analysis.yaml", "Career", "ResumeAnalysis", Key, offset, 100);
            foreach (var record in page.Items)
            {
                if (!page.Versions.TryGetValue(Key(record), out var version) || string.IsNullOrWhiteSpace(version))
                    throw new InvalidDataException($"Analysis record '{Key(record)}' has no current version token.");
                all.Add((record, version));
            }
            if (!page.HasMore || page.Items.Count == 0) return all;
            offset += page.Items.Count;
        }
    }

    private static void CopyInto(AnalysisRecord source, AnalysisRecord target)
    {
        var copy = JsonSerializer.Deserialize<AnalysisRecord>(JsonSerializer.Serialize(source, JsonOptions), JsonOptions)
            ?? throw new InvalidDataException("The analysis record could not be copied into its checkout lease.");
        foreach (var property in typeof(AnalysisRecord).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            if (property.CanRead && property.CanWrite) property.SetValue(target, property.GetValue(copy));
    }
}
