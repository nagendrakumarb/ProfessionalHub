using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace ProfessionalHub.Services;

/// <summary>Independent, scoped blocking-progress lifecycle for long-running UI operations.</summary>
public sealed class GlobalProgressService
{
    public event Action? Changed;
    public bool IsVisible { get; private set; }
    public string Message { get; private set; } = "Processing your request…";
    public string Label { get; private set; } = "Processing";
    public double? Percent { get; private set; }

    public void Show(string message, string label = "Processing")
    {
        Message = string.IsNullOrWhiteSpace(message) ? "Processing your request…" : message;
        Label = string.IsNullOrWhiteSpace(label) ? "Processing" : label;
        Percent = null; IsVisible = true; Changed?.Invoke();
    }
    public void Report(string message, double? percent = null)
    {
        if (!IsVisible) Show(message);
        Message = message;
        Percent = percent is null ? null : Math.Clamp(percent.Value, 0, 100);
        Changed?.Invoke();
    }
    public void Hide() { IsVisible = false; Percent = null; Changed?.Invoke(); }

    public async Task RunAsync(Func<Task> operation, string message, string label = "Processing")
    {
        Show(message, label);
        try { await operation(); }
        finally { Hide(); }
    }

    public async Task<T> RunAsync<T>(Func<Task<T>> operation, string message, string label = "Processing")
    {
        Show(message, label);
        try { return await operation(); }
        finally { Hide(); }
    }
}

/// <summary>Thin reusable wrapper around the independent top-right toast host.</summary>
public sealed class GlobalToastService(IJSRuntime js)
{
    public ValueTask ShowAsync(string message, string type = "info") =>
        js.InvokeVoidAsync("professionalHub.toast.show", message, type);
    public ValueTask SuccessAsync(string message) => ShowAsync(message, "success");
    public ValueTask ErrorAsync(string message) => ShowAsync(message, "error");
    public ValueTask WarningAsync(string message) => ShowAsync(message, "warning");
    public ValueTask InfoAsync(string message) => ShowAsync(message, "info");
}
