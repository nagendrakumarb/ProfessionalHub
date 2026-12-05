using Microsoft.AspNetCore.Components;

namespace ProfessionalHub.Services;

/// <summary>Blazor base for components that borrow canonical records. Register lease release actions as soon as a checkout succeeds.</summary>
public abstract class CanonicalComponentBase : ComponentBase, IAsyncDisposable
{
    private readonly List<(Guid Id, Func<ValueTask> Release)> releaseActions = [];
    protected Guid TrackLease(Func<ValueTask> releaseWithoutChanges)
    {
        var id=Guid.NewGuid();releaseActions.Add((id,releaseWithoutChanges));return id;
    }
    protected void ForgetLease(Guid id) => releaseActions.RemoveAll(x=>x.Id==id);

    public async ValueTask DisposeAsync()
    {
        for (var i = releaseActions.Count - 1; i >= 0; i--)
            try { await releaseActions[i].Release(); } catch (Exception) { /* Continue releasing remaining leases during teardown. */ }
        releaseActions.Clear();
    }
}
