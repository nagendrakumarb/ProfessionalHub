using Microsoft.JSInterop;

namespace ProfessionalHub.Services;

/// <summary>
/// Browser-side exam library. Exam files and attempt summaries are stored in IndexedDB,
/// so they remain on the candidate's device and are available on the next visit.
/// </summary>
public sealed class BrowserExamStore(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    /// <summary>Stable, non-reversible id for a signed-in account (same value used to scope the candidate profile).</summary>
    public static string OwnerIdFor(string? subject) => string.IsNullOrWhiteSpace(subject)
        ? "local"
        : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(subject)));

    private async ValueTask<IJSObjectReference> GetModuleAsync()
    {
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./js/openexam-storage.js");
        return _module;
    }

    public async Task<List<StoredExam>> GetExamsAsync() =>
        await (await GetModuleAsync()).InvokeAsync<List<StoredExam>>("getExams");

    public async Task SaveExamAsync(StoredExam exam) =>
        await (await GetModuleAsync()).InvokeVoidAsync("saveExam", exam);

    public async Task RemoveExamAsync(string id) =>
        await (await GetModuleAsync()).InvokeVoidAsync("removeExam", id);

    public async Task<List<StoredAttempt>> GetAttemptsAsync() =>
        await (await GetModuleAsync()).InvokeAsync<List<StoredAttempt>>("getAttempts");

    public async Task SaveAttemptAsync(StoredAttempt attempt) =>
        await (await GetModuleAsync()).InvokeVoidAsync("saveAttempt", attempt);

    public async Task<List<StoredCertificate>> GetCertificatesAsync() =>
        await (await GetModuleAsync()).InvokeAsync<List<StoredCertificate>>("getCertificates");

    public async Task SaveCertificateAsync(StoredCertificate certificate) =>
        await (await GetModuleAsync()).InvokeVoidAsync("saveCertificate", certificate);

    public async Task PrintCertificateAsync(StoredCertificate certificate) =>
        await (await GetModuleAsync()).InvokeVoidAsync("printCertificate", certificate);

    public async Task PrepareResultEmailAsync(object result, string recipient, string password) =>
        await (await GetModuleAsync()).InvokeVoidAsync("prepareResultEmail", result, recipient, password);

    public async Task<StorageStatus> GetStorageStatusAsync() =>
        await (await GetModuleAsync()).InvokeAsync<StorageStatus>("getStorageStatus");

    public async Task ClearAttemptsAsync() =>
        await (await GetModuleAsync()).InvokeVoidAsync("clearAttempts");

    /// <summary>Downloads a password-encrypted portable candidate profile (.phprofile).</summary>
    public async Task ExportProfileAsync(string password) =>
        await (await GetModuleAsync()).InvokeVoidAsync("exportProfile", password);

    /// <summary>Validates and merges a portable candidate profile into this browser's local library.</summary>
    public async Task<ProfileImportSummary> ImportProfileAsync(string encryptedProfile, string password) =>
        await (await GetModuleAsync()).InvokeAsync<ProfileImportSummary>("importProfile", encryptedProfile, password);

    public async Task<string?> GetSettingAsync(string key) =>
        await (await GetModuleAsync()).InvokeAsync<string?>("getSetting", key);

    public async Task SaveSettingAsync(string key, string value) =>
        await (await GetModuleAsync()).InvokeVoidAsync("saveSetting", key, value);

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            try { await _module.DisposeAsync(); }
            catch (JSDisconnectedException) { }
        }
    }
}

public sealed class StoredExam
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string FileName { get; set; } = "exam.oef";
    public string DataBase64 { get; set; } = string.Empty;
    public string AddedUtc { get; set; } = DateTimeOffset.UtcNow.ToString("O");
}

public sealed class StoredAttempt
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>Hash of the signed-in account that took the exam; empty for records saved by older builds.</summary>
    public string OwnerId { get; set; } = string.Empty;
    public string ExamId { get; set; } = string.Empty;
    public string ExamTitle { get; set; } = string.Empty;
    public string CandidateName { get; set; } = string.Empty;
    public string CompletedUtc { get; set; } = DateTimeOffset.UtcNow.ToString("O");
    public int Total { get; set; }
    public int Correct { get; set; }
    public double Percent { get; set; }
    public int ScaledScore { get; set; }
    public bool Passed { get; set; }
    public double TimeUsedSeconds { get; set; }
}

public sealed class ProfileImportSummary
{
    public int ExamsImported { get; set; }
    public int AttemptsImported { get; set; }
    public int CertificatesImported { get; set; }
    public string CreatedUtc { get; set; } = string.Empty;
}

public sealed class StoredCertificate
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string OwnerId { get; set; } = string.Empty;
    public string CertificateNumber { get; set; } = string.Empty;
    public string ExamId { get; set; } = string.Empty;
    public string ExamTitle { get; set; } = string.Empty;
    public string CandidateName { get; set; } = string.Empty;
    public string CandidateEmail { get; set; } = string.Empty;
    public string CandidatePhone { get; set; } = string.Empty;
    public string CandidateAddress { get; set; } = string.Empty;
    public string CompletedUtc { get; set; } = DateTimeOffset.UtcNow.ToString("O");
    public double Percent { get; set; }
    public string PhotoDataUrl { get; set; } = string.Empty;
}

public sealed class StorageStatus
{
    public bool Persisted { get; set; }
    public double Usage { get; set; }
    public double Quota { get; set; }
}
