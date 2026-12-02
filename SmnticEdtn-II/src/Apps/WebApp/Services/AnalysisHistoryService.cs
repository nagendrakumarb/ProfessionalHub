using ProfessionalHub.Models;

namespace ProfessionalHub.Services;

public sealed class AnalysisHistoryService(SessionYamlStore json)
{
    public async ValueTask SaveAsync(AnalysisRecord record)
    {
        var records = await json.ReadAsync<List<AnalysisRecord>>("resume-analysis.yaml") ?? [];
        records.Insert(0, record);
        await json.WriteAsync("resume-analysis.yaml", records.Take(100).ToList());
    }

    public async ValueTask<AnalysisRecord[]> GetAllAsync() =>
        (await json.ReadAsync<List<AnalysisRecord>>("resume-analysis.yaml") ?? []).ToArray();
}
