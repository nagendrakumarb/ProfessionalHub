using System.Text.Json;
using Microsoft.JSInterop;

namespace ProfessionalHub.Services;

public sealed class LocalActivityStore(SessionYamlStore json, IJSRuntime js)
{
    public async ValueTask<LocalActivitySummary> TrackVisitAsync(string ownerId, string page)
    {
        var state = await json.ReadAsync<LocalActivityData>("site-activity.yaml") ?? new LocalActivityData();
        var safePage = (page ?? "/").Split('?', '#')[0].Take(180).Aggregate("", (a, c) => a + c);
        state.TotalVisits++;
        state.Pages[safePage] = state.Pages.GetValueOrDefault(safePage) + 1;
        if (string.IsNullOrWhiteSpace(ownerId) || ownerId == "local") state.AnonymousVisits++;
        else
        {
            state.SignedInVisits++;
            state.Users.TryGetValue(ownerId, out var user);
            user ??= new LocalActivityUser();
            user.Visits++;
            user.LastSeenUtc = DateTimeOffset.UtcNow.ToString("O");
            state.Users[ownerId] = user;
        }
        await json.WriteAsync("site-activity.yaml", state);
        return Summary(state, ownerId);
    }

    public async ValueTask<LocalActivitySummary> GetSummaryAsync(string ownerId)
    {
        var state = await json.ReadAsync<LocalActivityData>("site-activity.yaml") ?? new LocalActivityData();
        return Summary(state, ownerId);
    }

    public async ValueTask<string> ExportYamlAsync()
    {
        var jsonText = JsonSerializer.Serialize(await json.ReadAsync<LocalActivityData>("site-activity.yaml") ?? new LocalActivityData(), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return await js.InvokeAsync<string>("professionalHub.yaml.fromJson", jsonText);
    }

    public async ValueTask<bool> ImportYamlAsync(string text)
    {
        var jsonText = await js.InvokeAsync<string>("professionalHub.yaml.toJson", text);
        var data = JsonSerializer.Deserialize<LocalActivityData>(jsonText, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (data is null || data.TotalVisits < 0 || data.Users is null || data.Pages is null) return false;
        await json.WriteAsync("site-activity.yaml", data);
        return true;
    }

    public async ValueTask<bool> ClearAsync()
    {
        await json.WriteAsync("site-activity.yaml", new LocalActivityData());
        return true;
    }

    private static LocalActivitySummary Summary(LocalActivityData state, string ownerId) => new()
    {
        TotalVisits = state.TotalVisits,
        AnonymousVisits = state.AnonymousVisits,
        SignedInVisits = state.SignedInVisits,
        LocalSignedInProfiles = state.Users.Count,
        CurrentUserVisits = state.Users.GetValueOrDefault(ownerId)?.Visits ?? 0,
        Pages = state.Pages
    };
}

public sealed class LocalActivitySummary
{
    public int TotalVisits { get; set; }
    public int AnonymousVisits { get; set; }
    public int SignedInVisits { get; set; }
    public int LocalSignedInProfiles { get; set; }
    public int CurrentUserVisits { get; set; }
    public Dictionary<string, int> Pages { get; set; } = [];
}

public sealed class LocalActivityData
{
    public int Version { get; set; } = 2;
    public int TotalVisits { get; set; }
    public int AnonymousVisits { get; set; }
    public int SignedInVisits { get; set; }
    public Dictionary<string, LocalActivityUser> Users { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> Pages { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class LocalActivityUser
{
    public int Visits { get; set; }
    public string LastSeenUtc { get; set; } = "";
}
