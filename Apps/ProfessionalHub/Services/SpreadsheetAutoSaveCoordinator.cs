namespace ProfessionalHub.Services;

/// <summary>
/// Debounces workbook edits and serializes writes. A queued user save is allowed
/// to finish even when its owning page is disposed during navigation.
/// </summary>
public sealed class SpreadsheetAutoSaveCoordinator : IDisposable
{
    private readonly SemaphoreSlim saveGate = new(1, 1);
    private readonly object stateGate = new();
    private CancellationTokenSource? pending;
    private Task? pendingTask;
    private Func<Task>? pendingSave;
    private int generation;
    private bool disposed;

    public string Status { get; private set; } = "Changes save automatically when you leave a cell.";
    public event Action<string>? StatusChanged;

    public void Queue(Func<Task> save)
    {
        ArgumentNullException.ThrowIfNull(save);
        CancellationTokenSource next;
        CancellationTokenSource? previous;
        int version;

        lock (stateGate)
        {
            if (disposed) return;
            version = ++generation;
            next = new CancellationTokenSource();
            previous = pending;
            pending = next;
            pendingSave = save;
            pendingTask = SaveAfterPauseAsync(save, next, version);
        }

        // Cancel only the previous debounce. A save that already owns the gate
        // completes before this newer snapshot is written.
        previous?.Cancel();
        SetStatus("Unsaved edits · saving shortly");
    }

    private async Task SaveAfterPauseAsync(Func<Task> save, CancellationTokenSource source, int version)
    {
        try
        {
            await Task.Delay(650, source.Token).ConfigureAwait(false);
            await saveGate.WaitAsync(source.Token).ConfigureAwait(false);
            try
            {
                bool shouldRun;
                lock (stateGate)
                {
                    shouldRun = ReferenceEquals(pending, source);
                    if (shouldRun) pendingSave = null; // The task now owns the save.
                }
                if (!shouldRun) return;

                SetStatus("Saving changes…");
                await save().ConfigureAwait(false);
                if (version == Volatile.Read(ref generation))
                    SetStatus("All changes saved automatically");
            }
            finally
            {
                saveGate.Release();
            }
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested) { }
        catch
        {
            if (version == Volatile.Read(ref generation))
                SetStatus("Could not save · your edits remain in the sheet");
        }
        finally
        {
            lock (stateGate)
            {
                if (ReferenceEquals(pending, source))
                {
                    pending = null;
                    pendingSave = null;
                    pendingTask = null;
                }
            }
            source.Dispose();
        }
    }

    /// <summary>
    /// Completes the latest queued write immediately and waits for any write that
    /// has already started. Call this before releasing module record edit leases.
    /// </summary>
    public async Task FlushAsync()
    {
        CancellationTokenSource? source;
        Task? task;
        Func<Task>? save;
        lock (stateGate)
        {
            source = pending;
            task = pendingTask;
            save = pendingSave;
            pending = null;
            pendingTask = null;
            pendingSave = null;
        }

        source?.Cancel();
        if (task is not null)
        {
            try { await task.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }

        if (save is null) return;
        await saveGate.WaitAsync().ConfigureAwait(false);
        try
        {
            SetStatus("Saving changes…");
            await save().ConfigureAwait(false);
            SetStatus("All changes saved automatically");
        }
        catch
        {
            SetStatus("Could not save · your edits remain in the sheet");
        }
        finally
        {
            saveGate.Release();
        }
    }

    private void SetStatus(string value)
    {
        Action<string>? handler;
        lock (stateGate)
        {
            Status = value;
            handler = disposed ? null : StatusChanged;
        }
        handler?.Invoke(value);
    }

    public void Dispose()
    {
        lock (stateGate)
        {
            if (disposed) return;
            disposed = true;
            // Deliberately do not cancel the pending debounce: navigation must
            // not discard the user's last edit. The callback is simply detached.
            StatusChanged = null;
        }
    }
}