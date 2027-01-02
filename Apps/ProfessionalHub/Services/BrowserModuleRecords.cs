using System.Text.Json.Serialization;

namespace ProfessionalHub.Services;

/// <summary>Persisted background work item owned by TaskCenter/Tasks.</summary>
public sealed class BrowserTaskRecord
{
    public string Id { get; set; } = "";
    public string RuntimeId { get; set; } = "";
    public string Kind { get; set; } = "Task";
    public string Module { get; set; } = "";
    public string Mode { get; set; } = "";
    public string Tolerance { get; set; } = "";
    public string SourceType { get; set; } = "";
    public string SourceFileName { get; set; } = "";
    public string DraftText { get; set; } = "";
    public string Title { get; set; } = "Background task";
    public string FileName { get; set; } = "";
    public string Destination { get; set; } = "income-expenses";
    public bool UseTemplate { get; set; }
    public string Status { get; set; } = "";
    public int Progress { get; set; }
    public string Message { get; set; } = "";
    public string StartedUtc { get; set; } = "";
    public string UpdatedUtc { get; set; } = "";
    public string ResultText { get; set; } = "";
}

/// <summary>One missed scheduled occurrence owned by Reminders/Missed.</summary>
public sealed class BrowserMissedReminderRecord
{
    public string OccurrenceId { get; set; } = "";
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string ScheduledLocal { get; set; } = "";
    public string MissedUtc { get; set; } = "";
    public int MissedCount { get; set; } = 1;
}

/// <summary>
/// Vault attachment payload and metadata. Ciphertext remains encrypted before
/// it crosses the persistence boundary; plaintext is never written by this type.
/// </summary>
public sealed class BrowserVaultMediaRecord
{
    public string Id { get; set; } = "";
    public string OwnerId { get; set; } = "";
    public string FileId { get; set; } = "";
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "application/octet-stream";
    public long Size { get; set; }
    public string Label { get; set; } = "";
    public string PersonId { get; set; } = "";
    public string BlobBase64 { get; set; } = "";
    public string Cipher { get; set; } = "";
    public string Iv { get; set; } = "";
    public string Salt { get; set; } = "";
    public bool Encrypted { get; set; }
}
