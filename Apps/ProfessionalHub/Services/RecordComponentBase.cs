using Microsoft.AspNetCore.Components;
using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>Tracks module-record checkout leases and releases them safely when a component is disposed.</summary>
public abstract class RecordComponentBase : ComponentBase, IDisposable, IAsyncDisposable
{
    private readonly List<(Guid Id, Func<ValueTask> Release)> releaseActions = [];
    private readonly Dictionary<Guid, Guid> leaseRegistrations = [];
    private bool disposed;
    private Task? releaseTask;
    protected Guid TrackLease(Func<ValueTask> release)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var id=Guid.NewGuid(); releaseActions.Add((id,release)); return id;
    }
    protected void ForgetLease(Guid id)=>releaseActions.RemoveAll(x=>x.Id==id);
    protected async Task<CheckoutLease<string,T>> CheckoutRecordAsync<T>(ModuleRecordRepository records,string module,string entity,string id,string borrower,CancellationToken ct=default) where T:class
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        var lease=await records.CheckoutAsync<T>(module,entity,id,borrower,ct);
        leaseRegistrations[lease.LeaseId]=TrackLease(()=>records.ReleaseWithoutChangesAsync(lease));
        return lease;
    }
    protected async Task<ReturnResult> ReturnRecordAsync<T>(ModuleRecordRepository records,string module,string entity,CheckoutLease<string,T> lease,T updated,Func<T,string> idSelector,CancellationToken ct=default) where T:class
    {
        try{return await records.ReturnAsync(module,entity,lease,updated,idSelector,ct);}
        finally{if(leaseRegistrations.Remove(lease.LeaseId,out var id))ForgetLease(id);}
    }
    protected async Task ReleaseRecordAsync<T>(ModuleRecordRepository records,CheckoutLease<string,T> lease) where T:class
    {
        try{await records.ReleaseWithoutChangesAsync(lease);}
        finally{if(leaseRegistrations.Remove(lease.LeaseId,out var id))ForgetLease(id);}
    }
    public virtual void Dispose()
    {
        if(disposed)return;disposed=true;releaseTask=ReleaseAllAsync();GC.SuppressFinalize(this);
    }
    public virtual async ValueTask DisposeAsync(){Dispose();if(releaseTask is not null)await releaseTask.ConfigureAwait(false);}
    private async Task ReleaseAllAsync()
    {
        for(var i=releaseActions.Count-1;i>=0;i--){try{await releaseActions[i].Release();}catch(Exception){}}
        releaseActions.Clear();leaseRegistrations.Clear();
    }
}