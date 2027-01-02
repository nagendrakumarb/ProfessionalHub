using Microsoft.JSInterop;
using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>
/// Exam data is serialized to feature-specific YAML files in the session-authorized provider.
/// </summary>
public sealed class BrowserExamStore(
    SessionYamlStore json,
    ModuleRecordRepository records,
    Microsoft.JSInterop.IJSRuntime js)
{
    /// <summary>Stable, non-reversible id for a signed-in account (same value used to scope the candidate profile).</summary>
    public static string OwnerIdFor(string? subject) => string.IsNullOrWhiteSpace(subject)
        ? "local"
        : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(subject)));

    public Task<List<StoredExam>> GetExamsAsync() => ReadAllAsync<StoredExam>("Exams", "Library", x => x.Id);
    public Task<YamlCollectionPage<StoredExam>> GetExamsPageAsync(
        int offset = 0, int limit = 100, CancellationToken ct = default) =>
        ReadPageAsync<StoredExam>("Exams", "Library", x => x.Id, offset, limit, ct);
    public Task<StoredExam?> GetExamAsync(string id) => records.GetAsync<StoredExam>("Exams", "Library", id);
    public async Task SaveExamAsync(StoredExam exam)
    {
        var existing = await records.GetAsync<StoredExam>("Exams", "Library", exam.Id);
        if (existing is not null)
        {
            var snapshots = (existing.HistoricalVersions ?? [])
                .Concat(exam.HistoricalVersions ?? [])
                .Where(snapshot => !string.IsNullOrWhiteSpace(snapshot.ContentSha256))
                .GroupBy(snapshot => snapshot.ContentSha256, StringComparer.Ordinal)
                .Select(group => group.First())
                .ToList();
            exam.HistoricalVersions = snapshots;
        }
        await SaveEntityAsync("Exams", "Library", exam, exam.Id, x => x.Id, existing is not null);
    }
    public Task RemoveExamAsync(string id) => DeleteEntityAsync<StoredExam>("Exams", "Library", id);
    public Task<List<StoredAttempt>> GetAttemptsAsync() => ReadAllAsync<StoredAttempt>("Exams", "Attempts", x => x.Id);

    public async Task<List<StoredAttempt>> GetAttemptsForOwnerAsync(string ownerId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(ownerId)) return [];
        const int pageSize = 100;
        var owned = new List<StoredAttempt>();
        var offset = 0;
        while (true)
        {
            var page = await ReadPageAsync<StoredAttempt>("Exams", "Attempts", x => x.Id, offset, pageSize, ct);
            owned.AddRange(page.Items.Where(item => string.Equals(item.OwnerId, ownerId, StringComparison.Ordinal)
                && !string.Equals(item.Status, "ExposureLedger", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(item.Status, "InProgress", StringComparison.OrdinalIgnoreCase)));
            if (!page.HasMore || page.Items.Count == 0) break;
            offset += page.Items.Count;
        }
        return owned;
    }
    public Task<StoredAttempt?> GetAttemptAsync(string id) => records.GetAsync<StoredAttempt>("Exams", "Attempts", id);

    private static string ExposureLedgerId(string ownerId, string questionBankId)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{ownerId}:{questionBankId}"));
        return "exposure-" + Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public async Task<HashSet<string>> GetExposedQuestionIdsAsync(string ownerId, string questionBankId)
    {
        var ledger = await records.GetAsync<StoredAttempt>("Exams", "Attempts", ExposureLedgerId(ownerId, questionBankId));
        if (ledger is null || !string.Equals(ledger.OwnerId, ownerId, StringComparison.Ordinal))
            return new HashSet<string>(StringComparer.Ordinal);
        return (ledger.QuestionIds ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// Atomically reserves question identities for an owner and bank. The canonical checkout
    /// lease serializes claims across tabs/devices sharing the same data source.
    /// </summary>
    public async Task<bool> ClaimQuestionExposureAsync(string ownerId, string questionBankId, IReadOnlyCollection<string> questionIds)
    {
        if (string.IsNullOrWhiteSpace(ownerId) || string.IsNullOrWhiteSpace(questionBankId))
            throw new ArgumentException("An owner and question-bank identity are required.");
        var requested = questionIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray();
        if (requested.Length == 0) throw new ArgumentException("At least one question identity is required.", nameof(questionIds));

        var id = ExposureLedgerId(ownerId, questionBankId);
        var existing = await records.GetAsync<StoredAttempt>("Exams", "Attempts", id);
        if (existing is null)
        {
            var created = new StoredAttempt
            {
                Id = id, OwnerId = ownerId, ExamId = questionBankId,
                AttemptMode = "ExposureLedger", Status = "ExposureLedger",
                QuestionBankId = questionBankId, QuestionIds = requested.ToList(),
                StartedUtc = DateTimeOffset.UtcNow.ToString("O")
            };
            var result = await CreateRecordAsync("Exams", "Attempts", created, x => x.Id);
            if (result.IsSuccess) return true;
            if (result.Status != RecordSaveStatus.Conflict) throw new IOException("Could not create the question exposure ledger.");
        }

        var lease = await records.CheckoutAsync<StoredAttempt>("Exams", "Attempts", id, "Question exposure claim");
        try
        {
            var ledger = lease.WorkingCopy;
            if (!string.Equals(ledger.OwnerId, ownerId, StringComparison.Ordinal))
                throw new UnauthorizedAccessException("The question exposure ledger belongs to another owner.");
            ledger.QuestionIds ??= [];
            var known = ledger.QuestionIds.ToHashSet(StringComparer.Ordinal);
            if (requested.Any(known.Contains)) return false;
            ledger.QuestionIds.AddRange(requested);
            ledger.QuestionIds = ledger.QuestionIds.Distinct(StringComparer.Ordinal).ToList();
            var returned = await records.ReturnAsync("Exams", "Attempts", lease, ledger, x => x.Id);
            if (!returned.Success) throw new RecordConcurrencyConflictException(id);
            return true;
        }
        finally
        {
            if (!lease.IsReleased) await records.ReleaseWithoutChangesAsync(lease);
        }
    }
    public async Task SaveAttemptAsync(StoredAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        if (string.IsNullOrWhiteSpace(attempt.Id) || string.IsNullOrWhiteSpace(attempt.OwnerId))
            throw new ArgumentException("An attempt ID and owner are required.", nameof(attempt));

        // A new in-progress attempt has a fresh ID. Create it directly instead of
        // reading the shelf once to discover that it does not exist.
        if (string.Equals(attempt.Status, "InProgress", StringComparison.OrdinalIgnoreCase))
        {
            var created = await CreateRecordAsync("Exams", "Attempts", attempt, x => x.Id);
            if (created.IsSuccess) return;
            if (created.Status != RecordSaveStatus.Conflict)
                throw new IOException($"Could not create exam attempt '{attempt.Id}'.");
        }

        CheckoutLease<string, StoredAttempt> lease;
        try
        {
            // Checkout returns both the record and the write version in one storage read.
            lease = await records.CheckoutAsync<StoredAttempt>("Exams", "Attempts", attempt.Id, "Exam workspace");
        }
        catch (KeyNotFoundException)
        {
            var created = await CreateRecordAsync("Exams", "Attempts", attempt, x => x.Id);
            if (created.IsSuccess) return;
            if (created.Status != RecordSaveStatus.Conflict)
                throw new IOException($"Could not create exam attempt '{attempt.Id}'.");
            lease = await records.CheckoutAsync<StoredAttempt>("Exams", "Attempts", attempt.Id, "Exam workspace");
        }

        try
        {
            var existing = lease.WorkingCopy;
            if (!string.Equals(existing.OwnerId, attempt.OwnerId, StringComparison.Ordinal))
                throw new UnauthorizedAccessException("This exam record belongs to another owner.");

            // The first-start snapshot is historical. Completion may update result fields,
            // but cannot replace its bank version or question payload.
            if (!string.IsNullOrWhiteSpace(existing.PublishedExamSnapshotJson))
            {
                attempt.QuestionBankId = existing.QuestionBankId;
                attempt.QuestionBankVersion = existing.QuestionBankVersion;
                attempt.QuestionIds = (existing.QuestionIds ?? []).ToList();
                attempt.PublishedExamSnapshotJson = existing.PublishedExamSnapshotJson;
                attempt.StartedUtc = existing.StartedUtc;
            }

            CopyInto(attempt, lease.WorkingCopy);
            var returned = await records.ReturnAsync("Exams", "Attempts", lease, lease.WorkingCopy, x => x.Id);
            if (!returned.Success) throw new RecordConcurrencyConflictException(attempt.Id);
        }
        finally
        {
            if (!lease.IsReleased) await records.ReleaseWithoutChangesAsync(lease);
        }
    }
    public Task<List<StoredCertificate>> GetCertificatesAsync() => ReadAllAsync<StoredCertificate>("Exams", "Certificates", x => x.Id);

    public async Task<List<StoredCertificate>> GetCertificatesForOwnerAsync(string ownerId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(ownerId)) return [];
        const int pageSize = 100;
        var owned = new List<StoredCertificate>();
        var offset = 0;
        while (true)
        {
            var page = await ReadPageAsync<StoredCertificate>("Exams", "Certificates", x => x.Id, offset, pageSize, ct);
            owned.AddRange(page.Items.Where(item => string.Equals(item.OwnerId, ownerId, StringComparison.Ordinal)));
            if (!page.HasMore || page.Items.Count == 0) break;
            offset += page.Items.Count;
        }
        return owned;
    }
    public Task SaveCertificateAsync(StoredCertificate certificate) => SaveOwnedEntityAsync("Exams", "Certificates", certificate, certificate.Id, certificate.OwnerId, x => x.Id);
    public async Task RemoveCertificateAsync(string id, string ownerId)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
            throw new ArgumentException("An owner is required to remove a certificate.", nameof(ownerId));

        var certificate = await records.GetAsync<StoredCertificate>("Exams", "Certificates", id);
        if (certificate is null)
            return;
        if (!string.Equals(certificate.OwnerId, ownerId, StringComparison.Ordinal))
            throw new UnauthorizedAccessException("A certificate can only be removed by its owner.");

        await DeleteEntityAsync<StoredCertificate>("Exams", "Certificates", id);
    }
    public async Task PrintCertificateAsync(StoredCertificate certificate) => await (await GetModuleAsync()).InvokeVoidAsync("printCertificate", certificate);
    public async Task PrepareResultEmailAsync(object result, string recipient, string password) => await (await GetModuleAsync()).InvokeVoidAsync("prepareResultEmail", result, recipient, password);
    public async Task<StorageStatus> GetStorageStatusAsync() { var status = await json.StatusAsync(); return new StorageStatus { Mapped = status.Mapped, PermissionGranted = status.PermissionGranted, FolderName = status.FolderName, Persisted = status.Mapped && status.PermissionGranted }; }
    public async Task ClearAttemptsAsync(string ownerId)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
            throw new ArgumentException("An owner is required to clear candidate attempt history.", nameof(ownerId));

        const int pageSize = 100;
        var deletes = new List<RecordDeleteRequest>();
        var offset = 0;
        while (true)
        {
            var page = await ReadPageAsync<StoredAttempt>("Exams", "Attempts", x => x.Id, offset, pageSize);
            foreach (var attempt in page.Items.Where(attempt =>
                string.Equals(attempt.OwnerId, ownerId, StringComparison.Ordinal)
                && !string.Equals(attempt.Status, "ExposureLedger", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(attempt.Status, "InProgress", StringComparison.OrdinalIgnoreCase)))
            {
                if (string.IsNullOrWhiteSpace(attempt.Id)) continue;
                if (!page.Versions.TryGetValue(attempt.Id, out var version) || string.IsNullOrWhiteSpace(version))
                    throw new InvalidDataException($"Attempt '{attempt.Id}' has no current version token; reload before deleting history.");
                deletes.Add(new RecordDeleteRequest(attempt.Id, version));
            }
            if (!page.HasMore || page.Items.Count == 0) break;
            offset += page.Items.Count;
        }

        const int batchSize = 100;
        for (var index = 0; index < deletes.Count; index += batchSize)
        {
            var results = await records.DeleteBatchAsync("Exams", "Attempts", deletes.Skip(index).Take(batchSize).ToArray());
            var failed = results.Where(result => !result.IsSuccess).ToArray();
            if (failed.Length > 0)
                throw new IOException($"Could not clear {failed.Length} exam attempt record(s): {string.Join("; ", failed.Select(x => $"{x.RecordId}: {x.Error ?? x.Status.ToString()}"))}");
        }
    }
    public Task<List<StoredScheduledExam>> GetScheduledExamsAsync() => ReadAllAsync<StoredScheduledExam>("Exams", "Scheduled", x => x.Id);

    public async Task<List<StoredScheduledExam>> GetScheduledExamsForOwnerAsync(string ownerId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(ownerId)) return [];
        const int pageSize = 100;
        var owned = new List<StoredScheduledExam>();
        var offset = 0;
        while (true)
        {
            var page = await ReadPageAsync<StoredScheduledExam>("Exams", "Scheduled", x => x.Id, offset, pageSize, ct);
            owned.AddRange(page.Items.Where(item => string.Equals(item.OwnerId, ownerId, StringComparison.Ordinal)));
            if (!page.HasMore || page.Items.Count == 0) break;
            offset += page.Items.Count;
        }
        return owned;
    }
    public Task SaveScheduledExamAsync(StoredScheduledExam scheduled) => SaveOwnedEntityAsync("Exams", "Scheduled", scheduled, scheduled.Id, scheduled.OwnerId, x => x.Id);
    public async Task RemoveScheduledExamAsync(string id, string ownerId)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
            throw new ArgumentException("An owner is required to remove a scheduled exam.", nameof(ownerId));

        var scheduled = await records.GetAsync<StoredScheduledExam>("Exams", "Scheduled", id);
        if (scheduled is null)
            return;
        if (!string.Equals(scheduled.OwnerId, ownerId, StringComparison.Ordinal))
            throw new UnauthorizedAccessException("A scheduled exam can only be removed by its owner.");

        await DeleteEntityAsync<StoredScheduledExam>("Exams", "Scheduled", id);
    }

    public async Task<string?> GetSettingAsync(string key)
    {
        var settings = await records.GetAsync<Dictionary<string, string>>("Career", "Profile", "current");
        return settings?.GetValueOrDefault(key);
    }

    public async Task<Dictionary<string, string>> GetSettingsAsync(params string[] keys)
    {
        var requested = keys.Where(key => !string.IsNullOrWhiteSpace(key))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (requested.Length == 0) return new Dictionary<string, string>(StringComparer.Ordinal);

        var stored = await records.GetAsync<Dictionary<string, string>>("Career", "Profile", "current");
        if (stored is null) return new Dictionary<string, string>(StringComparer.Ordinal);

        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var key in requested)
            if (stored.TryGetValue(key, out var value)) result[key] = value;
        return result;
    }

    public async Task SaveSettingAsync(string key, string value)
    {
        await SaveSettingsAsync(new Dictionary<string, string>(StringComparer.Ordinal) { [key] = value });
    }

    /// <summary>Reads the local, transient recovery draft without rewriting candidate-profile.yaml.</summary>
    public ValueTask<string?> GetAttemptDraftAsync(string ownerId) =>
        js.InvokeAsync<string?>("professionalHub.sessionFolder.getAttemptDraft", ownerId);

    /// <summary>Saves compact recovery state in IndexedDB; canonical profile and exam records remain untouched.</summary>
    public ValueTask SaveAttemptDraftAsync(string ownerId, string json) =>
        js.InvokeVoidAsync("professionalHub.sessionFolder.saveAttemptDraft", ownerId, json);

    /// <summary>Saves only changing interaction state; immutable question content is not reserialized.</summary>
    public ValueTask SaveAttemptDraftStateAsync(string ownerId, string json) =>
        js.InvokeVoidAsync("professionalHub.sessionFolder.saveAttemptDraftState", ownerId, json);

    /// <summary>Deletes only the transient recovery draft for this candidate.</summary>
    public ValueTask DeleteAttemptDraftAsync(string ownerId) =>
        js.InvokeVoidAsync("professionalHub.sessionFolder.deleteAttemptDraft", ownerId);

    public ValueTask<bool> HasAttemptDraftMigrationAsync(string ownerId) =>
        js.InvokeAsync<bool>("professionalHub.sessionFolder.hasAttemptDraftMigration", ownerId);

    public ValueTask MarkAttemptDraftMigrationCompleteAsync(string ownerId) =>
        js.InvokeVoidAsync("professionalHub.sessionFolder.markAttemptDraftMigrationComplete", ownerId);


    /// <summary>Applies a group of candidate-setting changes in one canonical read/write operation.</summary>
    public async Task SaveSettingsAsync(IReadOnlyDictionary<string, string> updates)
    {
        ArgumentNullException.ThrowIfNull(updates);
        if (updates.Count == 0) return;
        var stored = await records.GetAsync<Dictionary<string, string>>("Career", "Profile", "current")
            ?? new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in updates) stored[pair.Key] = pair.Value;
        var result = await records.UpsertAsync("Career", "Profile", "current", stored,
            _ => "current", "Candidate profile settings");
        if (!result.IsSuccess)
            throw new IOException(result.Error ?? "Candidate profile settings could not be saved.");
    }

    private async Task<List<T>> ReadAllAsync<T>(string module, string entity, Func<T, string> idSelector)
    {
        var all = new List<T>();
        var offset = 0;
        while (true)
        {
            var page = await ReadPageAsync<T>(module, entity, idSelector, offset, 100);
            all.AddRange(page.Items);
            if (!page.HasMore || page.Items.Count == 0) return all;
            offset += page.Items.Count;
        }
    }

    private Task<YamlCollectionPage<T>> ReadPageAsync<T>(
        string module, string entity, Func<T, string> idSelector,
        int offset, int limit, CancellationToken ct = default) =>
        records.ListPageAsync<T>(ModuleCollectionRegistry.GetRequiredFeatureFile(module, entity),
            module, entity, idSelector, offset, limit, ct: ct);

    private Task<RecordSaveResult> CreateRecordAsync<T>(
        string module, string entity, T item, Func<T, string> idSelector) where T : class =>
        records.CreateAsync(module, entity, item, idSelector);

    private async Task SaveOwnedEntityAsync<T>(
        string module, string entity, T item, string id, string ownerId, Func<T, string> idSelector)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(ownerId))
            throw new ArgumentException("An owner is required to save this exam record.", nameof(ownerId));
        var existing = await records.GetAsync<T>(module, entity, id);
        if (existing is not null)
        {
            var ownerProperty = typeof(T).GetProperty("OwnerId");
            var existingOwner = ownerProperty?.GetValue(existing) as string;
            if (!string.Equals(existingOwner, ownerId, StringComparison.Ordinal))
                throw new UnauthorizedAccessException("This exam record belongs to another owner.");
        }
        await SaveEntityAsync(module, entity, item, id, idSelector, existing is not null);
    }

    private async Task SaveEntityAsync<T>(
        string module, string entity, T item, string id, Func<T, string> idSelector, bool alreadyExists)
        where T : class
    {
        if (!alreadyExists)
        {
            var created = await records.CreateAsync(module, entity, item, idSelector);
            if (created.IsSuccess) return;
            if (created.Status != RecordSaveStatus.Conflict)
                throw new IOException(created.Error ?? $"Could not create exam record '{id}'.");
        }
        var lease = await records.CheckoutAsync<T>(module, entity, id, "Exam workspace");
        try
        {
            CopyInto(item, lease.WorkingCopy);
            var returned = await records.ReturnAsync(module, entity, lease, lease.WorkingCopy, idSelector);
            if (!returned.Success) throw new RecordConcurrencyConflictException(id);
        }
        finally
        {
            if (!lease.IsReleased) await records.ReleaseWithoutChangesAsync(lease);
        }
    }

    private async Task DeleteEntityAsync<T>(string module, string entity, string id) where T : class
    {
        var lease = await records.CheckoutAsync<T>(module, entity, id, "Exam workspace delete");
        var version = lease.CheckoutVersionToken;
        await records.ReleaseWithoutChangesAsync(lease);
        var deleted = await records.DeleteAsync(module, entity, id, version);
        if (!deleted.IsSuccess)
            throw new IOException(deleted.Error ?? $"Could not delete exam record '{id}'.");
    }

    private static void CopyInto<T>(T source,T target) where T:class
    {
        var copy=System.Text.Json.JsonSerializer.Deserialize<T>(System.Text.Json.JsonSerializer.Serialize(source))
            ?? throw new InvalidDataException("The exam record could not be copied into its checkout lease.");
        foreach(var property in typeof(T).GetProperties(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance))
            if(property.CanRead&&property.CanWrite)property.SetValue(target,property.GetValue(copy));
    }
    private IJSObjectReference? _module;
    private async ValueTask<IJSObjectReference> GetModuleAsync() => _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./js/openexam-storage.js");
}

public sealed class StoredExam : ICanonicalEntity<string>
{
    public string ModuleName => "Exams";
    public string EntityFolder => "Library";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string FileName { get; set; } = "exam.oef";
    public string DataBase64 { get; set; } = string.Empty;
    /// <summary>Content identity for published static OEF assets; payload remains in wwwroot.</summary>
    public string ContentSha256 { get; set; } = string.Empty;
    public string AddedUtc { get; set; } = DateTimeOffset.UtcNow.ToString("O");
    /// <summary>Append-only OEF versions observed during publication synchronization.</summary>
    public List<StoredExamVersionSnapshot> HistoricalVersions { get; set; } = [];
}

public sealed class StoredExamVersionSnapshot
{
    public string FileName { get; set; } = string.Empty;
    public int ExamVersion { get; set; }
    public string QuestionBankId { get; set; } = string.Empty;
    public int QuestionBankVersion { get; set; }
    public string DataBase64 { get; set; } = string.Empty;
    public string CapturedUtc { get; set; } = DateTimeOffset.UtcNow.ToString("O");
    public string ContentSha256 { get; set; } = string.Empty;
}

public sealed class StoredAttempt : ICanonicalEntity<string>
{
    public string ModuleName => "Exams";
    public string EntityFolder => "Attempts";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>Hash of the signed-in account that took the exam; local-only when no account is signed in.</summary>
    public string OwnerId { get; set; } = "local";
    public string ExamId { get; set; } = string.Empty;
    public string ExamTitle { get; set; } = string.Empty;
    public string ExamCode { get; set; } = string.Empty;
    public int ExamVersion { get; set; }
    public string QuestionBankId { get; set; } = string.Empty;
    public int QuestionBankVersion { get; set; }
    /// <summary>Stable question identities actually exposed in this attempt.</summary>
    public List<string> QuestionIds { get; set; } = [];
    /// <summary>Full immutable OEF exam/bank snapshot captured when the attempt starts.</summary>
    public string PublishedExamSnapshotJson { get; set; } = string.Empty;
    public string Status { get; set; } = "Completed";
    public string StartedUtc { get; set; } = string.Empty;
    /// <summary>"Practice", "Exam", or the internal "ExposureLedger" record.</summary>
    public string AttemptMode { get; set; } = "Practice";
    public string CandidateName { get; set; } = string.Empty;
    public string CompletedUtc { get; set; } = DateTimeOffset.UtcNow.ToString("O");
    public int Total { get; set; }
    public int Correct { get; set; }
    public double Percent { get; set; }
    public int ScaledScore { get; set; }
    public double EarnedMarks { get; set; }
    public double MaximumMarks { get; set; }
    public double PassMarkPercent { get; set; }
    public double NegativeMarksDeducted { get; set; }
    public bool Passed { get; set; }
    public double TimeUsedSeconds { get; set; }
    /// <summary>Section-level score breakdown captured at submission for later candidate review.</summary>
    public List<StoredAttemptSectionScore> Sections { get; set; } = [];
}

public sealed class StoredAttemptSectionScore
{
    public string Title { get; set; } = string.Empty;
    public int Total { get; set; }
    public int Correct { get; set; }
    public double EarnedMarks { get; set; }
    public double MaximumMarks { get; set; }
    public double NegativeMarksDeducted { get; set; }
    public double Percent => MaximumMarks > 0 ? Math.Clamp(EarnedMarks / MaximumMarks * 100d, 0d, 100d) : 0d;
}

public sealed class ProfileImportSummary
{
    public int ExamsImported { get; set; }
    public int AttemptsImported { get; set; }
    public int CertificatesImported { get; set; }
    public string CreatedUtc { get; set; } = string.Empty;
}

public sealed class StoredCertificate : ICanonicalEntity<string>
{
    public string ModuleName => "Exams";
    public string EntityFolder => "Certificates";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string OwnerId { get; set; } = "local";
    public string CertificateNumber { get; set; } = string.Empty;
    /// <summary>Links this award to the saved, passed non-practice examination attempt.</summary>
    public string AttemptId { get; set; } = string.Empty;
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
    public double EarnedMarks { get; set; }
    public double MaximumMarks { get; set; }
    public double PassMarkPercent { get; set; }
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

public sealed class StoredScheduledExam : ICanonicalEntity<string>
{
    public string ModuleName => "Exams";
    public string EntityFolder => "Scheduled";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string OwnerId { get; set; } = "local";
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
