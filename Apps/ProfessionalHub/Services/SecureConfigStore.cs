using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.JSInterop;

namespace ProfessionalHub.Services;

/// <summary>Provider and publishing configuration stored as module-owned YAML records.</summary>
public sealed class SecureConfigStore(IJSRuntime js, ModuleRecordRepository records)
{
    public const string ProviderFile = "job-providers";
    public const string PublishingFile = "publishing";

    public async Task<string?> ReadAsync(string name)
    {
        var (module, entity) = Location(name);
        var record = await records.GetAsync<SecureConfigurationRecord>(module, entity, "current");
        if (!string.IsNullOrWhiteSpace(record?.JsonPayload)) return record.JsonPayload;

        // Non-destructive one-time adoption of the prior state payload.
        string? legacy;
        try { legacy = await js.InvokeAsync<string?>("professionalHub.secureStore.read", name); }
        catch (JSException) { return null; }
        if (string.IsNullOrWhiteSpace(legacy)) return null;
        var migrated = await records.UpsertAsync(module, entity, "current",
            new SecureConfigurationRecord { JsonPayload = legacy }, _ => "current", "Configuration migration");
        if (!migrated.IsSuccess)
            throw new IOException(migrated.Error ?? $"Configuration '{name}' could not be migrated.");
        return legacy;
    }

    public async Task<bool> WriteAsync(string name, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var (module, entity) = Location(name);
        var result = await records.UpsertAsync(module, entity, "current",
            new SecureConfigurationRecord { JsonPayload = text }, _ => "current", "Configuration editor");
        return result.IsSuccess;
    }

    public async Task<bool> RemoveAsync(string name)
    {
        var (module, entity) = Location(name);
        try
        {
            var lease = await records.CheckoutAsync<SecureConfigurationRecord>(module, entity, "current", "Configuration delete");
            try
            {
                var result = await records.DeleteAsync(module, entity, "current", lease.CheckoutVersionToken);
                return result.IsSuccess;
            }
            finally { if (!lease.IsReleased) await records.ReleaseWithoutChangesAsync(lease); }
        }
        catch (KeyNotFoundException) { return true; }
    }

    /// <summary>Provider settings in the shape JobSearchService expects ({ "providers": [...] }), or null.</summary>
    public async Task<string?> LoadProviderJsonAsync()
    {
        var json = await ReadAsync(ProviderFile);
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("providers", out var p) && p.ValueKind == JsonValueKind.Array ? json : null;
        }
        catch (JsonException) { return null; }
    }

    public static string BuildProviderJson(IEnumerable<JsonObject> providers)
    {
        var array = new JsonArray();
        foreach (var provider in providers) array.Add(provider.DeepClone());
        return new JsonObject { ["providers"] = array }.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    private static (string Module, string Entity) Location(string name) => name switch
    {
        ProviderFile => ("Settings", "JobProviders"),
        PublishingFile => ("Communications", "PublishingConfiguration"),
        _ => throw new ArgumentException($"Unknown module configuration '{name}'.", nameof(name))
    };
}

public sealed class SecureConfigurationRecord
{
    public string JsonPayload { get; set; } = "";
}
