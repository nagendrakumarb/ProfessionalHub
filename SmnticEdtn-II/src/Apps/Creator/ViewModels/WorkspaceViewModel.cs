using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenExamSuite.Creator.Localization;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Creator.Views.Dialogs;
using OpenExamSuite.Creator.Engine.Models;
using OpenExamSuite.Creator.Engine.Services;
using Avalonia.Platform.Storage;
using OpenExamSuite.Shared;
using OpenExamSuite.Shared.Avalonia.ViewModels;

namespace OpenExamSuite.Creator.ViewModels;

public sealed partial class WorkspaceViewModel : ViewModelBase, IDisposable
{
    private readonly ShellServices _shell;
    private readonly PythonDocumentImportService? _pythonImport;
    private readonly TaskCenterReviewStore _reviewStore = new();
    private readonly DispatcherTimer _reviewSaveTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private CancellationTokenSource? _importCancellation;
    private TaskCenterWindow? _taskCenter;
    private readonly DiagnosticEventLog _diagnosticLog = new();
    private readonly Dictionary<TaskCenterQuestionItem, PropertyChangedEventHandler> _reviewItemHandlers = new();
    private bool _disposed;

    [ObservableProperty]
    private bool isImporting;

    [ObservableProperty]
    private string importStatus = string.Empty;

    [ObservableProperty]
    private double? importProgressPercent;

    [ObservableProperty]
    private bool isImportProgressIndeterminate = true;

    [ObservableProperty]
    private string importProgressDetail = string.Empty;

    [ObservableProperty]
    private string importElapsed = string.Empty;

    public WorkspaceViewModel(
        ShellServices shell,
        PythonDocumentImportService? pythonImport = null)
    {
        _shell = shell;
        _pythonImport = pythonImport;
        ImportCompletedQuestions.CollectionChanged += OnReviewCollectionChanged;
        _reviewSaveTimer.Tick += OnReviewSaveTimerTick;
        SearchQuery = string.Empty;
        _shell.Document.Changed += OnDocumentChanged;
        _shell.Document.SelectionChanged += OnSelectionChanged;
        _shell.Document.ProblemsChanged += OnProblemsChanged;

        RefreshOutline();
        RefreshEditor();
        RefreshPreview();
        RefreshProblems();
    }

    public event Action? UploadFocusRequested;

    public ObservableCollection<OutlineNodeViewModel> OutlineNodes { get; } = [];

    public ObservableCollection<TaskCenterQuestionItem> ImportCompletedQuestions { get; } = [];

    public ObservableCollection<ValidationProblemViewModel> Problems { get; } = [];

    [ObservableProperty] private OutlineNodeViewModel? _selectedNode;

    [ObservableProperty] private int _selectedQuestionCount;

    [ObservableProperty] private bool _isBulkManagementVisible;

    [ObservableProperty] private string _bulkPool = QuestionBankService.PracticePool;
    [ObservableProperty] private string _bulkDifficulty = string.Empty;
    [ObservableProperty] private string _bulkQuestionType = string.Empty;
    [ObservableProperty] private string _bulkObjective = string.Empty;
    [ObservableProperty] private string _bulkTags = string.Empty;
    [ObservableProperty] private string _bulkMarks = string.Empty;
    [ObservableProperty] private string _bulkNegativeMarks = string.Empty;
    [ObservableProperty] private string _bulkActive = string.Empty;
    [ObservableProperty] private bool _bulkFillUnassigned = true;
    [ObservableProperty] private string _unassignedFilter = "Any property";

    public IReadOnlyList<string> BulkPoolOptions { get; } = ["", "Practice", "Real Exam", "Unassigned"];
    public IReadOnlyList<string> BulkDifficultyOptions { get; } = ["", "Foundational", "Intermediate", "Advanced"];
    public IReadOnlyList<string> BulkQuestionTypeOptions { get; } = ["", "SingleChoice", "MultipleChoice"];
    public IReadOnlyList<string> BulkActiveOptions { get; } = ["", "Active", "Retired"];
    public IReadOnlyList<string> UnassignedFilterOptions { get; } =
        ["Any property", "Pool", "Difficulty", "Question Type", "Objective", "Tags"];

    public bool HasBulkSelection => SelectedQuestionCount > 0;

    [ObservableProperty] private object? _editorContent;

    [ObservableProperty] private QuestionPreviewViewModel? _preview;

    [ObservableProperty] private string _searchQuery;

    [ObservableProperty] private string _outlineSummary = string.Empty;

    public bool HasProblems { get; private set; }

    partial void OnSearchQueryChanged(string value)
    {
        RefreshOutline();
    }

    partial void OnSelectedQuestionCountChanged(int value)
    {
        OnPropertyChanged(nameof(HasBulkSelection));
        DeleteSelectedQuestionsCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedNodeChanged(OutlineNodeViewModel? value)
    {
        if (value != null)
            _shell.Document.SelectedNodeId = value.Id;
    }

    [RelayCommand]
    private async Task DownloadQuestionTemplateAsync()
    {
        var path = await _shell.Dialogs.PickSaveFileAsync(
            "Download question template",
            "OpenExam-Question-Template.xlsx",
            DialogService.ExcelType);
        if (string.IsNullOrWhiteSpace(path))
            return;

        try
        {
            var bytes = new StandardQuestionTemplateService().CreateTemplate();
            await File.WriteAllBytesAsync(path, bytes);
            _shell.Toasts.Show("Question template downloaded successfully.");
        }
        catch (Exception ex)
        {
            _shell.Toasts.ShowWarning($"Could not create the question template: {ex.Message}");
        }
    }

    [RelayCommand]
    private Task ImportStandardTemplateAsync() => ImportQuestionsAsync(
        BulkQuestionImportMode.ManualEntryAndStandardTemplate,
        DialogService.ExcelType);

    [RelayCommand]
    private Task ImportSourceFileAsync() => ImportQuestionsAsync(
        BulkQuestionImportMode.TemplateMatch,
        DialogService.ImportSourceType);

    private string? _pendingImportPath;
    private string? _activeImportPath;
    private string? _reviewSourcePath;
    private string? _reviewSourceFingerprint;
    private bool _canResumeImport;
    private bool _isImportingReviewedQuestions;
    private bool _pendingImportForceFreshExtraction = true;
    private BulkQuestionImportMode _pendingImportMode;
    private bool _pendingPdfImageQuestions;

    [ObservableProperty]
    private bool isImportPreflightVisible;

    [ObservableProperty]
    private string importPreflightTitle = string.Empty;

    [ObservableProperty]
    private string importPreflightDetails = string.Empty;

    private async Task ImportQuestionsAsync(BulkQuestionImportMode mode, params Avalonia.Platform.Storage.FilePickerFileType[] fileTypes)
    {
        var path = await _shell.Dialogs.PickOpenFileAsync(
            mode == BulkQuestionImportMode.ManualEntryAndStandardTemplate
                ? "Import completed question template"
                : "Import questions and images from source file",
            fileTypes);
        if (string.IsNullOrWhiteSpace(path))
            return;

        var info = new FileInfo(path);
        var extension = info.Extension.ToLowerInvariant();
        var existingQuestionIds = _shell.Document.Nodes.Values
            .Where(node => node.Type == NodeType.Question)
            .Select(node => node.Id)
            .ToArray();
        if (existingQuestionIds.Length > 0)
        {
            var confirmed = await _shell.Dialogs.ConfirmImportReplacementAsync();
            if (!confirmed)
                return;

            _shell.Document.DeleteNodes(existingQuestionIds);
            ImportCompletedQuestions.Clear();
            RefreshOutline();
            RefreshEditor();
            RefreshPreview();
            RefreshTaskCenter();
        }

        _pendingImportPath = Path.GetFullPath(path);
        _pendingImportMode = mode;
        _pendingImportForceFreshExtraction = true;
        StartPendingImportCommand.NotifyCanExecuteChanged();
        ImportPreflightTitle = Path.GetFileName(path);
        var size = info.Length < 1024 * 1024
            ? $"{Math.Max(1, info.Length / 1024)} KB"
            : $"{info.Length / 1024d / 1024d:0.0} MB";
        var pdfPageCount = 0;
        _pendingPdfImageQuestions = false;
        if (extension == ".pdf")
        {
            try
            {
                // PDF page enumeration and image-density detection are synchronous
                // PdfPig operations. Never perform them on the UI dispatcher.
                var inspection = await Task.Run(() =>
                {
                    var pages = new OpenExamSuite.Creator.Engine.Services.PdfPageRenderer().GetPageCount(path);
                    var imageCollection = new PdfImportProcessor().IsImageCollectionPdf(path);
                    return (Pages: pages, IsImageCollection: imageCollection);
                });
                pdfPageCount = inspection.Pages;
                _pendingPdfImageQuestions = inspection.IsImageCollection;
            }
            catch (Exception) { /* The extraction stage will report any invalid or unreadable PDF. */ }
        }
        var units = extension switch
        {
            ".pdf" => _pendingPdfImageQuestions
                ? $"PDF pages: {pdfPageCount} identified. This is a dense image collection; each embedded image will be a separate visual question. Original image bytes and aspect ratios are preserved."
                : pdfPageCount > 0
                    ? $"PDF pages: {pdfPageCount} identified. Text and structure extraction runs first; OCR items are counted after extraction."
                    : "PDF pages: unable to pre-count; the document engine will determine readable content during extraction.",
            ".png" or ".jpg" or ".jpeg" or ".bmp" or ".tif" or ".tiff" or ".webp" => "Visual items: 1 source image. OCR progress will be reported after extraction.",
            ".docx" => "Document pages and embedded images: discovered during extraction; Word pagination is layout-dependent.",
            ".pptx" => "Slides, tables and embedded visual assets: discovered during extraction.",
            ".xlsx" or ".xlsm" or ".xls" or ".csv" => "Rows, tables and question count: discovered during extraction and review parsing.",
            ".txt" or ".md" or ".markdown" or ".rtf" => "Question count: detected from the source structure during extraction.",
            _ => "Pages, visual items and question count: discovered from the source during extraction."
        };
        ImportPreflightDetails =
            $"File type: {extension.TrimStart('.').ToUpperInvariant()}    Size: {size}\n\n" +
            "Processing plan\n" +
            "1. Extract document text and structure.\n" +
            "2. Identify tables and visual assets.\n" +
            "3. Run OCR on eligible images, with item counts when known.\n" +
            "4. Detect questions and prepare the editable review screen.\n\n" +
            units + "\n\n" +
            "You can cancel now. During processing, Stop at next safe point preserves completed work where supported.";
        IsImportPreflightVisible = true;
    }

    // Preflight eligibility is based on a selected path, not a synchronous
    // filesystem probe. Some Avalonia storage providers return paths that are
    // valid for the import service but are not recognized by File.Exists here.
    // The command handler performs the definitive availability check and reports
    // a useful error if the selected file has disappeared.
    private bool CanStartPendingImport() =>
        !IsImporting &&
        !string.IsNullOrWhiteSpace(_pendingImportPath);

    [RelayCommand(CanExecute = nameof(CanStartPendingImport))]
    private async Task StartPendingImportAsync()
    {
        var path = _pendingImportPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            IsImportPreflightVisible = false;
            _shell.Toasts.ShowWarning("The selected source file is no longer available. Select it again.");
            return;
        }

        IsImportPreflightVisible = false;
        var mode = _pendingImportMode;
        var oneQuestionPerEmbeddedPdfImage = _pendingPdfImageQuestions;
        var forceFreshExtraction = _pendingImportForceFreshExtraction;
        _pendingImportForceFreshExtraction = false;
        _pendingPdfImageQuestions = false;
        _activeImportPath = path;
        _pendingImportPath = null;
        try
        {
            IsImporting = true;
            StartPendingImportCommand.NotifyCanExecuteChanged();
            ImportProgressPercent = null;
            IsImportProgressIndeterminate = true;
            ImportProgressDetail = "Preparing the selected file...";
            ImportElapsed = "Elapsed: 00:00";
            var normalizedSourcePath = Path.GetFullPath(path);
            var sourceFingerprint = _reviewStore.GetSourceFingerprint(normalizedSourcePath);
            if (!string.Equals(_reviewSourcePath, normalizedSourcePath, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(_reviewSourceFingerprint, sourceFingerprint, StringComparison.Ordinal))
            {
                ImportCompletedQuestions.Clear();
                _reviewSourcePath = normalizedSourcePath;
                _reviewSourceFingerprint = sourceFingerprint;
                _canResumeImport = false;
                if (!forceFreshExtraction)
                {
                    foreach (var restored in _reviewStore.Load(normalizedSourcePath))
                    {
                        AttachReviewItem(restored);
                        ImportCompletedQuestions.Add(restored);
                    }
                    SyncReviewImportStatuses();
                }
            }
            ImportStatus = mode == BulkQuestionImportMode.ManualEntryAndStandardTemplate
                ? "Reading the completed question template..."
                : "Preparing the local Python engine and analyzing the selected document...";
            _importCancellation = new CancellationTokenSource();
            OpenTaskCenter();
            IProgress<DocumentImportProgress> displayProgress = new Progress<DocumentImportProgress>(value =>
            {
                UpdateImportProgress(value);
                RefreshTaskCenter();
            });
            // Capture before posting to the UI so export can flush every event
            // already consumed by the importer, even if the UI queue is busy.
            var progress = new InlineProgress<DocumentImportProgress>(value =>
            {
                _diagnosticLog.Append(value.RawEventJson);
                displayProgress.Report(value);
            });
            // Record delivery must be synchronous with extraction event draining.
            // Progress<T> posts to the dispatcher and can leave the preview method
            // returning before the review collection has been populated, making the
            // Task Center appear stale or empty when the upload window closes.
            var recordProgress = new InlineProgress<DocumentImportRecord>(value =>
            {
                UpdateCompletedImportRecord(value);
                RefreshTaskCenter();
            });
            var coordinator = _pythonImport is null ? new BulkQuestionImportCoordinator() : null;
            var preview = _pythonImport is null
                ? oneQuestionPerEmbeddedPdfImage
                    ? await coordinator!.PreviewPdfImagesAsQuestionsAsync(path, _importCancellation.Token)
                    : await coordinator!.PreviewAsync(path, mode, _importCancellation.Token)
                : await _pythonImport.PreviewAsync(
                    path, mode, _importCancellation.Token, progress, recordProgress,
                    oneQuestionPerEmbeddedPdfImage, forceFreshExtraction);
            MergeProgressivePreviewImages(preview);
            _canResumeImport = preview.Warnings.Any(warning =>
                warning.Contains("Processing stopped", StringComparison.OrdinalIgnoreCase)
                || warning.Contains("Extraction stopped", StringComparison.OrdinalIgnoreCase));
            IsImporting = false;
            ImportStatus = string.Empty;
            if (preview.Drafts.Count == 0 && ImportCompletedQuestions.Count == 0)
            {
                _shell.Toasts.ShowWarning("No questions could be identified in the selected file.");
                await CloseTaskCenterAsync();
                UploadFocusRequested?.Invoke();
                return;
            }

            // Python extraction is progressive and checkpointed. A repeat upload can
            // legitimately emit zero new records because its completed records are already
            // restored in Task Center. Route using the accumulated review collection, not
            // only the delta produced by this run.
            if (mode == BulkQuestionImportMode.TemplateMatch
                && _pythonImport is not null
                && ImportCompletedQuestions.Count > 0)
            {
                SyncReviewImportStatuses();
                ImportStatus = "Extraction complete. Review the questions and import reviewed items.";
                RefreshTaskCenter();
                _taskCenter?.ShowReviewQuestions();
                var readyCount = ImportCompletedQuestions.Count(item =>
                    item.Status is TaskCenterQuestionStatus.NeedsReview or TaskCenterQuestionStatus.Reviewed);
                _shell.Toasts.Show(
                    $"Extraction completed. {readyCount} question(s) are available in Task Center for review or import.");
            }
            else
            {
                await ReviewAndImportPreviewAsync(preview);
            }
        }
        catch (OperationCanceledException)
        {
            await TryReviewCompletedImportRecordsAsync(path, "Import stopped. Reviewing the questions completed before Stop.");
        }
        catch (Exception ex)
        {
            await TryReviewCompletedImportRecordsAsync(path, $"Import stopped after an error: {ex.Message}");
        }
        finally
        {
            _importCancellation?.Dispose();
            _importCancellation = null;
            IsImporting = false;
            StartPendingImportCommand.NotifyCanExecuteChanged();
            ImportProgressPercent = null;
            RefreshTaskCenter();
            ImportProgressDetail = string.Empty;
            _activeImportPath = null;
        }
    }

    private async Task TryReviewCompletedImportRecordsAsync(string sourcePath, string statusMessage)
    {
        if (_disposed) { PersistReviewDrafts(); return; }
        _canResumeImport = true;
        var records = ImportCompletedQuestions.ToList();
        if (records.Count == 0)
        {
            _shell.Toasts.Show(statusMessage);
            await CloseTaskCenterAsync();
            UploadFocusRequested?.Invoke();
            return;
        }

        ImportStatus = statusMessage;
        RefreshTaskCenter();
        _taskCenter?.ShowReviewQuestions();
        _shell.Toasts.Show($"{statusMessage} {records.Count} completed question(s) remain available in Task Center for review.");
        return;
    }

    private async Task ReviewAndImportPreviewAsync(BulkImportPreview preview)
    {
        // The review dialog owns a filtered copy of the preview drafts. Always import
        // that accepted selection, not the original unfiltered preview collection.
        var reviewedDrafts = await _shell.Dialogs.ShowBulkImportReviewAsync(preview);
        if (reviewedDrafts == null || reviewedDrafts.Count == 0)
        {
            await CloseTaskCenterAsync();
            UploadFocusRequested?.Invoke();
            return;
        }

        var section = _shell.Document.Exam.Sections.FirstOrDefault();
        if (section == null)
            section = _shell.Document.AddSection("Imported questions").Section!;

        var sectionNode = _shell.Document.Nodes.Values.FirstOrDefault(node => node.Section == section);
        if (sectionNode == null)
            throw new InvalidOperationException("The destination section could not be located.");

        var imported = _shell.Document.ImportQuestions(sectionNode.Id, reviewedDrafts);
        if (imported.Count == 0)
        {
            _shell.Toasts.ShowWarning(
                "No new questions were added. The selected questions may already exist in this exam.");
        }
        else
        {
            RefreshOutline();
            RefreshEditor();
            RefreshPreview();
            _shell.Toasts.Show($"Successfully imported {imported.Count} question(s). Review them in the exam outline.");
        }

        await CloseTaskCenterAsync();
        UploadFocusRequested?.Invoke();
    }

    [RelayCommand]
    private void CancelImportPreflight()
    {
        _pendingImportPath = null;
        _pendingPdfImageQuestions = false;
        StartPendingImportCommand.NotifyCanExecuteChanged();
        IsImportPreflightVisible = false;
    }

    private async void ResumeImport()
    {
        if (_disposed || IsImporting || string.IsNullOrWhiteSpace(_reviewSourcePath) || !File.Exists(_reviewSourcePath))
            return;

        // Explicit force-reprocess: clear both Task Center panes and the in-memory
        // review collection, then bypass cached review restoration and request a fresh
        // extraction from the local Python engine.
        _canResumeImport = false;
        ImportCompletedQuestions.Clear();
        if (_taskCenter is not null) await _taskCenter.ResetForFreshRunAsync();
        _pendingImportPath = _reviewSourcePath;
        _pendingImportMode = BulkQuestionImportMode.TemplateMatch;
        _pendingImportForceFreshExtraction = true;
        await StartPendingImportAsync();
    }

    [RelayCommand]
    private void StopImport()
    {
        _importCancellation?.Cancel();
        ImportStatus = "Stop requested — waiting for the current safe processing boundary...";
        AddTaskActivity("Stop requested. Waiting for extractor safe boundary; already delivered records will be retained.");
    }

    private void MergeProgressivePreviewImages(BulkImportPreview preview)
    {
        if (preview.Drafts.Count == 0 || ImportCompletedQuestions.Count == 0)
            return;

        var draftsByOrdinal = preview.Drafts
            .GroupBy(draft => draft.SourceIndex)
            .ToDictionary(group => group.Key, group => group.First());

        foreach (var item in ImportCompletedQuestions)
        {
            if (!draftsByOrdinal.TryGetValue(item.Record.Ordinal, out var completedDraft))
                continue;

            foreach (var image in completedDraft.Images)
            {
                var alreadyPresent = item.Draft.Images.Any(existing =>
                    existing.Target == image.Target
                    && existing.OptionKey == image.OptionKey
                    && existing.SourcePage == image.SourcePage
                    && existing.SourceRegion == image.SourceRegion
                    && existing.Data.AsSpan().SequenceEqual(image.Data));
                if (!alreadyPresent)
                    item.Draft.Images.Add(image);
            }
        }

        PersistReviewDrafts();
    }

    private void UpdateCompletedImportRecord(DocumentImportRecord record)
    {
        if (string.IsNullOrWhiteSpace(record.RecordId))
            return;

        // Checkpoint replay is expected when the same source is resumed. Keep the
        // user's edited draft, review state and import state; only unseen identities
        // are added to the live review collection.
        if (ImportCompletedQuestions.Any(existing =>
            string.Equals(existing.RecordId, record.RecordId, StringComparison.Ordinal)))
            return;

        var progressive = new ProgressiveQuestionRecord(
            record.Ordinal, record.Text, record.Options, record.Answers,
            record.Explanations, record.SourceLocation, record.RequiresHumanReview, record.Images);
        var draft = new BulkQuestionImportCoordinator()
            .PreviewFromProgressiveRecords(
                _activeImportPath ?? "document",
                [progressive], [])
            .Drafts.FirstOrDefault();
        if (draft is null)
            return;

        if (!_disposed)
            AddTaskActivity($"Record detected: source ordinal {record.Ordinal}; {record.SourceLocation}; review required: {record.RequiresHumanReview}. Added to question review.");
        var item = new TaskCenterQuestionItem(record.RecordId, record, draft);
        AttachReviewItem(item);
        ImportCompletedQuestions.Add(item);
        SyncReviewImportStatuses();
        if (_disposed) PersistReviewDrafts();
        else ScheduleReviewDraftSave();
    }


    internal static IReadOnlyList<TaskCenterQuestionItem> GetSelectedImportCandidates(
        IEnumerable<TaskCenterQuestionItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return items.Where(item => item.IsSelected).ToList();
    }

    private async Task ImportSelectedReviewedQuestions()
    {
        if (_isImportingReviewedQuestions)
            return;

        SyncReviewImportStatuses();
        // Clicking Import is the user's explicit approval. Do not require a second,
        // easy-to-miss "Mark as reviewed" action after they have checked/corrected a draft.
        // Selection is the user's import intent. Status is a cached UI summary and
        // can be stale after an exam question was deleted. Let CreatorDocument compare
        // ImportIdentity against the questions currently in the exam and decide which
        // selected drafts are truly missing.
        var selected = GetSelectedImportCandidates(ImportCompletedQuestions);
        AddTaskActivity($"Import request received: selected={selected.Count}; markedImported={ImportCompletedQuestions.Count(item => item.Status == TaskCenterQuestionStatus.Imported)}; examQuestionsBefore={_shell.Document.Exam.Sections.Sum(section => section.Questions.Count)}.");
        if (selected.Count == 0)
        {
            const string selectionMessage = "Select at least one question that is not already in the exam.";
            AddTaskActivity(selectionMessage);
            _shell.Toasts.Show(selectionMessage);
            return;
        }

        _isImportingReviewedQuestions = true;
        _taskCenter?.UpdateTask(
            true,
            "Importing selected questions into the exam...",
            $"Adding {selected.Count} selected question(s) to the exam.",
            "Elapsed: 00:00",
            percent: null,
            indeterminate: true);
        try
        {
            // Give Avalonia a dispatcher turn to paint the active import state before
            // the document mutation starts. The document itself is UI-owned and must
            // be mutated on this thread.
            await Task.Delay(50);

            var section = _shell.Document.Exam.Sections.FirstOrDefault()
                ?? _shell.Document.AddSection("Imported questions").Section!;
            var sectionNode = _shell.Document.Nodes.Values.FirstOrDefault(node => node.Section == section);
            if (sectionNode is null)
            {
                const string destinationMessage = "The destination section could not be located.";
                AddTaskActivity(destinationMessage);
                _shell.Toasts.ShowWarning(destinationMessage);
                return;
            }

            var imported = _shell.Document.ImportQuestions(
                sectionNode.Id, selected.Select(item => item.Draft).ToList());
            AddTaskActivity($"Import result: selected={selected.Count}; inserted={imported.Count}; alreadyPresentOrDuplicate={selected.Count - imported.Count}; examQuestionsAfter={_shell.Document.Exam.Sections.Sum(examSection => examSection.Questions.Count)}.");

            // Reconcile against identities actually present in the exam. This avoids
            // marking skipped/duplicate drafts as imported and makes deletion reversible.
            SyncReviewImportStatuses();
            PersistReviewDrafts();
            RefreshOutline();
            RefreshTaskCenter();

            var importMessage = imported.Count > 0
                ? $"Imported {imported.Count} question(s) into the exam. They are now visible in the outline."
                : "No questions were added. The selected questions may already exist in this exam.";
            AddTaskActivity(importMessage);
            if (imported.Count > 0)
            {
                _shell.Toasts.Show(importMessage);
            }
            else
            {
                _shell.Toasts.ShowWarning(importMessage);
            }

            // Import is a completed user action. Return directly to the workspace's
            // upload control whether this batch inserted restored questions or found
            // that every selected question was already present.
            await CloseTaskCenterAsync();
            UploadFocusRequested?.Invoke();
        }
        catch (Exception ex)
        {
            var failureMessage = $"The selected questions could not be imported: {ex.Message}";
            AddTaskActivity(failureMessage);
            _taskCenter?.UpdateTask(
                false, failureMessage, string.Empty, "Elapsed: 00:00",
                percent: null, indeterminate: false);
            _shell.Toasts.ShowWarning(failureMessage);
        }
        finally
        {
            _isImportingReviewedQuestions = false;
        }
    }

    private async Task CloseTaskCenterAsync()
    {
        var taskCenter = _taskCenter;
        if (taskCenter is null)
            return;

        await Dispatcher.UIThread.InvokeAsync(taskCenter.Close);
    }

    private void AddTaskActivity(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;
        if (!string.IsNullOrWhiteSpace(_reviewSourcePath)
            && !string.IsNullOrWhiteSpace(_reviewSourceFingerprint))
        {
            try
            {
                _reviewStore.AppendActivity(_reviewSourcePath, _reviewSourceFingerprint, message);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _shell.Toasts.ShowWarning($"Could not persist Task Center activity: {exception.Message}");
            }
        }
        _taskCenter?.AddActivity(message);
    }

    private void UpdateImportProgress(DocumentImportProgress progress)
    {
        var stage = progress.Stage ?? string.Empty;
        var stageLabel = stage switch
        {
            "source_unit_started" => "PAGE STARTED",
            "source_unit_completed" => "PAGE EXTRACTION COMPLETED",
            "content_block_inspected" => "CONTENT BLOCK INSPECTED",
            "page_fallback_unit" => "PAGE RETAINED AS FALLBACK CONTENT",
            "question_boundary_decision" => "QUESTION DETECTION DECISION",
            "question_scan_completed" => "QUESTION SCAN EXECUTED — INPUTS AND MARKERS",

            "page_context_persisted" => "CHECKPOINT SAVED",
            "page_checkpoint_failed" => "PAGE CHECKPOINT FAILED",
            "page_processing_outcome" => "PAGE TERMINAL OUTCOME",
            "source_page_skipped_checkpoint_complete" => "PAGE SKIPPED — ALREADY COMPLETE",
            "record_completed" => "QUESTION READY FOR REVIEW",
            "record_restored_from_checkpoint" => "PENDING QUESTION RESTORED",
            "record_queued" => "QUESTION QUEUED FOR PROCESSING",
            "record_dispatch_suppressed" => "DUPLICATE DISPATCH SUPPRESSED",
            "source_unit_accepted_by_assembler" => "SOURCE CONTENT ADDED TO ASSEMBLY",
            "record_boundary_not_yet_confirmed" => "QUESTION BOUNDARY NOT YET CONFIRMED",
            "record_boundary_emitted" => "COMPLETE QUESTION BOUNDARY CONFIRMED",
            "record_finalizer_deferred" => "TRAILING CONTEXT LEFT PENDING",
            "record_handler_started" => "QUESTION PROCESSING STARTED",
            "record_handler_completed" => "QUESTION PROCESSING COMPLETED",
            "record_checkpoint_committed" => "QUESTION CHECKPOINT COMMITTED",
            "record_published_to_consumer" => "QUESTION SENT TO REVIEW",
            "record_processing_failed" => "PROCESSING STAGE FAILED",
            "processing_stopped_at_safe_boundary" => "STOP REQUEST HONOURED AT SAFE BOUNDARY",
            "ocr" => "IMAGE / OCR PROCESSING",
            "ocr_configuration" => "OCR CONFIGURATION REPORTED",
            "ocr_block_skipped" => "OCR NOT ATTEMPTED / SKIPPED",
            "ocr_attempt_started" => "OCR ENGINE INVOKED",
            "ocr_attempt_starting" => "OCR INVOCATION STARTING",
            "ocr_input_preparation_failed" => "OCR NOT ATTEMPTED — INPUT PREPARATION FAILED",
            "ocr_attempt_completed" => "OCR ATTEMPT COMPLETED",
            "ocr_attempt_failed" => "OCR ATTEMPT FAILED",
            "checkpoint_restored" => "CHECKPOINT RESTORED",
            "document_extraction" => "DOCUMENT EXTRACTION",
            "document_extraction_complete" => "DOCUMENT EXTRACTION COMPLETED",
            _ => stage.Replace("_", " ").ToUpperInvariant()
        };
        var diagnostic = string.IsNullOrWhiteSpace(progress.Detail)
            ? $"{stageLabel}: no additional detail was supplied by the engine."
            : $"{stageLabel}: {progress.Detail}";
        if (progress.Completed.HasValue || progress.Total.HasValue)
            diagnostic += $" ({progress.Completed?.ToString() ?? "?"}/{progress.Total?.ToString() ?? "?"})";
        AddTaskActivity(diagnostic);
        ImportStatus = stage switch
        {
            "record_completed" => "Questions are being identified while later pages continue processing...",
            "record_restored_from_checkpoint" => "Restoring a question that was queued before the previous run stopped...",
            "record_queued" => "A complete question is waiting for processing...",
            "record_dispatch_suppressed" => "A duplicate question dispatch was prevented by the checkpoint...",
            "source_unit_accepted_by_assembler" => "Adding this source block to the current question context...",
            "record_boundary_not_yet_confirmed" => "The available content does not yet establish a complete question; retaining context...",
            "record_boundary_emitted" => "The boundary detector confirmed a complete logical record...",
            "record_finalizer_deferred" => "The trailing source context was not finalized and remains pending...",
            "record_handler_started" => "Processing a detected question...",
            "record_handler_completed" => "Question processing completed; committing its checkpoint...",
            "record_checkpoint_committed" => "Question result safely committed to the checkpoint...",
            "record_published_to_consumer" => "Question result delivered to the review task center...",
            "record_processing_failed" => "A processing stage failed; its component and exception are recorded...",
            "processing_stopped_at_safe_boundary" => "The stop request was honoured at a safe processing boundary; completed work remains checkpointed...",
            "source_unit_started" => "Inspecting the next document page...",
            "source_unit_completed" => "Page extraction completed; inspecting its content...",
            "content_block_inspected" => "Inspecting text, tables and visual content...",
            "page_fallback_unit" => "No normalized blocks were supplied; retaining the page payload...",
            "question_boundary_decision" => "Deciding whether content forms a complete question...",
            "page_context_persisted" => "Saving unfinished page context for continuation...",
            "page_checkpoint_failed" => "The page context could not be saved; the exception is recorded...",
            "page_processing_outcome" => "Recording what this page produced and what remains pending...",
            "source_page_skipped_checkpoint_complete" => "Skipping a page already completed in an earlier run...",
            "document_extraction" => "Starting document extraction...",
            "docling_initialize" => "Initializing Docling document pipeline...",
            "docling_build" => "Building document structure...",
            "docling_assemble" => "Assembling extracted document content...",
            "docling_enrich" => "Enriching document content...",
            "document_pages" => "Extracting PDF pages...",
            "document_enrichment" => "Processing document enrichment...",
            "document_conversion_complete" => "Docling conversion finished; preparing extracted content...",
            "document_extraction_complete" => "Document extraction complete.",
            "ocr" => "Recognizing text in visual content...",
            "ocr_configuration" => "Showing the OCR settings supplied to Docling; this is not evidence that OCR ran on a particular page...",
            "ocr_block_skipped" => "This visual block was not sent to OCR; the activity detail states why...",
            "ocr_attempt_started" => "The selected OCR engine is processing this image block...",
            "ocr_attempt_starting" => "The image input is ready; the engine call is about to begin...",
            "ocr_input_preparation_failed" => "Image bytes could not be prepared, so the OCR engine was not invoked...",
            "ocr_attempt_completed" => "The OCR engine returned its actual observation count...",
            "ocr_attempt_failed" => "The OCR engine failed for this block; the exception is recorded...",
            "checkpoint_restored" => "Restored previously completed extraction work...",
            _ => string.IsNullOrWhiteSpace(stage) ? "Processing document..." : stage
        };

        var hasCount = progress.Completed.HasValue && progress.Total is > 0;
        IsImportProgressIndeterminate = !hasCount;
        ImportProgressPercent = hasCount
            ? Math.Clamp(progress.Completed!.Value * 100d / progress.Total!.Value, 0, 100)
            : 0;

        if (hasCount)
        {
            var unit = stage switch
            {
                "document_pages" => "pages",
                "document_enrichment" => "enrichment items",
                "ocr" => "visual items",
                _ => "items"
            };
            var percentage = ImportProgressPercent!.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            var detail = string.IsNullOrWhiteSpace(progress.Detail) ? string.Empty : $" · {progress.Detail}";
            ImportProgressDetail = $"{progress.Completed:N0} of {progress.Total:N0} {unit} completed ({percentage}%){detail}";
        }
        else
        {
            ImportProgressDetail = progress.Detail ?? stage switch
            {
                "docling_initialize" => "Loading document-processing models. This stage has no reliable percentage.",
                "docling_build" => "Building the document structure. Waiting for the next measurable event.",
                "docling_assemble" => "Assembling document content. Waiting for the next measurable event.",
                "docling_enrich" => "Preparing document enrichment.",
                _ => "Waiting for the next processing event."
            };
        }

        ImportElapsed = $"Elapsed: {progress.Elapsed:mm\\:ss}";
        RefreshTaskCenter();
    }

    [RelayCommand]
    private void OpenTaskCenter()
    {
        if (_taskCenter == null)
        {
            _taskCenter = new TaskCenterWindow(ImportCompletedQuestions, StopImport, ImportSelectedReviewedQuestions, ResumeImport, ScheduleReviewDraftSave, _diagnosticLog);
            if (!string.IsNullOrWhiteSpace(_reviewSourcePath)
                && !string.IsNullOrWhiteSpace(_reviewSourceFingerprint))
            {
                _taskCenter.RestoreActivity(
                    _reviewStore.LoadActivity(_reviewSourcePath, _reviewSourceFingerprint));
            }
            _taskCenter.Closed += (_, _) =>
            {
                _taskCenter = null;
                _reviewSaveTimer.Stop();
                PersistReviewDrafts();
            };
        }
        _taskCenter.UpdateTask(
            IsImporting, ImportStatus, ImportProgressDetail, ImportElapsed,
            ImportProgressPercent, IsImportProgressIndeterminate,
            !IsImporting && _canResumeImport && !string.IsNullOrWhiteSpace(_reviewSourcePath) && File.Exists(_reviewSourcePath));
        _shell.Dialogs.ShowTaskCenter(_taskCenter);
    }


    private void AttachReviewItem(TaskCenterQuestionItem item)
    {
        // The exam question and Task Center draft share this durable identity.
        // If a crash occurs after the exam is saved but before review status is saved,
        // the next import replay will detect the already-persisted question.
        if (!string.IsNullOrWhiteSpace(_reviewSourceFingerprint))
        {
            item.Draft.ImportIdentity =
                $"docintel:{_reviewSourceFingerprint}:{item.RecordId}";
        }

        // Reconcile both directions. A question may have been removed from the exam
        // after it was imported; its saved Task Center status must not permanently
        // prevent the user from importing it again.
        SyncReviewImportStatuses();
        if (_disposed || _reviewItemHandlers.ContainsKey(item))
            return;

        PropertyChangedEventHandler handler = (_, _) => ScheduleReviewDraftSave();
        _reviewItemHandlers[item] = handler;
        item.PropertyChanged += handler;
    }

    private void OnReviewCollectionChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (args.OldItems is not null)
        {
            foreach (TaskCenterQuestionItem item in args.OldItems)
                DetachReviewItem(item);
        }

        // Collection reset (Clear) does not expose OldItems. Remove every stale
        // observer before a newly loaded review set is attached.
        if (args.Action == NotifyCollectionChangedAction.Reset)
        {
            foreach (var item in _reviewItemHandlers.Keys.ToArray())
                DetachReviewItem(item);
        }
    }

    private void DetachReviewItem(TaskCenterQuestionItem item)
    {
        if (_reviewItemHandlers.Remove(item, out var handler))
            item.PropertyChanged -= handler;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _reviewSaveTimer.Stop();
        PersistReviewDrafts();
        _reviewSaveTimer.Tick -= OnReviewSaveTimerTick;
        _shell.Document.Changed -= OnDocumentChanged;
        _shell.Document.SelectionChanged -= OnSelectionChanged;
        _shell.Document.ProblemsChanged -= OnProblemsChanged;
        ImportCompletedQuestions.CollectionChanged -= OnReviewCollectionChanged;

        foreach (var pair in _reviewItemHandlers.ToArray())
            pair.Key.PropertyChanged -= pair.Value;
        _reviewItemHandlers.Clear();

        // Stop work at its next safe processing boundary. The import's own
        // finally block owns and disposes this token source.
        _importCancellation?.Cancel();
        _taskCenter?.Close();
        _taskCenter = null;
    }

    private void OnReviewSaveTimerTick(object? sender, EventArgs args)
    {
        _reviewSaveTimer.Stop();
        PersistReviewDrafts();
    }

    private int SyncReviewImportStatuses()
    {
        var importedIdentities = _shell.Document.Exam.Sections
            .SelectMany(section => section.Questions)
            .Select(question => question.ImportIdentity)
            .Where(identity => !string.IsNullOrWhiteSpace(identity))
            .ToHashSet(StringComparer.Ordinal);

        var restoredForReimport = 0;
        foreach (var item in ImportCompletedQuestions)
        {
            var isInExam = !string.IsNullOrWhiteSpace(item.Draft.ImportIdentity)
                && importedIdentities.Contains(item.Draft.ImportIdentity);
            if (isInExam && item.Status != TaskCenterQuestionStatus.Imported)
            {
                item.Status = TaskCenterQuestionStatus.Imported;
            }
            else if (!isInExam && item.Status == TaskCenterQuestionStatus.Imported)
            {
                // A previously imported question was deleted from the exam. Make it
                // eligible and selected again so re-uploading the complete source can
                // restore it without relying on a stale selection saved in the review cache.
                item.Status = TaskCenterQuestionStatus.Reviewed;
                if (!item.IsSelected)
                {
                    item.IsSelected = true;
                    restoredForReimport++;
                }
            }
        }

        return restoredForReimport;
    }

    private void ScheduleReviewDraftSave()
    {
        if (_disposed || string.IsNullOrWhiteSpace(_reviewSourcePath))
            return;
        _reviewSaveTimer.Stop();
        _reviewSaveTimer.Start();
    }

    private void PersistReviewDrafts()
    {
        if (string.IsNullOrWhiteSpace(_reviewSourcePath) || !File.Exists(_reviewSourcePath))
            return;

        try
        {
            if (!string.IsNullOrWhiteSpace(_reviewSourceFingerprint))
                _reviewStore.Save(_reviewSourcePath, ImportCompletedQuestions, _reviewSourceFingerprint);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _shell.Toasts.ShowWarning($"Could not save the local review draft: {exception.Message}");
        }
    }

    private void RefreshTaskCenter()
    {
        if (_disposed) return;
        _taskCenter?.UpdateTask(
            IsImporting, ImportStatus, ImportProgressDetail, ImportElapsed,
            ImportProgressPercent, IsImportProgressIndeterminate,
            !IsImporting && _canResumeImport && !string.IsNullOrWhiteSpace(_reviewSourcePath) && File.Exists(_reviewSourcePath));
    }

    [RelayCommand]
    private void AddSection()
    {
        _shell.Document.AddSection();
        RefreshOutline();
    }

    [RelayCommand]
    private void AddQuestion()
    {
        var sectionId = SelectedNode?.Type switch
        {
            NodeType.Section => SelectedNode.Id,
            NodeType.Question => SelectedNode.ParentId,
            _ => FirstSection()?.Id
        };

        if (string.IsNullOrEmpty(sectionId))
        {
            _shell.Document.AddSection();
            sectionId = _shell.Document.Nodes.Values.Last(n => n.Type == NodeType.Section).Id;
        }

        _shell.Document.AddQuestion(sectionId);
        RefreshOutline();
    }

    [RelayCommand]
    private void Duplicate()
    {
        if (SelectedNode == null)
            return;

        _shell.Document.DuplicateNode(SelectedNode.Id);
        RefreshOutline();
    }

    private bool CanDeleteSelectedQuestions() => SelectedQuestionCount > 0;

    [RelayCommand(CanExecute = nameof(CanDeleteSelectedQuestions))]
    private void DeleteSelectedQuestions()
    {
        var ids = FlattenOutline(OutlineNodes)
            .Where(node => node.Type == NodeType.Question && node.IsBulkSelected)
            .Select(node => node.Id)
            .ToArray();
        if (ids.Length == 0) return;

        _shell.Document.DeleteNodes(ids);
        SelectedQuestionCount = 0;
        ReconcileReviewStateAfterExamMutation();
        RefreshOutline();
    }

    [RelayCommand]
    private void OpenBulkManagement()
    {
        SearchQuery = string.Empty;
        IsBulkManagementVisible = true;
        RefreshOutline();
    }

    [RelayCommand]
    private void CloseBulkManagement() => IsBulkManagementVisible = false;

    [RelayCommand]
    private void SelectAllQuestions()
    {
        var questions = FlattenOutline(OutlineNodes)
            .Where(node => node.Type == NodeType.Question).ToArray();
        foreach (var question in questions)
            question.IsBulkSelected = true;
        SelectedQuestionCount = questions.Length;
    }

    [RelayCommand]
    private void ClearQuestionSelection()
    {
        foreach (var question in FlattenOutline(OutlineNodes).Where(node => node.Type == NodeType.Question))
            question.IsBulkSelected = false;
        SelectedQuestionCount = 0;
    }

    [RelayCommand]
    private void ApplyBulkQuestionMetadata()
    {
        var ids = FlattenOutline(OutlineNodes)
            .Where(node => node.Type == NodeType.Question && node.IsBulkSelected)
            .Select(node => node.Id).ToArray();
        if (ids.Length == 0) return;
        double? ParseNumber(string value) => string.IsNullOrWhiteSpace(value)
            ? null
            : double.TryParse(value, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var parsed) ? parsed : double.NaN;
        var marks = ParseNumber(BulkMarks);
        var negative = ParseNumber(BulkNegativeMarks);
        if (double.IsNaN(marks ?? 0) || double.IsNaN(negative ?? 0))
        {
            _shell.Toasts.ShowWarning("Marks and negative marks must be valid numbers.");
            return;
        }
        var update = new BulkQuestionMetadataUpdate
        {
            Mode = BulkFillUnassigned ? BulkMetadataAssignmentMode.FillUnassigned : BulkMetadataAssignmentMode.Replace,
            Pool = string.IsNullOrWhiteSpace(BulkPool) ? null : BulkPool,
            Difficulty = string.IsNullOrWhiteSpace(BulkDifficulty) ? null : BulkDifficulty,
            QuestionType = string.IsNullOrWhiteSpace(BulkQuestionType) ? null : BulkQuestionType,
            Objective = string.IsNullOrWhiteSpace(BulkObjective) ? null : BulkObjective,
            Tags = string.IsNullOrWhiteSpace(BulkTags) ? null : BulkTags,
            Marks = marks,
            NegativeMarks = negative,
            IsActive = BulkActive switch { "Active" => true, "Retired" => false, _ => null }
        };
        var result = _shell.Document.UpdateQuestionsBankMetadata(ids, update);
        if (!result.Success)
        {
            _shell.Toasts.ShowWarning(string.Join(Environment.NewLine, result.Errors));
            return;
        }
        RefreshOutline();
        RefreshEditor();
        RefreshPreview();
        _shell.Toasts.Show($"Updated {result.UpdatedCount} of {result.SelectedCount} selected question(s).");
    }

    [RelayCommand]
    private void SelectQuestionsWithUnassignedMetadata()
    {
        var questions = FlattenOutline(OutlineNodes).Where(node => node.Type == NodeType.Question).ToArray();
        foreach (var node in questions)
        {
            if (!_shell.Document.Nodes.TryGetValue(node.Id, out var documentNode) || documentNode.Question is not { } q)
                continue;
            var missing = UnassignedFilter switch
            {
                "Pool" => string.IsNullOrWhiteSpace(q.Pool) || q.Pool == QuestionBankService.UnassignedPool,
                "Difficulty" => string.IsNullOrWhiteSpace(q.Difficulty),
                "Question Type" => string.IsNullOrWhiteSpace(q.QuestionType),
                "Objective" => string.IsNullOrWhiteSpace(q.Objective),
                "Tags" => string.IsNullOrWhiteSpace(q.Tags),
                _ => string.IsNullOrWhiteSpace(q.Pool) || q.Pool == QuestionBankService.UnassignedPool
                    || string.IsNullOrWhiteSpace(q.Difficulty) || string.IsNullOrWhiteSpace(q.QuestionType)
                    || string.IsNullOrWhiteSpace(q.Objective) || string.IsNullOrWhiteSpace(q.Tags)
            };
            node.IsBulkSelected = missing;
        }
        SelectedQuestionCount = questions.Count(node => node.IsBulkSelected);
    }

    public void SetQuestionBulkSelection(string nodeId, bool selected)
    {
        var node = FlattenOutline(OutlineNodes).FirstOrDefault(item => item.Id == nodeId);
        if (node == null || node.Type != NodeType.Question) return;
        node.IsBulkSelected = selected;
        SelectedQuestionCount = FlattenOutline(OutlineNodes).Count(item => item.Type == NodeType.Question && item.IsBulkSelected);
    }

    private static IEnumerable<OutlineNodeViewModel> FlattenOutline(IEnumerable<OutlineNodeViewModel> nodes)
    {
        foreach (var node in nodes)
        {
            yield return node;
            foreach (var child in FlattenOutline(node.Children)) yield return child;
        }
    }

    [RelayCommand]
    private void Delete()
    {
        if (SelectedNode == null)
            return;

        _shell.Document.DeleteNode(SelectedNode.Id);
        ReconcileReviewStateAfterExamMutation();
        RefreshOutline();
    }

    public void RevealNode(string nodeId) => ApplySelection(nodeId, revealIfHidden: true);

    public void SelectNode(string nodeId) => ApplySelection(nodeId, revealIfHidden: false);

    private void ApplySelection(string nodeId, bool revealIfHidden)
    {
        if (revealIfHidden && !ContainsNode(nodeId) && !string.IsNullOrEmpty(SearchQuery))
            SearchQuery = string.Empty;

        var match = FindNode(nodeId);
        if (match == null)
            return;

        SelectedNode = match;
    }

    public void DropNode(string sourceId, string targetId)
    {
        var nodes = _shell.Document.Nodes;
        if (sourceId == targetId
            || !nodes.TryGetValue(sourceId, out var source)
            || !nodes.TryGetValue(targetId, out var target))
            return;

        if (source.Type == NodeType.Section && source.Section != null)
        {
            var sectionTarget = target.Type == NodeType.Section
                ? target
                : target.ParentId != null && nodes.TryGetValue(target.ParentId, out var parent)
                    ? parent
                    : null;
            if (sectionTarget?.Section == null || sectionTarget.Id == source.Id)
                return;

            _shell.Document.ReorderSection(source.Id, _shell.Document.Exam.Sections.IndexOf(sectionTarget.Section));
            return;
        }

        if (source.Type != NodeType.Question || source.Question == null)
            return;

        if (target.Type == NodeType.Section && target.Section != null)
        {
            _shell.Document.MoveQuestion(source.Id, target.Id, target.Section.Questions.Count);
            return;
        }

        if (target.Type == NodeType.Question
            && target.ParentId != null
            && target.Question != null
            && nodes.TryGetValue(target.ParentId, out var sectionNode)
            && sectionNode.Section != null)
        {
            var index = sectionNode.Section.Questions.IndexOf(target.Question);
            if (index >= 0)
                _shell.Document.MoveQuestion(source.Id, target.ParentId, index);
        }
    }

    private void ReconcileReviewStateAfterExamMutation()
    {
        // The document's Changed event is also used for dirty-state notifications and
        // may not fire for every later edit. Reconcile directly after deletion commands
        // so removed imported questions become available for restoration immediately.
        var restoredForReimport = SyncReviewImportStatuses();
        if (restoredForReimport > 0)
            AddTaskActivity($"Detected {restoredForReimport} previously imported question(s) deleted from the exam; selected them for restoration.");
        RefreshTaskCenter();
        ScheduleReviewDraftSave();
    }

    private void OnDocumentChanged()
    {
        // Also reconcile external mutations and document changes that raise Changed.
        ReconcileReviewStateAfterExamMutation();
        RefreshOutline();
        RefreshEditor();
        RefreshPreview();
        RefreshProblems();
    }

    private void OnSelectionChanged(string? nodeId)
    {
        SelectNode(nodeId ?? string.Empty);
        RefreshEditor();
        RefreshPreview();
    }

    private void OnProblemsChanged(IReadOnlyList<ValidationProblem> problems)
    {
        RefreshProblems();
    }

    private void RefreshOutline()
    {
        RefreshSummary();
        var selectedId = SelectedNode?.Id;

        if (string.IsNullOrWhiteSpace(SearchQuery) && IsOutlineStructureUnchanged())
        {
            foreach (var nodeVm in OutlineNodes)
                RefreshNode(nodeVm);
            return;
        }

        OutlineNodes.Clear();

        var nodes = string.IsNullOrWhiteSpace(SearchQuery)
            ? _shell.Document.Nodes.Values
            : _shell.Document.Search(SearchQuery);

        var examNode = nodes.FirstOrDefault(n => n.Type == NodeType.Exam);
        OutlineNodeViewModel? examVm = null;
        if (examNode != null)
        {
            examVm = new OutlineNodeViewModel(examNode, null, _shell.Document);
            OutlineNodes.Add(examVm);
            selectedId ??= examVm.Id;
        }

        var sectionParent = examVm;
        foreach (var section in nodes.Where(n => n.Type == NodeType.Section).OrderBy(n => _shell.Document.Exam.Sections.IndexOf(n.Section!)))
        {
            var sectionVm = new OutlineNodeViewModel(section, sectionParent, _shell.Document);
            if (sectionParent != null)
                sectionParent.Children.Add(sectionVm);
            else
                OutlineNodes.Add(sectionVm);

            selectedId ??= sectionVm.Id;

            foreach (var question in nodes.Where(n => n.Type == NodeType.Question && n.ParentId == section.Id)
                .OrderBy(n => n.Question!.No))
            {
                sectionVm.Children.Add(new OutlineNodeViewModel(question, sectionVm, _shell.Document));
            }
        }

        if (!string.IsNullOrEmpty(selectedId))
            SelectNode(selectedId);
    }

    private bool IsOutlineStructureUnchanged()
    {
        var sections = _shell.Document.Exam.Sections;
        if (OutlineNodes.Count != 1 || OutlineNodes[0].Type != NodeType.Exam)
            return false;

        var sectionNodes = OutlineNodes[0].Children;
        if (sectionNodes.Count != sections.Count)
            return false;

        for (int i = 0; i < sections.Count; i++)
        {
            var section = sections[i];
            var sectionVm = sectionNodes[i];
            if (sectionVm.Node.Section != section)
                return false;

            if (sectionVm.Children.Count != section.Questions.Count)
                return false;

            for (int j = 0; j < section.Questions.Count; j++)
            {
                if (sectionVm.Children[j].Node.Question != section.Questions[j])
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Opens the exam-level properties editor so the user can assign or repair
    /// the required provider without losing the current exam.
    /// </summary>
    public void ShowExamProperties()
    {
        var examNode = _shell.Document.Nodes.Values.FirstOrDefault(node => node.Type == NodeType.Exam);
        if (examNode is null)
            return;

        ApplySelection(examNode.Id, revealIfHidden: true);
        RefreshEditor();
        RefreshPreview();
    }

    private void RefreshEditor()
    {
        var nodeId = _shell.Document.SelectedNodeId;
        if (string.IsNullOrEmpty(nodeId) || !_shell.Document.Nodes.TryGetValue(nodeId, out var node))
        {
            EditorContent = null;
            return;
        }

        switch (node.Type)
        {
            case NodeType.Exam when EditorContent is ExamPropertiesViewModel examVm:
                examVm.SyncFromDocument();
                return;
            case NodeType.Section when EditorContent is SectionEditorViewModel sectionVm && sectionVm.SectionId == node.Id:
                sectionVm.SyncFromDocument();
                return;
            case NodeType.Question when EditorContent is QuestionEditorViewModel questionVm && questionVm.QuestionId == node.Id:
                questionVm.SyncFromDocument();
                return;
        }

        EditorContent = node.Type switch
        {
            NodeType.Exam => new ExamPropertiesViewModel(_shell),
            NodeType.Section => new SectionEditorViewModel(_shell, node.Id),
            NodeType.Question => new QuestionEditorViewModel(_shell, node.Id),
            _ => null
        };
    }

    private void RefreshPreview()
    {
        var questionId = _shell.Document.SelectedNodeId;
        if (string.IsNullOrEmpty(questionId)
            || !_shell.Document.Nodes.TryGetValue(questionId, out var node)
            || node.Type != NodeType.Question)
        {
            Preview = null;
            return;
        }

        Preview = new QuestionPreviewViewModel(node.Question!);
    }

    private void RefreshSummary()
    {
        var exam = _shell.Document.Exam;
        var questions = exam.Sections.Sum(section => section.Questions.Count);
        OutlineSummary =
            $"{Strings.Plural("Common_Questions", questions)} · {Strings.Plural("Common_Sections", exam.Sections.Count)} · {Strings.Plural("Outline_NeedsAttention", _shell.Document.Problems.Count)}";
    }

    private void RefreshProblems()
    {
        RefreshSummary();
        Problems.Clear();
        foreach (var problem in _shell.Document.Problems)
            Problems.Add(new ValidationProblemViewModel(problem, this));

        HasProblems = Problems.Count > 0;
        OnPropertyChanged(nameof(HasProblems));
    }

    private OutlineNodeViewModel? FirstSection() =>
        OutlineNodes.SelectMany(SectionsOf).FirstOrDefault();

    private static IEnumerable<OutlineNodeViewModel> SectionsOf(OutlineNodeViewModel node) =>
        node.Type == NodeType.Section ? [node] : node.Children.Where(child => child.Type == NodeType.Section);

    private OutlineNodeViewModel? FindNode(string nodeId)
    {
        foreach (var root in OutlineNodes)
        {
            if (root.Id == nodeId)
                return root;

            foreach (var section in root.Children)
            {
                if (section.Id == nodeId)
                {
                    root.IsExpanded = true;
                    return section;
                }

                var question = section.Children.FirstOrDefault(child => child.Id == nodeId);
                if (question == null)
                    continue;

                root.IsExpanded = true;
                section.IsExpanded = true;
                return question;
            }
        }

        return null;
    }

    private static void RefreshNode(OutlineNodeViewModel node)
    {
        node.Refresh();
        foreach (var child in node.Children)
            RefreshNode(child);
    }

    private bool ContainsNode(string nodeId) => FindNode(nodeId) != null;
    private sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }
}
