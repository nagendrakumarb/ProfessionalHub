namespace ProfessionalHub.Services;

/// <summary>Debounces workbook edits and serializes writes so spreadsheet typing never waits on storage.</summary>
public sealed class SpreadsheetAutoSaveCoordinator : IDisposable
{
    private readonly SemaphoreSlim saveGate = new(1, 1);
    private CancellationTokenSource? pending;
    private int generation;
    private bool disposed;

    public string Status { get; private set; } = "Changes save automatically when you leave a cell.";
    public event Action<string>? StatusChanged;

    public void Queue(Func<Task> save)
    {
        if (disposed) return;
        var version = Interlocked.Increment(ref generation);
        var next = new CancellationTokenSource();
        var previous = Interlocked.Exchange(ref pending, next);
        previous?.Cancel();
        previous?.Dispose();
        SetStatus("Unsaved edits · saving shortly");
        _ = SaveAfterPauseAsync(save, next.Token, version);
    }

    private async Task SaveAfterPauseAsync(Func<Task> save, CancellationToken cancellationToken, int version)
    {
        try
        {
            await Task.Delay(650, cancellationToken);
            await saveGate.WaitAsync(cancellationToken);
            try
            {
                SetStatus("Saving changes…");
                await save();
                if (version == Volatile.Read(ref generation)) SetStatus("All changes saved automatically");
            }
            finally { saveGate.Release(); }
        }
        catch (OperationCanceledException) { }
        catch { if (version == Volatile.Read(ref generation)) SetStatus("Could not save · your edits remain in the sheet"); }
    }

    private void SetStatus(string value) { Status = value; StatusChanged?.Invoke(value); }

    public void Dispose()
    {
        disposed = true;
        // A debounced write already queued by the user must survive route navigation.
    }
}
