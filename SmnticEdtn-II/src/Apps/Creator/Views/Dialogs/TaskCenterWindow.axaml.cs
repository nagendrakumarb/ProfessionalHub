using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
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
    private readonly ObservableCollection<ActivityLogItem> _activity = [];
    private readonly Action _stop;
    private readonly Func<Task> _importReviewed;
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
    private bool _editorExpanded;
    private WindowState _previousWindowState = WindowState.Normal;

    public TaskCenterWindow()
        : this(new ObservableCollection<TaskCenterQuestionItem>(), static () => { }, static () => Task.CompletedTask, static () => { }, static () => { })
    {
    }

    public TaskCenterWindow(
        ObservableCollection<TaskCenterQuestionItem> records,
        Action stop, Func<Task> importReviewed, Action resume, Action persist)
        : this(records, stop, importReviewed, resume, persist, null) { }

    internal TaskCenterWindow(
        ObservableCollection<TaskCenterQuestionItem> records,
        Action stop,
        Func<Task> importReviewed,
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
        TaskTabs.SelectionChanged += (_, _) =>
        {
            if (TaskTabs.SelectedIndex == 0)
            {
                ClearSelectionButton.Content = "Clear selected activity";
                UpdateActivitySelectionCount();
            }
            else
            {
                ClearSelectionButton.Content = "Clear selection";
                RefreshQuestionList();
            }
        };
        RefreshQuestionList();
    }

    public void AddActivity(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        var activityScroll = ActivityList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        var followLatest = activityScroll is null
            || activityScroll.Offset.Y >= activityScroll.Extent.Height - activityScroll.Viewport.Height - 24;
        var entry = new ActivityLogItem($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}");
        _activity.Add(entry);
        if (followLatest)
            ActivityList.ScrollIntoView(entry);
    }

    /// <summary>Queue the exact extractor event for ordered background persistence.</summary>
    public void AddDiagnosticEvent(string? rawJson) => _diagnosticLog.Append(rawJson);

    public void RestoreActivity(IEnumerable<string> entries)
    {
        _activity.Clear();
        foreach (var entry in entries)
        {
            if (!string.IsNullOrWhiteSpace(entry))
                _activity.Add(new ActivityLogItem(entry));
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

    public void ShowReviewQuestions()
    {
        if (_records.Count > 0)
            TaskTabs.SelectedIndex = 1;
    }

    private void RefreshQuestionList()
    {
        var selected = QuestionList.SelectedItem as TaskCenterQuestionItem;
        try { QuestionList.Items.Clear(); } catch(Exception ex) { }
        for (var index = 0; index < _records.Count; index++)
        {
            var item = _records[index];
            // The list position is the user-facing number. Source ordinals can
            // repeat across pages and must never be used as display numbering.
            item.DisplayNumber = index + 1;
            QuestionList.Items.Add(item);
        }

        QuestionCount.Text = $"{_records.Count} questions · {_records.Count(x => x.IsSelected)} selected · {_records.Count(x => x.Status == TaskCenterQuestionStatus.Reviewed)} reviewed · {_records.Count(x => x.Status == TaskCenterQuestionStatus.Imported)} imported";
        if (selected is not null)
            QuestionList.SelectedItem = selected;
        else if (_records.Count > 0 && QuestionList.SelectedItem is null)
            QuestionList.SelectedIndex = 0;
    }

    private void SelectAll_Click(object? sender, RoutedEventArgs e)
    {
        if (TaskTabs.SelectedIndex == 0)
        {
            foreach (var entry in _activity) entry.IsSelected = true;
            UpdateActivitySelectionCount();
            return;
        }

        foreach (var item in _records)
            item.IsSelected = true;
        _persist();
        RefreshQuestionList();
    }

    private void ClearSelection_Click(object? sender, RoutedEventArgs e)
    {
        if (TaskTabs.SelectedIndex == 0)
        {
            // In Live Activity, "Clear selection" means remove the checked
            // activity rows from the visible log, not merely uncheck them.
            var selectedEntries = _activity.Where(entry => entry.IsSelected).ToArray();
            foreach (var entry in selectedEntries)
                _activity.Remove(entry);
            UpdateActivitySelectionCount();
            return;
        }
        foreach (var item in _records) item.IsSelected = false;
        _persist();
        RefreshQuestionList();
    }

    private void UpdateActivitySelectionCount()
    {
        var selected = _activity.Count(entry => entry.IsSelected);
        QuestionCount.Text = $"{_activity.Count} activity entries · {selected} selected";
    }

    private sealed class ActivityLogItem(string text) : INotifyPropertyChanged
    {
        private bool _isSelected;
        public string Text { get; } = text;
        public bool IsSelected
        {
            get => _isSelected;
            set { if (_isSelected == value) return; _isSelected = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected))); }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    public async Task ResetForFreshRunAsync()
    {
        _activity.Clear();
        EditorHost.Children.Clear();
        QuestionList.SelectedItem = null;
        TaskTabs.SelectedIndex = 0;
        await _diagnosticLog.ClearAsync();
        AddActivity("Fresh extraction requested. Previous activity and review panels cleared.");
    }

    private void DeleteReviewQuestion_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem menuItem
            || menuItem.DataContext is not TaskCenterQuestionItem item)
            return;

        var wasSelected = ReferenceEquals(QuestionList.SelectedItem, item);
        var index = _records.IndexOf(item);
        if (index < 0) return;

        _records.Remove(item);
        if (wasSelected)
        {
            EditorHost.Children.Clear();
            QuestionList.SelectedItem = _records.Count == 0
                ? null
                : _records[Math.Min(index, _records.Count - 1)];
        }

        _persist();
        RefreshQuestionList();
        AddActivity($"Removed Question {item.DisplayNumber} from review. Other questions were not changed.");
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

        AddHeading($"Question {item.DisplayNumber}");
        AddValue(item.Status switch
        {
            TaskCenterQuestionStatus.NeedsReview => "Needs review",
            TaskCenterQuestionStatus.Reviewed => "Reviewed",
            TaskCenterQuestionStatus.Imported => "Imported",
            _ => "Extracted"
        });

        // Keep only concise provenance in the working view. Raw engine payloads,
        // confidence internals and empty extraction fields belong in diagnostics,
        // not in front of the person correcting the question.
        if (!string.IsNullOrWhiteSpace(item.Record.SourceLocation))
            AddValue($"Source: {item.Record.SourceLocation}");

        AddLabel("Question");
        AddEditor(item.Draft.Text, value => item.Draft.Text = value, 120,
            () => item.NotifyDraftChanged());

        if (item.Draft.Images.Count > 0)
        {
            AddLabel("Source visuals");
            foreach (var visual in item.Draft.Images
                         .GroupBy(image => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(image.Data)))
                         .Select(group => group.First()))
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
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Child = new Image
                        {
                            Source = bitmap,
                            Stretch = Avalonia.Media.Stretch.Uniform,
                            MaxWidth = 560,
                            MaxHeight = 360,
                            HorizontalAlignment = HorizontalAlignment.Left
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

                    // Keep image association editable: an extractor may preserve a
                    // decorative or ambiguous visual for review, but the user can
                    // explicitly detach it without losing the original diagnostic.
                    var removeVisual = new Button
                    {
                        Content = visual.Target == ImportImageTarget.Option
                            ? $"Remove option image ({visual.OptionKey ?? "?"})"
                            : "Remove unrelated visual",
                        Classes = { "quiet" },
                        HorizontalAlignment = HorizontalAlignment.Left
                    };
                    removeVisual.Click += (_, _) =>
                    {
                        item.Draft.Images.Remove(visual);
                        _persist();
                        BuildEditor(item);
                    };
                    EditorHost.Children.Add(removeVisual);
                }
                catch (Exception)
                {
                    // Invalid image payloads are not shown as broken thumbnails.
                }
            }
        }
        else
        {
            AddValue("No source visual was associated with this question.");
        }

        AddVisualUnderstanding(item);

        AddLabel("Topic");
        AddEditor(item.Draft.Topic, value => item.Draft.Topic = value, 38);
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
        AddEditor(item.Draft.Answer, value => item.Draft.Answer = value, 48);
        AddLabel("Explanation");
        AddEditor(item.Draft.Explanation, value => item.Draft.Explanation = value, 90);

        var review = new CheckBox
        {
            Content = "Flag for human review",
            IsChecked = item.Draft.RequiresHumanReview
        };
        review.IsCheckedChanged += (_, _) =>
        {
            item.Draft.RequiresHumanReview = review.IsChecked == true;
            _persist();
        };
        EditorHost.Children.Add(review);

        var selected = new CheckBox
        {
            Content = "Include in import",
            IsChecked = item.IsSelected
        };
        selected.IsCheckedChanged += (_, _) =>
        {
            item.IsSelected = selected.IsChecked == true;
            _persist();
        };
        EditorHost.Children.Add(selected);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var mark = new Button
        {
            Content = item.Status == TaskCenterQuestionStatus.Reviewed ? "Reviewed" : "Mark as reviewed",
            IsEnabled = item.Status != TaskCenterQuestionStatus.Imported
        };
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


    private void AddVisualUnderstanding(TaskCenterQuestionItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Record.RawJson))
            return;

        try
        {
            using var document = JsonDocument.Parse(item.Record.RawJson);
            var root = document.RootElement;
            var status = root.TryGetProperty("visual_analysis_status", out var statusValue)
                ? statusValue.GetString() ?? string.Empty
                : string.Empty;

            if (status == "failed")
            {
                AddLabel("Local visual understanding");
                var error = root.TryGetProperty("visual_analysis_error", out var errorValue)
                    ? errorValue.GetString()
                    : null;
                AddValue(string.IsNullOrWhiteSpace(error)
                    ? "Local visual analysis failed. Inspect the preserved source image manually."
                    : $"Local visual analysis failed: {error}");
                return;
            }

            if (status != "completed"
                || !root.TryGetProperty("visual_observations", out var observations)
                || observations.ValueKind != JsonValueKind.Array
                || observations.GetArrayLength() == 0)
                return;

            AddLabel("Local AI visual understanding · verify against the source");
            if (root.TryGetProperty("visual_representation", out var representation)
                && representation.ValueKind == JsonValueKind.String)
                AddValue($"Record representation: {representation.GetString()}");

            foreach (var observation in observations.EnumerateArray())
            {
                if (observation.TryGetProperty("source_page", out var page)
                    && page.ValueKind == JsonValueKind.Number
                    && page.TryGetInt32(out var pageNumber))
                    AddValue($"Visual from page {pageNumber}");

                if (observation.TryGetProperty("visual_description", out var description)
                    && description.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(description.GetString()))
                    AddValue(description.GetString()!);

                AddObservationLines(observation, "visible_text", "Visible text");
                AddObservationLines(observation, "relationships", "Visible relationship");
                AddObservationLines(observation, "ambiguity_notes", "Ambiguity");

                if (observation.TryGetProperty("requires_human_review", out var review)
                    && review.ValueKind == JsonValueKind.True)
                    AddValue("This visual requires human verification.");
            }
        }
        catch (JsonException)
        {
            // Older review records may predate the visual observation fields.
        }
    }

    private void AddObservationLines(JsonElement observation, string propertyName, string label)
    {
        if (!observation.TryGetProperty(propertyName, out var values)
            || values.ValueKind != JsonValueKind.Array)
            return;

        foreach (var value in values.EnumerateArray())
        {
            if (value.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(value.GetString()))
                AddValue($"{label}: {value.GetString()}");
        }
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

    private void AddEditor(string value, Action<string> update, double height, Action? changed = null)
    {
        var editor = new TextBox { Text = value, AcceptsReturn = true, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MinHeight = height, VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Top };
        editor.TextChanged += (_, _) =>
        {
            if (_buildingEditor) return;
            update(editor.Text ?? string.Empty);
            changed?.Invoke();
            _persist();
        };
        EditorHost.Children.Add(editor);
    }


    private async void ExportDiagnostics_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
            {
                Title = "Export Creator diagnostics",
                SuggestedFileName = $"creator-diagnostics-{_diagnosticRunId[..8]}-{DateTime.Now:yyyyMMdd-HHmmss}.json",
                DefaultExtension = "json",
                FileTypeChoices = [new Avalonia.Platform.Storage.FilePickerFileType("JSON diagnostics") { Patterns = ["*.json"] }]
            });
            if (file is null) return;

            await using var stream = await file.OpenWriteAsync();
            using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
            var options = new JsonSerializerOptions { WriteIndented = true };

            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", 1);
            writer.WriteString("diagnosticRunId", _diagnosticRunId);
            writer.WriteString("exportedAtUtc", DateTimeOffset.UtcNow);
            writer.WriteString("application", "OpenExamSuite Creator");

            writer.WritePropertyName("task");
            JsonSerializer.Serialize(writer, new
            {
                running = _lastTaskRunning,
                status = _lastTaskStatus,
                detail = _lastTaskDetail,
                elapsed = _lastElapsed
            }, options);

            writer.WritePropertyName("activity");
            JsonSerializer.Serialize(writer, _activity.Select(entry => new
            {
                text = entry.Text,
                selected = entry.IsSelected
            }), options);

            writer.WriteString("rawExtractionEventLog", _diagnosticLog.LogPath);
            writer.WritePropertyName("rawExtractionEvents");
            var diagnostic = await _diagnosticLog.WriteEventsAsync(writer);
            writer.WriteNumber("rawExtractionEventCount", diagnostic.EventCount);

            writer.WritePropertyName("rawExtractionIntegrity");
            JsonSerializer.Serialize(writer, new
            {
                capturedPages = diagnostic.CapturedPages,
                missingPages = diagnostic.MissingPages,
                serializationFailedPages = diagnostic.SerializationFailedPages,
                persistenceErrors = diagnostic.Errors
            }, options);

            writer.WritePropertyName("questionCounts");
            JsonSerializer.Serialize(writer, new
            {
                total = _records.Count,
                reviewed = _records.Count(x => x.Status == TaskCenterQuestionStatus.Reviewed),
                imported = _records.Count(x => x.Status == TaskCenterQuestionStatus.Imported),
                requiringReview = _records.Count(x => x.Draft.RequiresHumanReview)
            }, options);

            writer.WritePropertyName("questions");
            JsonSerializer.Serialize(writer, _records.Select(x => new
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
                }),
                editedDraft = new
                {
                    text = x.Draft.Text,
                    options = x.Draft.Options.Select(option => new { key = option.Key, text = option.Text }),
                    answer = x.Draft.Answer,
                    explanation = x.Draft.Explanation
                },
                imageCount = x.Draft.Images.Count
            }), options);

            writer.WriteEndObject();
            await writer.FlushAsync();
            await stream.FlushAsync();
            AddActivity($"DIAGNOSTICS EXPORTED: {file.Name} · Run ID {_diagnosticRunId}");
        }
        catch (Exception exception)
        {
            AddActivity($"DIAGNOSTICS EXPORT FAILED: {exception.GetType().Name}: {exception.Message}");
        }
    }

    private void ExpandEditor_Click(object? sender, RoutedEventArgs e)
    {
        _editorExpanded = !_editorExpanded;
        QuestionSidebar.IsVisible = !_editorExpanded;
        if (_editorExpanded)
        {
            _previousWindowState = WindowState;
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowState = _previousWindowState;
        }

        if (sender is Button button)
            button.Content = _editorExpanded ? "Restore split view" : "Expand editor";
    }

    private async void CopyQuestion_Click(object? sender, RoutedEventArgs e)
    {
        if (QuestionList.SelectedItem is not TaskCenterQuestionItem item)
            return;

        try
        {
            // Capture the complete right-hand review surface, not a text
            // reconstruction. EditorHost is the ScrollViewer's content, so its
            // bounds include the full vertically-scrolling question and visuals.
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
            {
                EditorHost.InvalidateMeasure();
                EditorHost.InvalidateArrange();
                EditorHost.UpdateLayout();
            });

            var width = Math.Max(1, (int)Math.Ceiling(EditorHost.Bounds.Width));
            var height = Math.Max(1, (int)Math.Ceiling(EditorHost.Bounds.Height));
            const int maxDimension = 16000;
            if (width > maxDimension || height > maxDimension)
            {
                AddActivity($"Question {item.DisplayNumber} is too large to copy as one image ({width} × {height}px). Use Export activity log for diagnostics.");
                return;
            }

            var screenshot = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            try
            {
                screenshot.Render(EditorHost);
                var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
                if (clipboard is null)
                {
                    AddActivity("Clipboard is unavailable on this desktop.");
                    return;
                }

                await clipboard.SetBitmapAsync(screenshot);
                await clipboard.FlushAsync();
                AddActivity($"Copied the complete right-side question view, including images ({width} × {height}px). Paste it directly into the chat.");
            }
            finally
            {
                screenshot.Dispose();
            }
        }
        catch (Exception exception)
        {
            AddActivity($"Copying the question view failed: {exception.GetType().Name}: {exception.Message}");
        }
    }

    private void Stop_Click(object? sender, RoutedEventArgs e) => _stop();
    private void Resume_Click(object? sender, RoutedEventArgs e) => _resume();
    private async void Import_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button importButton)
            importButton.IsEnabled = false;
        try
        {
            await _importReviewed();
        }
        finally
        {
            if (sender is Button completedButton && IsVisible)
                completedButton.IsEnabled = true;
        }
    }
}
