using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>
/// Stable result contract for module-owned record persistence. A successful
/// result means the selected canonical provider acknowledged the write; it does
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
}

/// <summary>
/// The single application-facing persistence facade for ordinary module
/// records. Module pages and Notepad should call this same API with the same
/// module/entity/id tuple. It delegates physical YAML/provider concerns to the
/// existing canonical store and never creates a second business-data store.
/// </summary>
public sealed class ModuleRecordRepository(CanonicalCollectionStore canonical)
{
    public int ActiveLeaseCount => canonical.ActiveLeaseCount;

    public async Task<T?> GetAsync<T>(
        string module, string entity, string id, CancellationToken ct = default)
        where T : class =>
        await canonical.LocateAsync<T>(module, entity, id, ct);

    public async Task<CanonicalCollectionStore.Snapshot<T>> ListAsync<T>(
        string featureFile, string module, string entity, Func<T, string> idSelector,
        CancellationToken ct = default) =>
        await canonical.LoadAsync(featureFile, module, entity, idSelector, ct);

    public async Task<CanonicalCollectionPage<T>> ListPageAsync<T>(
        string featureFile, string module, string entity, Func<T, string> idSelector,
        int offset = 0, int pageSize = 30, string? minimumModifiedUtc = null,
        CancellationToken ct = default) =>
        await canonical.LoadPageAsync(featureFile, module, entity, idSelector,
            offset, pageSize, minimumModifiedUtc, ct);

    /// <summary>
    /// Saves complete or incomplete drafts alike. The only required field is
    /// the stable identity; domain validation belongs to explicit user actions.
    /// </summary>
    public Task<CheckoutLease<string, T>> CheckoutAsync<T>(
        string module, string entity, string id, string borrower, CancellationToken ct = default)
        where T : class =>
        canonical.CheckoutAsync<T>(module, entity, id, borrower, ct);

    public Task<ReturnResult> ReturnAsync<T>(
        string module, string entity, CheckoutLease<string, T> lease, T updated,
        Func<T, string> idSelector, CancellationToken ct = default)
        where T : class =>
        canonical.ReturnAsync(module, entity, lease, updated, idSelector, ct);

    public ValueTask ReleaseWithoutChangesAsync<T>(CheckoutLease<string, T> lease)
        => canonical.ReleaseWithoutChangesAsync(lease);

    /// <summary>Creates one module-owned record through the shared CRUD boundary.</summary>
    public async Task<RecordSaveResult> CreateAsync<T>(
        string module, string entity, T record, Func<T, string> idSelector,
        CancellationToken ct = default)
        where T : class
    {
        var id = idSelector(record);
        if (string.IsNullOrWhiteSpace(id))
            return new(RecordSaveStatus.Failed, id ?? "", Error: "A stable record ID is required.");
        try
        {
            var result = await canonical.CreateAsync(module, entity, record, idSelector, ct);
            return result.Success
                ? new(RecordSaveStatus.Saved, id, result.NewVersionToken)
                : result.ConflictDetected
                    ? new(RecordSaveStatus.Conflict, id, Error: "A record with this ID already exists.")
                    : new(RecordSaveStatus.Failed, id, Error: "The canonical provider did not confirm record creation.");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (InvalidOperationException ex) when (ex.Message.Contains("turned off", StringComparison.OrdinalIgnoreCase))
        { return new(RecordSaveStatus.FeatureDisabled, id, Error: ex.Message); }
        catch (InvalidOperationException ex) when (ex.Message.Contains("not ready", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("authorize", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("connect", StringComparison.OrdinalIgnoreCase))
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
            var version = await canonical.SaveAsync(module, entity, record, id, expectedVersionToken, ct);
            return new(RecordSaveStatus.Saved, id, version);
        }
        catch (CanonicalConflictException ex)
        {
            return new(RecordSaveStatus.Conflict, id, Error: ex.Message);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("turned off", StringComparison.OrdinalIgnoreCase))
        {
            return new(RecordSaveStatus.FeatureDisabled, id, Error: ex.Message);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("not ready", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("authorize", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("connect", StringComparison.OrdinalIgnoreCase))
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
            await canonical.DeleteAsync(module, entity, id, expectedVersionToken, ct);
            return new(RecordSaveStatus.Saved, id, expectedVersionToken);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("turned off", StringComparison.OrdinalIgnoreCase))
        {
            return new(RecordSaveStatus.FeatureDisabled, id, Error: ex.Message);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("not ready", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("authorize", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("connect", StringComparison.OrdinalIgnoreCase))
        {
            return new(RecordSaveStatus.NotReady, id, Error: ex.Message);
        }
        catch (Exception ex)
        {
            return new(RecordSaveStatus.Failed, id, Error: ex.Message);
        }
    }
}
