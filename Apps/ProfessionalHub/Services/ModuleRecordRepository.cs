using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>
/// Stable result contract for module-owned record persistence. A successful
/// result means the selected storage provider acknowledged the write; it does
/// not claim that an external provider is synchronized when it is unavailable.
/// </summary>
public enum RecordSaveStatus
{
    Saved,
    Conflict,
    NotReady,
    FeatureDisabled,
    Failed
}

public sealed record RecordSaveResult(
    RecordSaveStatus Status,
    string RecordId,
    string? VersionToken = null,
    string? Error = null)
{
    public bool IsSuccess => Status == RecordSaveStatus.Saved;
    public string? NewVersionToken => VersionToken;
}

/// <summary>
/// The application-wide CRUD boundary for module-owned records. Module pages,
/// background services and Notepad use the same module/entity/record identity.
/// YAML serialization and provider I/O remain below this boundary.
/// </summary>
public sealed class StorageFeatureDisabledException(string featureFile)
    : InvalidOperationException($"Feature '{featureFile}' is turned off in Data Source Settings.")
{
    public string FeatureFile { get; } = featureFile;
}

public sealed class RecordConcurrencyConflictException(object? recordId) : Exception($"Record '{recordId}' changed after it was read.\n")\n{\n}\n\npublic sealed class StorageProviderNotReadyException()
    : InvalidOperationException("The selected records data source is not ready.");

public sealed class ModuleRecordRepository(YamlRecordStore records)
{
    private readonly YamlRecordStore store = records;
    public int ActiveLeaseCount => records.ActiveLeaseCount;

    public async Task<T?> GetAsync<T>(
        string module, string entity, string id, CancellationToken ct = default)
        where T : class =>
        await records.LocateAsync<T>(module, entity, id, ct);

    public async Task<YamlRecordStore.Snapshot<T>> ListAsync<T>(
        string featureFile, string module, string entity, Func<T, string> idSelector,
        CancellationToken ct = default) =>
        await records.LoadAsync(featureFile, module, entity, idSelector, ct);

    public async Task<YamlCollectionPage<T>> ListPageAsync<T>(
        string featureFile, string module, string entity, Func<T, string> idSelector,
        int offset = 0, int pageSize = 30, string? minimumModifiedUtc = null,
        CancellationToken ct = default) =>
        await records.LoadPageAsync(featureFile, module, entity, idSelector,
            offset, pageSize, minimumModifiedUtc, ct);

    /// <summary>
    /// Saves complete or incomplete drafts alike. The only required field is
    /// the stable identity; domain validation belongs to explicit user actions.
    /// </summary>
    public Task<CheckoutLease<string, T>> CheckoutAsync<T>(
        string module, string entity, string id, string borrower, CancellationToken ct = default)
        where T : class =>
        records.CheckoutAsync<T>(module, entity, id, borrower, ct);

    public Task<ReturnResult> ReturnAsync<T>(
        string module, string entity, CheckoutLease<string, T> lease, T updated,
        Func<T, string> idSelector, CancellationToken ct = default)
        where T : class =>
        records.ReturnAsync(module, entity, lease, updated, idSelector, ct);

    public ValueTask ReleaseWithoutChangesAsync<T>(CheckoutLease<string, T> lease)
        => records.ReleaseWithoutChangesAsync(lease);

    /// <summary>Creates one module-owned record through the shared CRUD boundary.</summary>
    public async Task<RecordSaveResult> CreateAsync<T>(
        string module, string entity, T record, Func<T, string> idSelector,
        CancellationToken ct = default)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(idSelector);
        var id = idSelector(record);
        if (string.IsNullOrWhiteSpace(id))
            return new(RecordSaveStatus.Failed, id ?? "", Error: "A stable record ID is required.");
        try
        {
            var result = await records.CreateAsync(module, entity, record, idSelector, ct);
            return result.Success
                ? new(RecordSaveStatus.Saved, id, result.NewVersionToken)
                : result.ConflictDetected
                    ? new(RecordSaveStatus.Conflict, id, Error: "A record with this ID already exists.")
                    : new(RecordSaveStatus.Failed, id, Error: "The selected storage provider did not confirm record creation.");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (StorageFeatureDisabledException ex)
        { return new(RecordSaveStatus.FeatureDisabled, id, Error: ex.Message); }
        catch (StorageProviderNotReadyException ex)
        { return new(RecordSaveStatus.NotReady, id, Error: ex.Message); }
        catch (Exception ex) { return new(RecordSaveStatus.Failed, id, Error: ex.Message); }
    }

    public async Task<RecordSaveResult> SaveAsync<T>(
        string module, string entity, T record, string id,
        string? expectedVersionToken = null, CancellationToken ct = default)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(id))
            return new(RecordSaveStatus.Failed, id ?? "", Error: "A stable record ID is required.");

        try
        {
            var version = await records.SaveAsync(module, entity, record, id, expectedVersionToken, ct);
            return new(RecordSaveStatus.Saved, id, version);
        }
        catch (RecordConcurrencyConflictException ex)
        {
            return new(RecordSaveStatus.Conflict, id, Error: ex.Message);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (StorageFeatureDisabledException ex)
        {
            return new(RecordSaveStatus.FeatureDisabled, id, Error: ex.Message);
        }
        catch (StorageProviderNotReadyException ex)
        {
            return new(RecordSaveStatus.NotReady, id, Error: ex.Message);
        }
        catch (Exception ex)
        {
            return new(RecordSaveStatus.Failed, id, Error: ex.Message);
        }
    }

    public async Task<RecordSaveResult> DeleteAsync(
        string module, string entity, string id, string? expectedVersionToken,
        CancellationToken ct = default)
    {
        try
        {
            await records.DeleteAsync(module, entity, id, expectedVersionToken, ct);
            return new(RecordSaveStatus.Saved, id, expectedVersionToken);
        }
        catch (RecordConcurrencyConflictException ex)
        {
            return new(RecordSaveStatus.Conflict, id, Error: ex.Message);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (StorageFeatureDisabledException ex)
        {
            return new(RecordSaveStatus.FeatureDisabled, id, Error: ex.Message);
        }
        catch (StorageProviderNotReadyException ex)
        {
            return new(RecordSaveStatus.NotReady, id, Error: ex.Message);
        }
        catch (Exception ex)
        {
            return new(RecordSaveStatus.Failed, id, Error: ex.Message);
        }
    }

    /// <summary>Creates or version-safely updates one module-owned record through the shared CRUD boundary.</summary>
    public async Task<RecordSaveResult> UpsertAsync<T>(
        string module, string entity, string id, T record, Func<T, string> idSelector,
        string borrower = "Module record upsert", CancellationToken ct = default) where T : class
    {
        if (string.IsNullOrWhiteSpace(id)) return new(RecordSaveStatus.Failed, id ?? "", Error: "A stable record ID is required.");
        ArgumentNullException.ThrowIfNull(record); ArgumentNullException.ThrowIfNull(idSelector);
        if (!string.Equals(idSelector(record), id, StringComparison.Ordinal))
            return new(RecordSaveStatus.Failed, id, Error: "The record identity does not match the requested key.");
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                var lease = await records.CheckoutAsync<T>(module, entity, id, borrower, ct);
                try
                {
                    var returned = await records.ReturnAsync(module, entity, lease, record, idSelector, ct);
                    if (returned.Success) return new(RecordSaveStatus.Saved, id, returned.NewVersionToken);
                    if (returned.ConflictDetected) continue;
                    return new(RecordSaveStatus.Failed, id, Error: "The storage provider did not confirm the record update.");
                }
                finally { if (!lease.IsReleased) await records.ReleaseWithoutChangesAsync(lease); }
            }
            catch (KeyNotFoundException)
            {
                var created = await CreateAsync(module, entity, record, idSelector, ct);
                if (created.IsSuccess) return created;
                if (created.Status == RecordSaveStatus.Conflict) continue;
                return created;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (StorageFeatureDisabledException ex) { return new(RecordSaveStatus.FeatureDisabled, id, Error: ex.Message); }
            catch (StorageProviderNotReadyException ex) { return new(RecordSaveStatus.NotReady, id, Error: ex.Message); }
            catch (Exception ex) { return new(RecordSaveStatus.Failed, id, Error: ex.Message); }
        }
        return new(RecordSaveStatus.Conflict, id, Error: "The record changed repeatedly in another window. Reload and retry.");
    }

    /// <summary>Creates independent records with bounded provider concurrency.</summary>
    public async Task<IReadOnlyList<RecordSaveResult>> CreateBatchAsync<T>(
        string module, string entity, IReadOnlyCollection<T> records,
        Func<T, string> idSelector, int maxConcurrency = 8, CancellationToken ct = default) where T : class
    {
        ArgumentNullException.ThrowIfNull(records); ArgumentNullException.ThrowIfNull(idSelector);
        var items = records.ToArray(); if (items.Length == 0) return [];
        try
        {
            var writes = items.Select(item => new YamlRecordWriteRequest<T>(item, idSelector(item), null)).ToArray();
            return MapBatch(await store.WriteBatchAsync(module, entity, writes, ct), writes.Select(x => x.RecordId).ToArray());
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) { return items.Select(item => new RecordSaveResult(
            ex is StorageFeatureDisabledException ? RecordSaveStatus.FeatureDisabled :
            ex is StorageProviderNotReadyException ? RecordSaveStatus.NotReady : RecordSaveStatus.Failed,
            SafeId(item, idSelector), Error: ex.Message)).ToArray(); }
    }

    public async Task<IReadOnlyList<RecordSaveResult>> SaveBatchAsync<T>(
        string module, string entity, IReadOnlyCollection<RecordSaveRequest<T>> requests,
        int maxConcurrency = 8, CancellationToken ct = default) where T : class
    {
        ArgumentNullException.ThrowIfNull(requests); var items = requests.ToArray(); if (items.Length == 0) return [];
        try
        {
            var writes = items.Select(item => new YamlRecordWriteRequest<T>(item.Record, item.RecordId, item.ExpectedVersionToken)).ToArray();
            return MapBatch(await records.WriteBatchAsync(module, entity, writes, ct), items.Select(x => x.RecordId).ToArray());
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) { return items.Select(item => new RecordSaveResult(
            ex is StorageFeatureDisabledException ? RecordSaveStatus.FeatureDisabled :
            ex is StorageProviderNotReadyException ? RecordSaveStatus.NotReady : RecordSaveStatus.Failed,
            item.RecordId, Error: ex.Message)).ToArray(); }
    }

    public async Task<IReadOnlyList<RecordSaveResult>> DeleteBatchAsync(
        string module, string entity, IReadOnlyCollection<RecordDeleteRequest> requests,
        int maxConcurrency = 8, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(requests); var items = requests.ToArray(); if (items.Length == 0) return [];
        try
        {
            var results = await records.DeleteBatchAsync(module, entity,
                items.Select(item => (item.RecordId, (string?)item.ExpectedVersionToken)).ToArray(), ct);
            return MapBatch(results, items.Select(x => x.RecordId).ToArray());
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) { return items.Select(item => new RecordSaveResult(
            ex is StorageFeatureDisabledException ? RecordSaveStatus.FeatureDisabled :
            ex is StorageProviderNotReadyException ? RecordSaveStatus.NotReady : RecordSaveStatus.Failed,
            item.RecordId, Error: ex.Message)).ToArray(); }
    }

    private static IReadOnlyList<RecordSaveResult> MapBatch(
        IReadOnlyList<YamlRecordBatchResult> results, IReadOnlyList<string> requestedIds)
    {
        if (results.Count != requestedIds.Count)
            return requestedIds.Select(id => new RecordSaveResult(RecordSaveStatus.Failed, id, Error: "The storage provider returned an incomplete batch response.")).ToArray();
        return results.Select((result, index) => new RecordSaveResult(
            result.Success ? RecordSaveStatus.Saved : result.ConflictDetected ? RecordSaveStatus.Conflict : RecordSaveStatus.Failed,
            requestedIds[index], result.VersionToken, result.Error)).ToArray();
    }

    private static string SafeId<T>(T item, Func<T, string> selector) where T : class
    {
        try { return selector(item) ?? ""; } catch { return ""; }
    }

}

public sealed record RecordSaveRequest<T>(T Record, string RecordId, string? ExpectedVersionToken)
    where T : class;

public sealed record RecordDeleteRequest(string RecordId, string ExpectedVersionToken);
