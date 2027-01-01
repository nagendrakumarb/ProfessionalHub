using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenExamSuite.Creator.Services;

public sealed class ProviderAvailabilityDay
{
    public string Day { get; set; } = "Monday";
    public bool Enabled { get; set; }
    public string OpensAt { get; set; } = "09:00";
    public string ClosesAt { get; set; } = "17:00";
}

public sealed class ProviderProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Type { get; set; } = "Individual";
    public string LogoUrl { get; set; } = "";
    public string Description { get; set; } = "";
    public string Website { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Location { get; set; } = "";
    public string DeliveryOptions { get; set; } = "Online";
    public bool Enabled { get; set; } = true;
    public bool Published { get; set; }
    public List<ProviderAvailabilityDay> Availability { get; set; } = CreateWeek();

    public static List<ProviderAvailabilityDay> CreateWeek() =>
    [
        new() { Day = "Monday" }, new() { Day = "Tuesday" }, new() { Day = "Wednesday" },
        new() { Day = "Thursday" }, new() { Day = "Friday" }, new() { Day = "Saturday" },
        new() { Day = "Sunday" }
    ];
}

/// <summary>Stores Creator provider drafts locally and publishes only enabled, explicitly published providers.</summary>
public sealed class ProviderCatalogService
{
    private readonly string _localFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenExamSuite", "providers.json");
    private readonly HttpClient _http;

    public ProviderCatalogService(HttpClient? http = null) => _http = http ?? new HttpClient();

    public List<ProviderProfile> LoadLocal()
    {
        try
        {
            if (!File.Exists(_localFile)) return [];
            return JsonSerializer.Deserialize<List<ProviderProfile>>(File.ReadAllText(_localFile)) ?? [];
        }
        catch { return []; }
    }

    public void SaveLocal(IEnumerable<ProviderProfile> providers)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_localFile)!);
        File.WriteAllText(_localFile, JsonSerializer.Serialize(providers, new JsonSerializerOptions { WriteIndented = true }));
    }

    public async Task<GitHubPublishResult> PublishAsync(GitHubPublishSettings settings, IEnumerable<ProviderProfile> providers,
        CancellationToken cancellationToken = default)
    {
        if (!settings.IsComplete) return new(false, "Complete the GitHub repository and token settings first.");
        var visible = providers.Where(p => p.Enabled && p.Published).ToList();
        var folder = settings.Path.Trim().Trim('/');
        var webRoot = folder.Equals("exams", StringComparison.OrdinalIgnoreCase)
            ? ""
            : folder.EndsWith("/exams", StringComparison.OrdinalIgnoreCase) ? folder[..^5].TrimEnd('/') : folder;
        var path = string.IsNullOrEmpty(webRoot) ? "providers/index.json" : $"{webRoot}/providers/index.json";
        try
        {
            var (sha, _) = await GetAsync(settings, path, cancellationToken);
            var json = JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                updatedUtc = DateTimeOffset.UtcNow,
                providers = visible
            }, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            var body = new JsonObject
            {
                ["message"] = "Publish provider catalogue",
                ["branch"] = settings.Branch,
                ["content"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(json))
            };
            if (sha is not null) body["sha"] = sha;
            using var request = Create(HttpMethod.Put, settings, path);
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
            using var response = await _http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync(cancellationToken);
                return new(false, $"GitHub returned {(int)response.StatusCode}: {ReadMessage(error)}");
            }
            return new(true, $"Published {visible.Count} provider(s) to the public provider catalogue.");
        }
        catch (Exception ex) { return new(false, $"Provider publishing failed: {ex.Message}"); }
    }

    private async Task<(string? Sha, byte[]? Content)> GetAsync(GitHubPublishSettings settings, string path, CancellationToken ct)
    {
        using var request = Create(HttpMethod.Get, settings, path);
        using var response = await _http.SendAsync(request, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return (null, null);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"GitHub returned {(int)response.StatusCode} while reading {path}.");
        var node = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct));
        var sha = node?["sha"]?.GetValue<string>();
        var encoded = node?["content"]?.GetValue<string>()?.Replace("\n", "");
        return (sha, string.IsNullOrWhiteSpace(encoded) ? null : Convert.FromBase64String(encoded));
    }

    private static HttpRequestMessage Create(HttpMethod method, GitHubPublishSettings settings, string path)
    {
        var request = new HttpRequestMessage(method,
            $"https://api.github.com/repos/{Uri.EscapeDataString(settings.Owner)}/{Uri.EscapeDataString(settings.Repo)}/contents/{string.Join("/", path.Split('/').Select(Uri.EscapeDataString))}");
        request.Headers.UserAgent.ParseAdd("OpenExamSuite-Creator");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.Token);
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        return request;
    }

    private static string ReadMessage(string json)
    {
        try { return JsonNode.Parse(json)?["message"]?.GetValue<string>() ?? "Unknown GitHub error."; }
        catch { return "Unknown GitHub error."; }
    }
}