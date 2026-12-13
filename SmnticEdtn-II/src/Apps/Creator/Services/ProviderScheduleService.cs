using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenExamSuite.Creator.Services;

/// <summary>
/// A private publication instruction. Provider snapshots are kept in the private source repository
/// until their effective time; they are never written to the public catalogue while pending.
/// </summary>
public sealed class ProviderPublicationSchedule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ProviderId { get; set; } = "";
    public string Action { get; set; } = "Publish";
    public DateTimeOffset EffectiveAtUtc { get; set; }
    public string TimeZoneId { get; set; } = "UTC";
    public string Status { get; set; } = "Pending";
    public ProviderProfile? Provider { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ProcessedAtUtc { get; set; }
    public string? LastError { get; set; }
}

public sealed class ProviderScheduleQueue
{
    public int SchemaVersion { get; set; } = 1;
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<ProviderPublicationSchedule> Schedules { get; set; } = [];
}

/// <summary>
/// Stores provider schedules only in the private ProfessionalHub source repository.
/// The scheduled GitHub Actions worker later publishes due changes to the public Publisher repository.
/// </summary>
public sealed class ProviderScheduleService
{
    private const string QueueOwner = "nagendrakumarb";
    private const string QueueRepository = "ProfessionalHub";
    private const string QueueBranch = "completion/professionalhub-final";
    private const string QueuePath = ".provider-schedules/queue.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _http;

    public ProviderScheduleService(HttpClient? http = null) => _http = http ?? new HttpClient();

    public async Task<IReadOnlyList<ProviderPublicationSchedule>> ListAsync(
        GitHubPublishSettings settings, CancellationToken cancellationToken = default)
    {
        var (queue, _) = await ReadQueueAsync(settings, cancellationToken);
        return queue.Schedules
            .OrderBy(x => x.EffectiveAtUtc)
            .ThenBy(x => x.CreatedAtUtc)
            .ToList();
    }

    public async Task<GitHubPublishResult> SchedulePublishAsync(
        GitHubPublishSettings settings, ProviderProfile provider, DateTimeOffset effectiveAt,
        string timeZoneId, CancellationToken cancellationToken = default)
    {
        if (provider is null || string.IsNullOrWhiteSpace(provider.Id) ||
            string.IsNullOrWhiteSpace(provider.Name) || string.IsNullOrWhiteSpace(provider.Type))
            return new(false, "Complete the provider profile before scheduling publication.");
        if (!provider.Enabled || !provider.Published)
            return new(false, "Enable and mark the provider as published before scheduling publication.");
        return await AddAsync(settings, new ProviderPublicationSchedule
        {
            ProviderId = provider.Id,
            Action = "Publish",
            EffectiveAtUtc = effectiveAt.ToUniversalTime(),
            TimeZoneId = string.IsNullOrWhiteSpace(timeZoneId) ? "UTC" : timeZoneId,
            Provider = provider
        }, cancellationToken);
    }

    public Task<GitHubPublishResult> ScheduleUnpublishAsync(
        GitHubPublishSettings settings, string providerId, DateTimeOffset effectiveAt,
        string timeZoneId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerId))
            return Task.FromResult(new GitHubPublishResult(false, "Select a provider to schedule unpublishing."));
        return AddAsync(settings, new ProviderPublicationSchedule
        {
            ProviderId = providerId,
            Action = "Unpublish",
            EffectiveAtUtc = effectiveAt.ToUniversalTime(),
            TimeZoneId = string.IsNullOrWhiteSpace(timeZoneId) ? "UTC" : timeZoneId
        }, cancellationToken);
    }

    public async Task<GitHubPublishResult> CancelAsync(
        GitHubPublishSettings settings, string scheduleId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(scheduleId))
            return new(false, "Select a schedule to cancel.");
        try
        {
            var (queue, sha) = await ReadQueueAsync(settings, cancellationToken);
            var item = queue.Schedules.FirstOrDefault(x => x.Id == scheduleId);
            if (item is null) return new(false, "The selected schedule was not found.");
            if (!string.Equals(item.Status, "Pending", StringComparison.OrdinalIgnoreCase))
                return new(false, "Only pending schedules can be cancelled.");
            item.Status = "Cancelled";
            queue.UpdatedUtc = DateTimeOffset.UtcNow;
            await WriteQueueAsync(settings, queue, sha, "Cancel provider publication schedule", cancellationToken);
            return new(true, "Provider schedule cancelled.");
        }
        catch (Exception ex) { return new(false, $"Could not cancel provider schedule: {ex.Message}"); }
    }

    private async Task<GitHubPublishResult> AddAsync(
        GitHubPublishSettings settings, ProviderPublicationSchedule schedule, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(settings.Token))
            return new(false, "Enter a GitHub token with Contents read/write access to the private ProfessionalHub repository.");
        if (schedule.EffectiveAtUtc <= DateTimeOffset.UtcNow)
            return new(false, "Choose a future date and time for the schedule.");
        try
        {
            var (queue, sha) = await ReadQueueAsync(settings, cancellationToken);
            var duplicate = queue.Schedules.Any(x =>
                x.Status == "Pending" &&
                x.ProviderId == schedule.ProviderId &&
                x.Action == schedule.Action &&
                x.EffectiveAtUtc == schedule.EffectiveAtUtc);
            if (duplicate) return new(false, "An identical pending schedule already exists.");
            queue.Schedules.Add(schedule);
            queue.UpdatedUtc = DateTimeOffset.UtcNow;
            await WriteQueueAsync(settings, queue, sha, $"Schedule provider {schedule.Action.ToLowerInvariant()}", cancellationToken);
            return new(true, $"Provider {schedule.Action.ToLowerInvariant()} scheduled for {schedule.EffectiveAtUtc:O} ({schedule.TimeZoneId}).");
        }
        catch (Exception ex) { return new(false, $"Could not save provider schedule: {ex.Message}"); }
    }

    private async Task<(ProviderScheduleQueue Queue, string? Sha)> ReadQueueAsync(
        GitHubPublishSettings settings, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get,
            $"https://api.github.com/repos/{QueueOwner}/{QueueRepository}/contents/{QueuePath}?ref={Uri.EscapeDataString(QueueBranch)}",
            settings.Token);
        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return (new ProviderScheduleQueue(), null);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Private schedule queue read failed ({(int)response.StatusCode}): {ReadMessage(text)}");
        using var document = JsonDocument.Parse(text);
        var sha = document.RootElement.GetProperty("sha").GetString();
        var encoded = document.RootElement.GetProperty("content").GetString()?.Replace("\n", "");
        if (string.IsNullOrWhiteSpace(encoded)) return (new ProviderScheduleQueue(), sha);
        var json = Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
        var queue = JsonSerializer.Deserialize<ProviderScheduleQueue>(json, JsonOptions) ?? new ProviderScheduleQueue();
        if (queue.SchemaVersion != 1)
            throw new InvalidDataException($"Unsupported provider schedule queue version: {queue.SchemaVersion}.");
        queue.Schedules ??= [];
        return (queue, sha);
    }

    private async Task WriteQueueAsync(
        GitHubPublishSettings settings, ProviderScheduleQueue queue, string? sha,
        string message, CancellationToken cancellationToken)
    {
        var payload = new
        {
            message,
            branch = QueueBranch,
            content = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(queue, JsonOptions))),
            sha
        };
        using var request = CreateRequest(HttpMethod.Put,
            $"https://api.github.com/repos/{QueueOwner}/{QueueRepository}/contents/{QueuePath}", settings.Token);
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var response = await _http.SendAsync(request, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Private schedule queue write failed ({(int)response.StatusCode}): {ReadMessage(text)}");
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string url, string token)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.UserAgent.ParseAdd("OpenExamSuite-Creator");
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        return request;
    }

    private static string ReadMessage(string json)
    {
        try { return JsonDocument.Parse(json).RootElement.GetProperty("message").GetString() ?? "Unknown GitHub error."; }
        catch { return "Unknown GitHub error."; }
    }
}
