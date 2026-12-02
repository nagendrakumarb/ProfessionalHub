using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media;
using Avalonia.Threading;

namespace OpenExamSuite.Creator.Services;

public sealed class ToastItem : INotifyPropertyChanged
{
    public string Message { get; }
    public bool IsWarning { get; }
    public IBrush BackgroundBrush => IsWarning ? Brush("#FEF3C7") : Brush("#DCFCE7");
    public IBrush ForegroundBrush => IsWarning ? Brush("#854D0E") : Brush("#166534");
    public IBrush BorderBrush => IsWarning ? Brush("#FCD34D") : Brush("#86EFAC");
    public double Opacity => IsLeaving ? 0 : 1;
    private bool IsLeaving { get; set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ToastItem(string message, bool isWarning = false)
    {
        Message = message;
        IsWarning = isWarning;
    }

    internal void BeginLeaving()
    {
        IsLeaving = true;
        OnPropertyChanged(nameof(Opacity));
    }

    private static IBrush Brush(string color) => new SolidColorBrush(Color.Parse(color));
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public interface IToastService
{
    void Show(string message);
    void ShowWarning(string message);
}

public sealed class ToastService : IToastService
{
    private readonly ObservableCollection<ToastItem> _toasts = [];

    public ObservableCollection<ToastItem> Toasts => _toasts;

    public void Show(string message) => Post(new ToastItem(message));

    public void ShowWarning(string message) => Post(new ToastItem(message, true));

    public void Dismiss(ToastItem item) => Dispatcher.UIThread.Post(() => _toasts.Remove(item));

    private void Post(ToastItem item)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _toasts.Add(item);
            _ = DismissAfterDelay(item);
        });
    }

    private async Task DismissAfterDelay(ToastItem item)
    {
        await Task.Delay(4000);
        Dispatcher.UIThread.Post(item.BeginLeaving);
        await Task.Delay(300);
        Dispatcher.UIThread.Post(() => _toasts.Remove(item));
    }
}
