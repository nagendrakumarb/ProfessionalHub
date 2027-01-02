using Microsoft.JSInterop;
using ProfessionalHub.Models;

namespace ProfessionalHub.Services;

public sealed class UserSettingsBackupService(
    IJSRuntime js,
    ModuleRecordRepository records,
    SecureConfigStore secureConfig,
    JobApplicationStore jobApplications) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    private async ValueTask<IJSObjectReference> GetModuleAsync()
    {
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./js/user-settings-backup.js");
        return _module;
    }

    public async Task<SettingsBackupSummary> ExportAsync(string password)
    {
        var state = await jobApplications.GetStateAsync();
        if (!state.Configured || !state.PermissionGranted)
            throw new InvalidOperationException("Connect and authorize the selected Data Source before creating a backup.");

        var payload = new SettingsBackupPayload
        {
            SearchOptions = await records.GetAsync<JobSearchOptions>("Career", "JobSearchSettings", "current"),
            ResumePreferences = await records.GetAsync<ResumeBackupPreferences>("Career", "ResumePreferences", "current"),
            JobCacheSettings = await records.GetAsync<JobSearchCacheSettings>("Career", "JobCacheSettings", "current"),
            ProviderConfiguration = await secureConfig.ReadAsync(SecureConfigStore.ProviderFile),
            AppliedJobs = await jobApplications.ExportPortableAsync()
        };
        return await (await GetModuleAsync()).InvokeAsync<SettingsBackupSummary>("exportBackup", password, payload);
    }

    public async Task<SettingsBackupSummary> ImportAsync(string encryptedText, string password)
    {
        var payload = await (await GetModuleAsync()).InvokeAsync<SettingsBackupPayload>("importBackup", encryptedText, password);
        var state = await jobApplications.GetStateAsync();
        payload.AppliedJobs ??= new PortableAppliedJobs();
        var hasData = payload.SearchOptions is not null || payload.ResumePreferences is not null || payload.JobCacheSettings is not null
            || !string.IsNullOrWhiteSpace(payload.ProviderConfiguration)
            || payload.AppliedJobs.Records.Count > 0 || payload.AppliedJobs.Documents.Count > 0;
        if (hasData && (!state.Configured || !state.PermissionGranted))
            throw new InvalidOperationException("Map and authorize the destination Data Source before restoring settings.");

        if (payload.SearchOptions is not null)
        {
            var saved = await records.UpsertAsync("Career", "JobSearchSettings", "current",
                payload.SearchOptions, _ => "current", "Settings backup import");
            if (!saved.IsSuccess) throw new IOException(saved.Error ?? "Could not restore search preferences.");
        }
        if (payload.ResumePreferences is not null)
        {
            var saved = await records.UpsertAsync("Career", "ResumePreferences", "current",
                payload.ResumePreferences, _ => "current", "Settings backup import");
            if (!saved.IsSuccess) throw new IOException(saved.Error ?? "Could not restore resume preferences.");
        }
        if (payload.JobCacheSettings is not null)
        {
            var saved = await records.UpsertAsync("Career", "JobCacheSettings", "current",
                payload.JobCacheSettings, _ => "current", "Settings backup import");
            if (!saved.IsSuccess) throw new IOException(saved.Error ?? "Could not restore job-cache settings.");
        }
        if (!string.IsNullOrWhiteSpace(payload.ProviderConfiguration)
            && !await secureConfig.WriteAsync(SecureConfigStore.ProviderFile, payload.ProviderConfiguration))
            throw new IOException("Could not restore provider settings.");

        var applied = await jobApplications.ImportPortableAsync(payload.AppliedJobs);
        return new SettingsBackupSummary
        {
            SearchOptionsImported = payload.SearchOptions is not null,
            SearchOptionsSavedToFolder = payload.SearchOptions is not null,
            ResumePreferencesImported = payload.ResumePreferences is not null,
            JobCacheSettingsImported = payload.JobCacheSettings is not null,
            ProviderSettingsImported = !string.IsNullOrWhiteSpace(payload.ProviderConfiguration),
            ApplicationsImported = applied.Saved + applied.Updated,
            ResumesImported = payload.AppliedJobs.Documents.Count,
            CreatedUtc = payload.CreatedUtc
        };
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            try { await _module.DisposeAsync(); }
            catch (JSDisconnectedException) { }
        }
    }
}

public sealed class SettingsBackupPayload
{
    public string CreatedUtc { get; set; } = "";
    public JobSearchOptions? SearchOptions { get; set; }
    public ResumeBackupPreferences? ResumePreferences { get; set; }
    public JobSearchCacheSettings? JobCacheSettings { get; set; }
    public string? ProviderConfiguration { get; set; }
    public PortableAppliedJobs AppliedJobs { get; set; } = new();
}

public sealed class SettingsBackupSummary
{
    public bool SearchOptionsIncluded { get; set; }
    public bool ResumePreferencesIncluded { get; set; }
    public bool JobCacheSettingsIncluded { get; set; }
    public bool ProviderSettingsIncluded { get; set; }
    public int ApplicationsIncluded { get; set; }
    public int ResumesIncluded { get; set; }
    public bool SearchOptionsImported { get; set; }
    public bool SearchOptionsSavedToFolder { get; set; }
    public bool ResumePreferencesImported { get; set; }
    public bool JobCacheSettingsImported { get; set; }
    public bool ProviderSettingsImported { get; set; }
    public int ApplicationsImported { get; set; }
    public int ResumesImported { get; set; }
    public string CreatedUtc { get; set; } = string.Empty;
}

public sealed record ResumeBackupPreferences(bool ShowCorrectionOptions, bool ShowJobMatchImprovements);
