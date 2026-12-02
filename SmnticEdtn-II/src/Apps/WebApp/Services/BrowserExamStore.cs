using Microsoft.JSInterop;

namespace ProfessionalHub.Services;

/// <summary>
/// Exam data is serialized to feature-specific YAML files in the session-authorized provider.
/// </summary>
public sealed class BrowserExamStore(SessionYamlStore json, Microsoft.JSInterop.IJSRuntime js)
{
    /// <summary>Stable, non-reversible id for a signed-in account (same value used to scope the candidate profile).</summary>
    public static string OwnerIdFor(string? subject) => string.IsNullOrWhiteSpace(subject)
        ? "local"
        : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(subject)));

    public async Task<List<StoredExam>> GetExamsAsync() => await json.ReadAsync<List<StoredExam>>("exam-library.yaml") ?? [];
    public async Task SaveExamAsync(StoredExam exam) { var items = await GetExamsAsync(); items.RemoveAll(x => x.Id == exam.Id); items.Add(exam); await json.WriteAsync("exam-library.yaml", items); }
    public async Task RemoveExamAsync(string id) { var items = await GetExamsAsync(); items.RemoveAll(x => x.Id == id); await json.WriteAsync("exam-library.yaml", items); }
    public Task<List<StoredAttempt>> GetAttemptsAsync() => ReadListAsync<StoredAttempt>("exam-attempts.yaml");
    public async Task SaveAttemptAsync(StoredAttempt attempt) { var items = await GetAttemptsAsync(); items.RemoveAll(x => x.Id == attempt.Id); items.Add(attempt); await json.WriteAsync("exam-attempts.yaml", items); }
    public Task<List<StoredCertificate>> GetCertificatesAsync() => ReadListAsync<StoredCertificate>("exam-certificates.yaml");
    public async Task SaveCertificateAsync(StoredCertificate certificate) { var items = await GetCertificatesAsync(); items.RemoveAll(x => x.Id == certificate.Id); items.Add(certificate); await json.WriteAsync("exam-certificates.yaml", items); }
    public async Task PrintCertificateAsync(StoredCertificate certificate) => await (await GetModuleAsync()).InvokeVoidAsync("printCertificate", certificate);
    public async Task PrepareResultEmailAsync(object result, string recipient, string password) => await (await GetModuleAsync()).InvokeVoidAsync("prepareResultEmail", result, recipient, password);
    public async Task<StorageStatus> GetStorageStatusAsync() { var status = await json.StatusAsync(); return new StorageStatus { Mapped = status.Mapped, PermissionGranted = status.PermissionGranted, FolderName = status.FolderName, Persisted = status.Mapped && status.PermissionGranted }; }
    public Task ClearAttemptsAsync() => json.WriteAsync("exam-attempts.yaml", new List<StoredAttempt>());
    public Task<List<StoredScheduledExam>> GetScheduledExamsAsync() => ReadListAsync<StoredScheduledExam>("scheduled-exams.yaml");
    public async Task SaveScheduledExamAsync(StoredScheduledExam scheduled)
    {
        var all = await GetScheduledExamsAsync(); all.RemoveAll(x => x.Id == scheduled.Id); all.Add(scheduled);
        await json.WriteAsync("scheduled-exams.yaml", all);
    }

    public async Task<string?> GetSettingAsync(string key)
    {
        var settings = await json.ReadAsync<Dictionary<string, string>>("candidate-profile.yaml");
        return settings?.GetValueOrDefault(key);
    }

    public async Task SaveSettingAsync(string key, string value)
    {
        var settings = await json.ReadAsync<Dictionary<string, string>>("candidate-profile.yaml") ?? new(StringComparer.Ordinal);
        settings[key] = value;
        await json.WriteAsync("candidate-profile.yaml", settings);
    }

    private async Task<List<T>> ReadListAsync<T>(string fileName) => await json.ReadAsync<List<T>>(fileName) ?? [];
    private IJSObjectReference? _module;
    private async ValueTask<IJSObjectReference> GetModuleAsync() => _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./js/openexam-storage.js");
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
    public string ExamCode { get; set; } = string.Empty;
    public int ExamVersion { get; set; }
    /// <summary>"Practice" or "Exam" for new records; "Unknown" for legacy records.</summary>
    public string AttemptMode { get; set; } = "Unknown";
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
    public string ExamCode { get; set; } = string.Empty;
    public int ExamVersion { get; set; }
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
    public bool Mapped { get; set; }
    public bool PermissionGranted { get; set; }
    public string FolderName { get; set; } = "";
    public double Usage { get; set; }
    public double Quota { get; set; }
}

public sealed class StoredScheduledExam
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string OwnerId { get; set; } = string.Empty;
    public string ExamId { get; set; } = string.Empty;
    public string ExamTitle { get; set; } = string.Empty;
    public string ExamCode { get; set; } = string.Empty;
    public string ScheduledUtc { get; set; } = string.Empty;
    public string Status { get; set; } = "Scheduled"; // Scheduled, Cancelled, NoShow, Started, Completed
    public int RescheduleCount { get; set; }
    public string CreatedUtc { get; set; } = DateTimeOffset.UtcNow.ToString("O");
    public string LastReminderUtc { get; set; } = string.Empty;
    public string? CancellationReason { get; set; }
    public int CancellationCutoffHours { get; set; } = 24;
    public int NoShowGraceMinutes { get; set; } = 15;
    public int ExamDurationMinutes { get; set; } = 120;
}
