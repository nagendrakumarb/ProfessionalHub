using ProfessionalHub.CanonicalWorkspace;
using System.Text.Json;
using Microsoft.JSInterop;

namespace ProfessionalHub.Services;

/// <summary>
/// Stores user-owned feature records as YAML in the selected provider. JSON is used
/// only for the private JS interop payload; session-folder.js converts it to YAML
/// before writing and converts YAML back to JSON before returning it to .NET.
/// </summary>
public sealed class SessionYamlStore(IJSRuntime js)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public ValueTask<SessionFolderStatus> StatusAsync() =>
        js.InvokeAsync<SessionFolderStatus>("professionalHub.sessionFolder.status");

    public ValueTask<bool> IsFeatureEnabledAsync(string fileName) =>
        js.InvokeAsync<bool>("professionalHub.sessionFolder.isFeatureEnabled", fileName);

    public ValueTask<SessionFolderStatus> MapFolderAsync() =>
        js.InvokeAsync<SessionFolderStatus>("professionalHub.sessionFolder.map");

    public ValueTask<SessionFolderStatus> ConnectGoogleDriveAsync(string clientId, string signedInSubject, string? signedInEmail = null, bool silentRefresh = false) =>
        js.InvokeAsync<SessionFolderStatus>("professionalHub.sessionFolder.connectGoogleDrive", clientId, signedInSubject, signedInEmail, silentRefresh);

    public ValueTask<SessionFolderStatus> ForgetMappingAsync() =>
        js.InvokeAsync<SessionFolderStatus>("professionalHub.sessionFolder.forgetMapping");

    public ValueTask<string[]> ListFilesAsync() =>
        js.InvokeAsync<string[]>("professionalHub.sessionFolder.listYamlFiles");

    public async Task<T?> ReadMonthAsync<T>(string fileName, int year, int month)
    {
        var json = await js.InvokeAsync<string?>("professionalHub.sessionFolder.readMonthYaml", fileName, $"{year:0000}-{month:00}");
        return string.IsNullOrWhiteSpace(json) ? default : JsonSerializer.Deserialize<T>(json, JsonOptions);
    }

    public async Task<DateTimeOffset> WriteMonthAsync<T>(string fileName, int year, int month, T value)
    {
        var json = JsonSerializer.Serialize(value, JsonOptions);
        var saved = await js.InvokeAsync<string>("professionalHub.sessionFolder.writeMonthYaml", fileName, $"{year:0000}-{month:00}", json);
        return DateTimeOffset.TryParse(saved, out var timestamp) ? timestamp : DateTimeOffset.UtcNow;
    }

    public async Task<T?> ReadAsync<T>(string fileName)
    {
        var json = await js.InvokeAsync<string?>("professionalHub.sessionFolder.readYaml", fileName);
        return string.IsNullOrWhiteSpace(json) ? default : JsonSerializer.Deserialize<T>(json, JsonOptions);
    }

    public async Task<CanonicalRecordPage<T>> ReadCanonicalPageAsync<T>(string fileName, int offset, int limit)
    {
        return await js.InvokeAsync<CanonicalRecordPage<T>>("professionalHub.sessionFolder.readCanonicalCollectionPage", fileName, offset, limit)
            ?? new CanonicalRecordPage<T>();
    }

    public async Task<DateTimeOffset> WriteAsync<T>(string fileName, T value, bool skipFeatureCheck = false)
    {
        var json = JsonSerializer.Serialize(value, JsonOptions);
        var saved = await js.InvokeAsync<string>("professionalHub.sessionFolder.writeYaml", fileName, json, skipFeatureCheck);
        return DateTimeOffset.TryParse(saved, out var timestamp) ? timestamp : DateTimeOffset.UtcNow;
    }

    public async Task<DateTimeOffset> WriteEmptyAsync(string fileName, bool asArray, bool skipFeatureCheck = false)
    {
        var saved = await js.InvokeAsync<string>("professionalHub.sessionFolder.writeYaml", fileName, asArray ? "[]" : "{}", skipFeatureCheck);
        return DateTimeOffset.TryParse(saved, out var timestamp) ? timestamp : DateTimeOffset.UtcNow;
    }
}

public sealed class CanonicalRecordPage<T>
{
    public List<T> Items { get; set; } = [];
    public int Total { get; set; }
    public bool HasMore { get; set; }
}

public sealed class SessionFolderStatus
{
    public bool Supported { get; set; }
    public bool LocalFolderSupported { get; set; }
    public bool Mapped { get; set; }
    public bool PermissionGranted { get; set; }
    public string Provider { get; set; } = "";
    public string FolderName { get; set; } = "";
    public string LastSavedUtc { get; set; } = "";
}

public sealed class UserStorageConfiguration : ICanonicalEntity<string>
{
    public string Id => "current";
    public string ModuleName => "Settings";
    public string EntityFolder => "FeatureConfiguration";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }
    public int Version { get; set; } = 1;
    public Dictionary<string, bool> Features { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string LastAppliedUtc { get; set; } = "";

    public static UserStorageConfiguration WithDefaults(UserStorageConfiguration? saved)
    {
        var result=Defaults();
        if(saved is null)return result;
        result.Version=saved.Version;result.LastAppliedUtc=saved.LastAppliedUtc;
        foreach(var feature in saved.Features)result.Features[feature.Key]=feature.Value;
        return result;
    }

    public static UserStorageConfiguration Defaults() => new()
    {
        Features = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
        {
            ["Resume analysis and preferences"] = true,
            ["Exam library, attempts and certificates"] = true,
            ["Job search settings and cache"] = true,
            ["Applied jobs and tailored resumes"] = true,
            ["Provider configuration"] = true,
            ["AI assistant connection"] = true,
            ["Site activity"] = true,
            ["Appearance and theme"] = true,
            ["Income and expenditure"] = true,
            ["Doctor visits and medical reports"] = true,
            ["Household stock and low-stock reminders"] = true,
            ["People directory and personal vault"] = true,
            ["Running notes and quick capture"] = true,
            ["Communications and publishing"] = true,
            ["Sticky notes and reminders"] = true
        }
    };
}
