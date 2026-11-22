using Microsoft.JSInterop;

namespace ProfessionalHub.Services;

public sealed class UserSettingsBackupService(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    private async ValueTask<IJSObjectReference> GetModuleAsync()
    {
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./js/user-settings-backup.js");
        return _module;
    }

    public async Task<SettingsBackupSummary> ExportAsync(
        string password, string searchOptionsKey, string resumePreferencesKey) =>
        await (await GetModuleAsync()).InvokeAsync<SettingsBackupSummary>(
            "exportBackup", password, searchOptionsKey, resumePreferencesKey);

    public async Task<SettingsBackupSummary> ImportAsync(
        string encryptedText, string password, string searchOptionsKey, string resumePreferencesKey) =>
        await (await GetModuleAsync()).InvokeAsync<SettingsBackupSummary>(
            "importBackup", encryptedText, password, searchOptionsKey, resumePreferencesKey);

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            try { await _module.DisposeAsync(); }
            catch (JSDisconnectedException) { }
        }
    }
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
