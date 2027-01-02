using Microsoft.AspNetCore.Components;
using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>Blazor base for components that borrow canonical records. Every checkout is registered and released when the component is disposed.</summary>
public abstract class CanonicalComponentBase : ComponentBase, IDisposable, IAsyncDisposable
{
    private readonly List<(Guid Id, Func<ValueTask> Release)> releaseActions = [];
    private readonly Dictionary<Guid, Guid> leaseRegistrations = [];
    private bool disposed;
    private Task? releaseTask;

    protected Guid TrackLease(Func<ValueTask> releaseWithoutChanges)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var id = Guid.NewGuid();
        releaseActions.Add((id, releaseWithoutChanges));
        return id;
    }

    protected void ForgetLease(Guid id) => releaseActions.RemoveAll(x => x.Id == id);

    protected async Task<CheckoutLease<TKey, TItem>> BorrowAsync<TKey, TItem>(
        ICanonicalHome<TKey, TItem> home, TKey id, string borrowerComponent,
        CancellationToken ct = default) where TKey : notnull
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var lease = await home.CheckoutAsync(id, borrowerComponent, ct);
        leaseRegistrations[lease.LeaseId] = TrackLease(() => home.ReleaseWithoutChangesAsync(lease));
        return lease;
    }

    protected async ValueTask<ReturnResult> ReturnBorrowedAsync<TKey, TItem>(
        ICanonicalHome<TKey, TItem> home, CheckoutLease<TKey, TItem> lease, TItem updated,
        CancellationToken ct = default) where TKey : notnull
    {
        try { return await home.ReturnAsync(lease, updated, ct); }
        finally { ForgetLeaseFor(lease.LeaseId); }
    }

    protected async ValueTask ReleaseBorrowedAsync<TKey, TItem>(
        ICanonicalHome<TKey, TItem> home, CheckoutLease<TKey, TItem> lease) where TKey : notnull
    {
        try { await home.ReleaseWithoutChangesAsync(lease); }
        finally { ForgetLeaseFor(lease.LeaseId); }
    }

    private void ForgetLeaseFor(Guid leaseId)
    {
        if (leaseRegistrations.Remove(leaseId, out var registration))
            ForgetLease(registration);
    }

    public virtual void Dispose()
    {
        if (disposed) return;
        disposed = true;

        // Lease release is cleanup-only work. Never synchronously block the Blazor
        // renderer while a provider/Data Source performs asynchronous I/O.
        releaseTask = ReleaseAllAsync();
        GC.SuppressFinalize(this);
    }

    public virtual async ValueTask DisposeAsync()
    {
        // Dispatch through the virtual sync hook so derived pages can detach their
        // own timers/events, then await the canonical lease cleanup started by base.
        Dispose();
        if (releaseTask is not null)
            await releaseTask.ConfigureAwait(false);
    }

    private async Task ReleaseAllAsync()
    {
        for (var i = releaseActions.Count - 1; i >= 0; i--)
        {
            try { await releaseActions[i].Release(); }
            catch (Exception) { /* Continue releasing remaining leases during teardown. */ }
        }
        releaseActions.Clear();
        leaseRegistrations.Clear();
    }
}
