using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.JSInterop;

namespace ProfessionalHub.Services;

/// <summary>
/// Reads and writes configuration as YAML files in the user's selected storage provider.
/// Files are human-readable YAML and are not encrypted; do not store provider credentials in a shared location.
/// </summary>
public sealed class SecureConfigStore(IJSRuntime js)
{
    public const string ProviderFile = "job-providers";
    public const string PublishingFile = "publishing";

    public async Task<string?> ReadAsync(string name)
    {
        try { return await js.InvokeAsync<string?>("professionalHub.secureStore.read", name); }
        catch (JSException) { return null; }
    }

    public async Task<bool> WriteAsync(string name, string text) =>
        await js.InvokeAsync<bool>("professionalHub.secureStore.write", name, text);

    public async Task<bool> RemoveAsync(string name) =>
        await js.InvokeAsync<bool>("professionalHub.secureStore.remove", name);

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
}
