using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Creator.ViewModels;
using OpenExamSuite.Creator.Engine.Services;

namespace OpenExamSuite.Creator.Views.Dialogs;

public partial class TaskCenterWindow : Window
{
    private readonly ObservableCollection<TaskCenterQuestionItem> _records;
    private readonly ObservableCollection<string> _activity = [];
    private readonly Action _stop;
    private readonly Action _importReviewed;
    private readonly Action _resume;
    private readonly Action _persist;
    private bool _buildingEditor;
    private readonly List<Bitmap> _editorBitmaps = [];
    private readonly string _diagnosticRunId = Guid.NewGuid().ToString("N");
    private readonly DiagnosticEventLog _diagnosticLog;
    private string _lastTaskStatus = "Task Center opened";
    private string _lastTaskDetail = string.Empty;
    private string _lastElapsed = string.Empty;
    private bool _lastTaskRunning;

    public TaskCenterWindow()
        : this(new ObservableCollection<TaskCenterQuestionItem>(), static () => { }, static () => { }, static () => { }, static () => { })
    {
    }

    public TaskCenterWindow(
        ObservableCollection<TaskCenterQuestionItem> records,
        Action stop, Action importReviewed, Action resume, Action persist)
        : this(records, stop, importReviewed, resume, persist, null) { }

    internal TaskCenterWindow(
        ObservableCollection<TaskCenterQuestionItem> records,
        Action stop,
        Action importReviewed,
        Action resume,
        Action persist,
        DiagnosticEventLog? diagnosticLog)
    {
        InitializeComponent();
        _diagnosticLog = diagnosticLog ?? new DiagnosticEventLog();
        _records = records;
        _stop = stop;
        _importReviewed = importReviewed;
        _resume = resume;
        _persist = persist;
        _records.CollectionChanged += (_, args) =>
        {
            if (args.OldItems is not null)
                foreach (TaskCenterQuestionItem item in args.OldItems)
                    item.PropertyChanged -= ReviewItem_PropertyChanged;
            if (args.NewItems is not null)
                foreach (TaskCenterQuestionItem item in args.NewItems)
                    item.PropertyChanged += ReviewItem_PropertyChanged;
            RefreshQuestionList();
        };
        foreach (var item in _records)
            item.PropertyChanged += ReviewItem_PropertyChanged;
        Closing += (_, _) => _persist();
        ActivityList.ItemsSource = _activity;
        RefreshQuestionList();
    }

    public void AddActivity(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        var activityScroll = ActivityList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        var followLatest = activityScroll is null
            || activityScroll.Offset.Y >= activityScroll.Extent.Height - activityScroll.Viewport.Height - 24;
        _activity.Add($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}");
        if (followLatest)
            ActivityList.ScrollIntoView(_activity[^1]);
    }

    /// <summary>Queue the exact extractor event for ordered background persistence.</summary>
    public void AddDiagnosticEvent(string? rawJson) => _diagnosticLog.Append(rawJson);

    public void RestoreActivity(IEnumerable<string> entries)
    {
        _activity.Clear();
        foreach (var entry in entries)
        {
            if (!string.IsNullOrWhiteSpace(entry))
                _activity.Add(entry);
        }
        if (_activity.Count > 0)
        {
            var latest = _activity[^1];
            Avalonia.Threading.Dispatcher.UIThread.Post(() => ActivityList.ScrollIntoView(latest));
        }
    }

    public void UpdateTask(bool running, string status, string detail, string elapsed, double? percent = null, bool indeterminate = true, bool canResume = false)
    {
        _lastTaskRunning = running;
        _lastTaskStatus = status;
        _lastTaskDetail = detail;
        _lastElapsed = elapsed;
        TaskStatus.Text = string.IsNullOrWhiteSpace(status)
            ? running ? "Processing document..." : "No active processing task."
            : status;
        TaskDetail.Text = detail;
        TaskElapsed.Text = elapsed;
        TaskProgress.IsVisible = running;
        TaskProgress.IsIndeterminate = running && (indeterminate || !percent.HasValue);
        TaskProgress.Value = percent.HasValue ? Math.Clamp(percent.Value, 0, 100) : 0;
        ResumeButton.IsVisible = canResume;
        StopButton.IsVisible = running;
    }

    private void ReviewItem_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TaskCenterQuestionItem.Status) or nameof(TaskCenterQuestionItem.IsSelected))
            RefreshQuestionList();
    }

    private void RefreshQuestionList()
    {
        var selected = QuestionList.SelectedItem as TaskCenterQuestionItem;
        QuestionList.Items.Clear();
        foreach (var item in _records)
            QuestionList.Items.Add(item);
        QuestionCount.Text = $"{_records.Count} questions · {_records.Count(x => x.Status == TaskCenterQuestionStatus.Reviewed)} reviewed · {_records.Count(x => x.Status == TaskCenterQuestionStatus.Imported)} imported";
        if (selected is not null)
            QuestionList.SelectedItem = selected;
        else if (_records.Count > 0 && QuestionList.SelectedItem is null)
            QuestionList.SelectedIndex = 0;
    }

    private void QuestionList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (QuestionList.SelectedItem is TaskCenterQuestionItem item)
            BuildEditor(item);
        else
            EditorHost.Children.Clear();
    }

    private void BuildEditor(TaskCenterQuestionItem item)
    {
        _buildingEditor = true;
        EditorHost.Children.Clear();
        foreach (var bitmap in _editorBitmaps)
            bitmap.Dispose();
        _editorBitmaps.Clear();
        AddHeading($"Question {item.Record.Ordinal} · {item.Status}");
        AddLabel($"Representation: {item.Record.Representation}");
        if (!string.IsNullOrWhiteSpace(item.Record.BoundaryConfidence))
            AddValue($"Boundary confidence: {item.Record.BoundaryConfidence}");
        foreach (var reason in item.Record.ReviewReasons)
            AddValue($"Review reason: {reason}");
        AddLabel("Original Python extraction — read-only source data");
        AddValue("This is what the document-intelligence engine actually returned. It is separate from the editable question below; review corrections do not overwrite the original extraction.");
        AddLabel("Python extracted text");
        AddValue(item.Record.Text);
        AddLabel("Python extracted options");
        AddValue(item.Record.Options.Count == 0 ? "No options returned" : string.Join(Environment.NewLine, item.Record.Options));
        AddLabel("Python extracted answers");
        AddValue(item.Record.Answers.Count == 0 ? "No answers returned" : string.Join(Environment.NewLine, item.Record.Answers));
        AddLabel("Python extracted explanations");
        AddValue(item.Record.Explanations.Count == 0 ? "No explanations returned" : string.Join(Environment.NewLine, item.Record.Explanations));
        AddLabel("Python image assets");
        AddValue(item.Record.Images.Count == 0
            ? "No image assets returned"
            : string.Join(Environment.NewLine, item.Record.Images.Select((image, index) =>
                $"Image {index + 1}: {image.Target}; page {image.SourcePage?.ToString() ?? "unknown"}; region {image.SourceRegion ?? "unknown"}; {image.Data.Length:N0} bytes")));
        if (!string.IsNullOrWhiteSpace(item.Record.RawJson))
        {
            try
            {
                var rawNode = JsonNode.Parse(item.Record.RawJson);
                SanitizeBinaryPayloads(rawNode);
                var rawView = new TextBox
                {
                    Text = rawNode?.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) ?? item.Record.RawJson,
                    IsReadOnly = true,
                    AcceptsReturn = true,
                    TextWrapping = Avalonia.Media.TextWrapping.NoWrap,
                    MinHeight = 150,
                    MaxHeight = 320,
                    FontFamily = new Avalonia.Media.FontFamily("Consolas"),
                    VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Top
                };
                EditorHost.Children.Add(new Expander
                {
                    Header = "Complete original Python record (technical details)",
                    IsExpanded = false,
                    Content = new Border
                    {
                        Padding = new Avalonia.Thickness(6),
                        Child = new ScrollViewer
                        {
                            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                            Content = rawView
                        }
                    }
                });
            }
            catch (JsonException)
            {
                AddValue("The original Python payload was retained, but could not be formatted for display.");
            }
        }
        AddLabel("Creator review and corrections");
        AddLabel("Source");
        AddValue(item.Record.SourceLocation);
        AddLabel("Question");
        AddEditor(item.Draft.Text, value => item.Draft.Text = value, 110);
        if (item.Draft.Images.Count > 0)
        {
            AddLabel($"Original visual retained ({item.Draft.Images.Count})");
            foreach (var visual in item.Draft.Images)
            {
                try
                {
                    using var stream = new MemoryStream(visual.Data);
                    var bitmap = new Bitmap(stream);
                    _editorBitmaps.Add(bitmap);
                    EditorHost.Children.Add(new Border
                    {
                        Padding = new Avalonia.Thickness(6),
                        BorderThickness = new Avalonia.Thickness(1),
                        BorderBrush = Avalonia.Media.Brushes.Gray,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Child = new Image
                        {
                            Source = bitmap,
                            Stretch = Avalonia.Media.Stretch.Uniform,
                            MaxWidth = 640,
                            MaxHeight = 420
                        }
                    });
                    var sourceDetails = new List<string>();
                    if (visual.SourcePage.HasValue)
                        sourceDetails.Add($"Page {visual.SourcePage.Value}");
                    if (!string.IsNullOrWhiteSpace(visual.SourceRegion))
                        sourceDetails.Add($"Region {visual.SourceRegion}");
                    if (sourceDetails.Count > 0)
                        AddValue(string.Join(" · ", sourceDetails));
                    if (!string.IsNullOrWhiteSpace(visual.NearbyText))
                        AddValue($"Nearby source text: {visual.NearbyText}");
                }
                catch (Exception)
                {
                    AddValue("Original visual was retained, but its preview could not be decoded.");
                }
            }
        }
        else if (string.IsNullOrWhiteSpace(item.Draft.Text))
        {
            AddValue("No question text was extracted. Review the source visual or add the question wording.");
        }
        AddLabel("Topic");
        AddEditor(item.Draft.Topic, value => item.Draft.Topic = value, 36);
        AddLabel("Options (one per line; optional A./B. prefixes)");
        var optionText = string.Join(Environment.NewLine, item.Draft.Options.Select(option => $"{option.Key}. {option.Text}"));
        AddEditor(optionText, value =>
        {
            item.Draft.Options.Clear();
            var index = 0;
            foreach (var line in value.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var trimmed = line.Trim();
                if (trimmed.Length == 0) continue;
                var key = ((char)('A' + index)).ToString();
                var dot = trimmed.IndexOf('.');
                if (dot > 0 && dot <= 2 && char.IsLetter(trimmed[0]))
                {
                    key = trimmed[..dot].Trim().ToUpperInvariant();
                    trimmed = trimmed[(dot + 1)..].Trim();
                }
                item.Draft.Options.Add((key, trimmed));
                index++;
            }
        }, 110);
        AddLabel("Answer");
        AddEditor(item.Draft.Answer, value => item.Draft.Answer = value, 45);
        AddLabel("Explanation");
        AddEditor(item.Draft.Explanation, value => item.Draft.Explanation = value, 90);
        AddLabel("Review");
        var review = new CheckBox { Content = "Requires human review", IsChecked = item.Draft.RequiresHumanReview };
        review.IsCheckedChanged += (_, _) => { item.Draft.RequiresHumanReview = review.IsChecked == true; _persist(); };
        EditorHost.Children.Add(review);
        var selected = new CheckBox { Content = "Include in reviewed import", IsChecked = item.IsSelected };
        selected.IsCheckedChanged += (_, _) => { item.IsSelected = selected.IsChecked == true; _persist(); };
        EditorHost.Children.Add(selected);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var mark = new Button { Content = "Mark reviewed", IsEnabled = item.Status != TaskCenterQuestionStatus.Imported };
        mark.Click += (_, _) =>
        {
            item.Status = TaskCenterQuestionStatus.Reviewed;
            _persist();
            RefreshQuestionList();
            BuildEditor(item);
        };
        buttons.Children.Add(mark);
        EditorHost.Children.Add(buttons);
        _buildingEditor = false;
    }


    private static void SanitizeBinaryPayloads(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            foreach (var pair in obj.ToList())
            {
                if (string.Equals(pair.Key, "data_base64", StringComparison.OrdinalIgnoreCase))
                    obj[pair.Key] = "[binary image bytes retained and displayed in the visual preview]";
                else
                    SanitizeBinaryPayloads(pair.Value);
            }
        }
        else if (node is JsonArray array)
        {
            foreach (var child in array)
                SanitizeBinaryPayloads(child);
        }
    }

    private void AddHeading(string text) => EditorHost.Children.Add(new TextBlock { Text = text, FontSize = 18, FontWeight = Avalonia.Media.FontWeight.SemiBold });
    private void AddLabel(string text) => EditorHost.Children.Add(new TextBlock { Text = text, FontWeight = Avalonia.Media.FontWeight.SemiBold, Margin = new Avalonia.Thickness(0, 7, 0, 0) });
    private void AddValue(string text) => EditorHost.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(text) ? "Not supplied" : text, TextWrapping = Avalonia.Media.TextWrapping.Wrap });

    private void AddEditor(string value, Action<string> update, double height)
    {
        var editor = new TextBox { Text = value, AcceptsReturn = true, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MinHeight = height, VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Top };
        editor.TextChanged += (_, _) => { if (!_buildingEditor) { update(editor.Text ?? string.Empty); _persist(); } };
        EditorHost.Children.Add(editor);
    }


    private async void ExportDiagnostics_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            var diagnostic = await _diagnosticLog.SnapshotAsync();
            var snapshot = new
            {
                schemaVersion = 1,
                diagnosticRunId = _diagnosticRunId,
                exportedAtUtc = DateTimeOffset.UtcNow,
                application = "OpenExamSuite Creator",
                task = new { running = _lastTaskRunning, status = _lastTaskStatus, detail = _lastTaskDetail, elapsed = _lastElapsed },
                activity = _activity.ToArray(),
                rawExtractionEventLog = _diagnosticLog.LogPath,
                rawExtractionEventCount = diagnostic.Events.Length,
                rawExtractionEvents = diagnostic.Events,
                rawExtractionIntegrity = new
                {
                    capturedPages = diagnostic.CapturedPages,
                    missingPages = diagnostic.MissingPages,
                    serializationFailedPages = diagnostic.SerializationFailedPages,
                    persistenceErrors = diagnostic.Errors
                },
                questionCounts = new
                {
                    total = _records.Count,
                    reviewed = _records.Count(x => x.Status == TaskCenterQuestionStatus.Reviewed),
                    imported = _records.Count(x => x.Status == TaskCenterQuestionStatus.Imported),
                    requiringReview = _records.Count(x => x.Draft.RequiresHumanReview)
                },
                questions = _records.Select(x => new
                {
                    ordinal = x.Record.Ordinal,
                    status = x.Status.ToString(),
                    representation = x.Record.Representation,
                    sourceLocation = x.Record.SourceLocation,
                    boundaryConfidence = x.Record.BoundaryConfidence,
                    reviewReasons = x.Record.ReviewReasons,
                    selectedForImport = x.IsSelected,
                    requiresHumanReview = x.Draft.RequiresHumanReview,
                    // Raw extraction is kept separate from user-edited review fields.
                    rawText = x.Record.Text,
                    rawOptions = x.Record.Options,
                    rawAnswers = x.Record.Answers,
                    rawExplanations = x.Record.Explanations,
                    rawJson = x.Record.RawJson,
                    rawImages = x.Record.Images.Select(image => new
                    {
                        target = image.Target.ToString(),
                        optionKey = image.OptionKey,
                        sourcePage = image.SourcePage,
                        sourceRegion = image.SourceRegion,
                        byteLength = image.Data.Length,
                        dataBase64 = Convert.ToBase64String(image.Data)
                    }).ToArray(),
                    editedDraft = new
                    {
                        text = x.Draft.Text,
                        options = x.Draft.Options.Select(option => new { key = option.Key, text = option.Text }).ToArray(),
                        answer = x.Draft.Answer,
                        explanation = x.Draft.Explanation
                    },
                    imageCount = x.Draft.Images.Count
                }).ToArray()
            };
            var file = await StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
            {
                Title = "Export Creator diagnostics",
                SuggestedFileName = $"creator-diagnostics-{_diagnosticRunId[..8]}-{DateTime.Now:yyyyMMdd-HHmmss}.json",
                DefaultExtension = "json",
                FileTypeChoices = [new Avalonia.Platform.Storage.FilePickerFileType("JSON diagnostics") { Patterns = ["*.json"] }]
            });
            if (file is null) return;
            await using var stream = await file.OpenWriteAsync();
            await JsonSerializer.SerializeAsync(stream, snapshot, new JsonSerializerOptions { WriteIndented = true });
            AddActivity($"DIAGNOSTICS EXPORTED: {file.Name} · Run ID {_diagnosticRunId}");
        }
        catch (Exception exception)
        {
            AddActivity($"DIAGNOSTICS EXPORT FAILED: {exception.GetType().Name}: {exception.Message}");
        }
    }

    private void Stop_Click(object? sender, RoutedEventArgs e) => _stop();
    private void Resume_Click(object? sender, RoutedEventArgs e) => _resume();
    private void Import_Click(object? sender, RoutedEventArgs e) => _importReviewed();
}
