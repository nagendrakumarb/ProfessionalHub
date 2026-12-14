using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenExamSuite.Creator.Services;

/// <summary>
/// Stores a private, local-only audit trail of Creator deployment actions.
/// Credentials and request payloads are never written to this history.
/// </summary>
public sealed class DeploymentHistoryStore
{
    private const int MaximumEntries = 100;
    private static readonly object Gate = new();
    private static readonly Regex CredentialPattern = new(
        @"(?i)(?<label>token|authorization|password|secret|pat)\s*[:=]\s*(?:bearer\s+)?[^\s,;]+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex BearerPattern = new(
        @"(?i)\bbearer\s+[A-Za-z0-9._~+/_-]+=*",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private readonly string _file;

    public DeploymentHistoryStore(string? filePath = null)
    {
        _file = string.IsNullOrWhiteSpace(filePath)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "OpenExamSuite", "deployment-history.json")
            : filePath;
    }

    public IReadOnlyList<DeploymentHistoryEntry> Load()
    {
        lock (Gate)
        {
            try
            {
                if (!File.Exists(_file)) return Array.Empty<DeploymentHistoryEntry>();
                return JsonSerializer.Deserialize<List<DeploymentHistoryEntry>>(File.ReadAllText(_file))
                    ?.OrderByDescending(entry => entry.OccurredUtc)
                    .Take(MaximumEntries)
                    .ToArray() ?? Array.Empty<DeploymentHistoryEntry>();
            }
            catch
            {
                // A damaged local history must never prevent Creator from opening.
                return Array.Empty<DeploymentHistoryEntry>();
            }
        }
    }

    public void Record(DeploymentSettings settings, string action, bool success, string message, string? url = null, bool partial = false)
    {
        lock (Gate)
        {
            var entries = Load().ToList();
            entries.Insert(0, new DeploymentHistoryEntry(
                Guid.NewGuid().ToString("N"),
                DateTimeOffset.UtcNow,
                string.Equals(settings.DeploymentProvider, "AzureDevOps", StringComparison.OrdinalIgnoreCase)
                    ? "Azure DevOps" : "GitHub",
                GetTarget(settings),
                settings.Branch?.Trim() ?? string.Empty,
                action,
                success,
                Sanitize(message),
                SanitizeUrl(url),
                partial));
            var directory = Path.GetDirectoryName(_file);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);
            File.WriteAllText(_file, JsonSerializer.Serialize(
                entries.Take(MaximumEntries), new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    private static string GetTarget(DeploymentSettings settings) =>
        string.Equals(settings.DeploymentProvider, "AzureDevOps", StringComparison.OrdinalIgnoreCase)
            ? string.Join("/", new[] { settings.AzureOrganization, settings.AzureProject, settings.AzureRepository }.Where(value => !string.IsNullOrWhiteSpace(value)))
            : string.Join("/", new[] { settings.Owner, settings.Repo }.Where(value => !string.IsNullOrWhiteSpace(value)));

    private static string Sanitize(string? value)
    {
        var text = value?.Trim() ?? string.Empty;
        text = CredentialPattern.Replace(text, match => $"{match.Groups["label"].Value}=[redacted]");
        text = BearerPattern.Replace(text, "Bearer [redacted]");
        return text.Length > 500 ? text[..500] : text;
    }

    private static string? SanitizeUrl(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            return null;
        return uri.GetLeftPart(UriPartial.Path);
    }
}

public sealed record DeploymentHistoryEntry(
    string Id,
    DateTimeOffset OccurredUtc,
    string Provider,
    string Target,
    string Branch,
    string Action,
    bool Success,
    string Message,
    string? Url,
    bool Partial = false)
{
    public override string ToString() =>
        $"{OccurredUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}  |  {(Partial ? "PARTIAL" : Success ? "SUCCESS" : "FAILED")}  |  {Provider}  |  {Action}  |  {Target} ({Branch})";
}
