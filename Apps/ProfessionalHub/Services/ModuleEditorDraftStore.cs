using System.Globalization;
using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>
/// Stores Notepad's unfinished editor rows as canonical records inside the
/// owning module's EditorDrafts collection. Drafts are not a second Notepad
/// database and never enter a module's completed business-record collection.
/// </summary>
public sealed class ModuleEditorDraft
{
    public string Id { get; set; } = "";
    public string TargetModule { get; set; } = "";
    public string TabName { get; set; } = "";
    public string TabJson { get; set; } = "";
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed record ModuleEditorDraftRead(ModuleEditorDraft Draft, string? VersionToken);

public sealed class ModuleEditorDraftStore(
    ICanonicalStorageProvider storage,
    ICanonicalYamlSerializer serializer,
    SessionYamlStore sessionStore)
{
    private const string EntityFolder = "EditorDrafts";

    public async Task<IReadOnlyList<ModuleEditorDraftRead>> ReadAsync(
        string ownerModule, string? featureFile, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(featureFile, cancellationToken);
        var paths = await storage.ListAsync($"{ownerModule}/{EntityFolder}/", cancellationToken);
        var drafts = new List<ModuleEditorDraftRead>(paths.Count);
        foreach (var path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!path.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase)) continue;
            var read = await storage.ReadAsync(path, cancellationToken);
            if (string.IsNullOrWhiteSpace(read.Yaml)) continue;
            var document = serializer.Deserialize<CanonicalCollectionDocument<ModuleEditorDraft>>(read.Yaml);
            if (document?.Canonical is null || document.Record is null) continue;
            var id = document.Canonical.EntityId;
            if (!string.Equals(document.Canonical.ModuleName, ownerModule, StringComparison.Ordinal)
                || !string.Equals(document.Canonical.EntityFolder, EntityFolder, StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(id)
                || !string.Equals(document.Record.Id, id, StringComparison.Ordinal))
                throw new InvalidDataException($"Notepad draft '{path}' has inconsistent canonical identity.");
            drafts.Add(new ModuleEditorDraftRead(document.Record, read.VersionToken));
        }
        return drafts.OrderByDescending(x => x.Draft.UpdatedUtc).ToArray();
    }

    public async Task<bool> SaveAsync(
        string ownerModule, string? featureFile, ModuleEditorDraft draft,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);
        if (string.IsNullOrWhiteSpace(draft.Id)) throw new ArgumentException("A stable editor-row ID is required.", nameof(draft));
        await EnsureReadyAsync(featureFile, cancellationToken);
        var path = CanonicalRecordPath.Build(ownerModule, EntityFolder, draft.Id);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var current = await storage.ReadAsync(path, cancellationToken);
            if (!string.IsNullOrWhiteSpace(current.Yaml))
            {
                var existing = serializer.Deserialize<CanonicalCollectionDocument<ModuleEditorDraft>>(current.Yaml);
                if (existing?.Record is not null
                    && string.Equals(existing.Record.TargetModule, draft.TargetModule, StringComparison.Ordinal)
                    && string.Equals(existing.Record.TabJson, draft.TabJson, StringComparison.Ordinal)
                    && string.Equals(existing.Record.TabName, draft.TabName, StringComparison.Ordinal))
                    return false;
            }

            draft.UpdatedUtc = DateTimeOffset.UtcNow;
            var document = new CanonicalCollectionDocument<ModuleEditorDraft>
            {
                Canonical = new CanonicalCollectionMetadata
                {
                    ModuleName = ownerModule,
                    EntityFolder = EntityFolder,
                    EntityId = draft.Id,
                    LastModifiedUtc = draft.UpdatedUtc.ToString("O", CultureInfo.InvariantCulture)
                },
                Record = draft
            };
            var write = await storage.WriteAsync(path, serializer.Serialize(document), current.VersionToken, cancellationToken);
            if (write.Success) return true;
            if (!write.ConflictDetected) throw new IOException($"Could not persist draft row '{draft.Id}' in {ownerModule}.");
        }

        throw new IOException($"Draft row '{draft.Id}' changed concurrently. The next autosave will retry.");
    }

    public async Task DeleteAsync(
        string ownerModule, string? featureFile, string id, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(featureFile, cancellationToken);
        var path = CanonicalRecordPath.Build(ownerModule, EntityFolder, id);
        var current = await storage.ReadAsync(path, cancellationToken);
        if (string.IsNullOrWhiteSpace(current.Yaml)) return;
        if (string.IsNullOrWhiteSpace(current.VersionToken))
            throw new InvalidOperationException("The draft version is unavailable; reload before deleting it.");
        await storage.DeleteAsync(path, current.VersionToken, cancellationToken);
    }

    private async Task EnsureReadyAsync(string? featureFile, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(featureFile)
            && !await sessionStore.IsFeatureEnabledAsync(featureFile))
            throw new InvalidOperationException("This module is disabled in Data Source Settings.");
        if (!await storage.IsReadyAsync(cancellationToken))
            throw new InvalidOperationException("The selected canonical data source is not ready.");
    }
}
