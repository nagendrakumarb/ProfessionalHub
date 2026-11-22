using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.JSInterop;

namespace ProfessionalHub.Services;

/// <summary>
/// Reads and writes sensitive configuration (provider API keys, publishing token) as AES-GCM encrypted
/// files in the user-mapped local folder (see wwwroot/js/secure-store.js). Nothing sensitive is kept in
/// appsettings.json, wwwroot/data or the repository. The AES key is a non-extractable WebCrypto key held
/// in this browser profile's IndexedDB, so the encrypted files are unreadable without that profile.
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

    /// <summary>Provider JSON in the shape JobSearchService expects ({ "providers": [...] }), or null.</summary>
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
