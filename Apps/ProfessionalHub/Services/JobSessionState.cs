using ProfessionalHub.Models;

namespace ProfessionalHub.Services;

/// <summary>
/// In-memory state shared by the Job Search screen and the Configuration page, so selections made in
/// the results list can be marked Applied / Completed from Configuration > Local Folder & Encrypted Storage.
/// Holds no secrets and is never persisted.
/// </summary>
public sealed class JobSessionState
{
    public IReadOnlyList<NormalizedJob> Results { get; set; } = [];
    public HashSet<string> SelectedFingerprints { get; } = new(StringComparer.OrdinalIgnoreCase);
    public byte[]? TailoredResume { get; set; }
    public string TailoredResumeFileName { get; set; } = "";
    /// <summary>Decrypted private-provider JSON, loaded from the mapped folder; kept in memory only.</summary>
    public string? ProviderConfigurationJson { get; set; }

    public IEnumerable<NormalizedJob> SelectedJobs =>
        Results.Where(job => SelectedFingerprints.Contains(JobApplicationStore.Fingerprint(job)));
}
