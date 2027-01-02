using ProfessionalHub.CanonicalWorkspace;
using System.Text.Json;
using Microsoft.JSInterop;

namespace ProfessionalHub.Services;

/// <summary>Dashboard activity is a single module-owned record, not an independent YAML store.</summary>
public sealed class LocalActivityStore(ModuleRecordRepository records, IJSRuntime js)
{
    private const string Module = "Activity";
    private const string Entity = "Events";
    private const string RecordId = "current";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async ValueTask<LocalActivitySummary> TrackVisitAsync(string ownerId, string page)
    {
        var safePage = (page ?? "/").Split(new[] { '?', '#' }, 2)[0];
        if (safePage.Length > 180) safePage = safePage[..180];
        var state = await UpdateAsync(current =>
        {
            current.TotalVisits++;
            var pageKey = safePage.Length == 0 ? "/" : safePage;
            current.Pages[pageKey] = current.Pages.GetValueOrDefault(pageKey) + 1;
            if (string.IsNullOrWhiteSpace(ownerId) || ownerId == "local") current.AnonymousVisits++;
            else
            {
                current.SignedInVisits++;
                var user = current.Users.GetValueOrDefault(ownerId) ?? new LocalActivityUser();
                user.Visits++;
                user.LastSeenUtc = DateTimeOffset.UtcNow.ToString("O");
                current.Users[ownerId] = user;
            }
        });
        return Summary(state, ownerId);
    }

    public async ValueTask<LocalActivitySummary> GetSummaryAsync(string ownerId)
        => Summary(await records.GetAsync<LocalActivityData>(Module, Entity, RecordId) ?? new LocalActivityData(), ownerId);

    public async ValueTask<string> ExportYamlAsync()
    {
        var state = await records.GetAsync<LocalActivityData>(Module, Entity, RecordId) ?? new LocalActivityData();
        var jsonText = JsonSerializer.Serialize(state, JsonOptions);
        return await js.InvokeAsync<string>("professionalHub.yaml.fromJson", jsonText);
    }

    public async ValueTask<bool> ImportYamlAsync(string text)
    {
        var jsonText = await js.InvokeAsync<string>("professionalHub.yaml.toJson", text);
        var data = JsonSerializer.Deserialize<LocalActivityData>(jsonText, JsonOptions);
        if (data is null || data.TotalVisits < 0 || data.Users is null || data.Pages is null) return false;
        await ReplaceAsync(data);
        return true;
    }

    public async ValueTask<bool> ClearAsync()
    {
        await ReplaceAsync(new LocalActivityData());
        return true;
    }

    private async Task<LocalActivityData> UpdateAsync(Action<LocalActivityData> update)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                var lease = await records.CheckoutAsync<LocalActivityData>(Module, Entity, RecordId, "Dashboard activity");
                try
                {
                    var state = lease.WorkingCopy;
                    state.Users ??= new(StringComparer.Ordinal);
                    state.Pages ??= new(StringComparer.OrdinalIgnoreCase);
                    update(state);
                    var returned = await records.ReturnAsync(Module, Entity, lease, state, _ => RecordId);
                    if (returned.Success) return state;
                }
                finally { if (!lease.IsReleased) await records.ReleaseWithoutChangesAsync(lease); }
            }
            catch (KeyNotFoundException)
            {
                var initial = new LocalActivityData();
                update(initial);
                var created = await records.CreateAsync(Module, Entity, initial, _ => RecordId);
                if (created.IsSuccess) return initial;
                if (created.Status != RecordSaveStatus.Conflict)
                    throw new IOException(created.Error ?? "Dashboard activity could not be created.");
            }
        }
        throw new RecordConcurrencyConflictException(RecordId);
    }

    private async Task ReplaceAsync(LocalActivityData data)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                var lease = await records.CheckoutAsync<LocalActivityData>(Module, Entity, RecordId, "Dashboard activity import");
                try
                {
                    var target = lease.WorkingCopy;
                    target.Version = data.Version;
                    target.TotalVisits = data.TotalVisits;
                    target.AnonymousVisits = data.AnonymousVisits;
                    target.SignedInVisits = data.SignedInVisits;
                    target.Users = data.Users ?? new(StringComparer.Ordinal);
                    target.Pages = data.Pages ?? new(StringComparer.OrdinalIgnoreCase);
                    var returned = await records.ReturnAsync(Module, Entity, lease, target, _ => RecordId);
                    if (returned.Success) return;
                }
                finally { if (!lease.IsReleased) await records.ReleaseWithoutChangesAsync(lease); }
            }
            catch (KeyNotFoundException)
            {
                var created = await records.CreateAsync(Module, Entity, data, _ => RecordId);
                if (created.IsSuccess) return;
                if (created.Status != RecordSaveStatus.Conflict)
                    throw new IOException(created.Error ?? "Dashboard activity could not be imported.");
            }
        }
        throw new RecordConcurrencyConflictException(RecordId);
    }

    private static LocalActivitySummary Summary(LocalActivityData state, string ownerId) => new()
    {
        TotalVisits = state.TotalVisits,
        AnonymousVisits = state.AnonymousVisits,
        SignedInVisits = state.SignedInVisits,
        LocalSignedInProfiles = state.Users?.Count ?? 0,
        CurrentUserVisits = state.Users?.GetValueOrDefault(ownerId)?.Visits ?? 0,
        Pages = state.Pages ?? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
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
