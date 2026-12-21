using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using OpenExamSuite.Creator.Services;

namespace OpenExamSuite.Creator.Views.Dialogs;

public partial class TaskCenterWindow : Window
{
    private readonly Action _stop;

    public TaskCenterWindow(ObservableCollection<DocumentImportRecord> records, Action stop)
    {
        InitializeComponent();
        _stop = stop;
        CompletedQuestions.ItemsSource = records;
        QuestionCount.Text = $"{records.Count} completed question(s)";
        records.CollectionChanged += (_, _) => QuestionCount.Text = $"{records.Count} completed question(s)";
    }

    public void UpdateTask(bool running, string status, string detail, string elapsed, double? percent = null, bool indeterminate = true)
    {
        TaskStatus.Text = string.IsNullOrWhiteSpace(status)
            ? running ? "Processing document..." : "No active processing task."
            : status;
        TaskDetail.Text = detail;
        TaskElapsed.Text = elapsed;
        TaskProgress.IsVisible = running;
        TaskProgress.IsIndeterminate = running && (indeterminate || !percent.HasValue);
        TaskProgress.Value = percent.HasValue ? Math.Clamp(percent.Value, 0, 100) : 0;
    }

    private void Stop_Click(object? sender, RoutedEventArgs e) => _stop();
}
