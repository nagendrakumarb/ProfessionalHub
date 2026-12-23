using CommunityToolkit.Mvvm.ComponentModel;
using OpenExamSuite.Creator.Engine.Services;
using OpenExamSuite.Creator.Services;

namespace OpenExamSuite.Creator.ViewModels;

public enum TaskCenterQuestionStatus
{
    Extracted,
    NeedsReview,
    Reviewed,
    Imported
}

public sealed partial class TaskCenterQuestionItem : ObservableObject
{
    public string RecordId { get; }
    public DocumentImportRecord Record { get; }
    public BulkQuestionDraft Draft { get; }

    /// <summary>Stable, human-facing position in this review run; independent of source ordinals.</summary>
    [ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(ListTitle))]
    private int displayNumber;

    public string ListTitle =>
        $"Question {DisplayNumber:000} · {Status switch
        {
            TaskCenterQuestionStatus.NeedsReview => "Needs review",
            TaskCenterQuestionStatus.Reviewed => "Reviewed",
            TaskCenterQuestionStatus.Imported => "Imported",
            _ => "Extracted"
        }}";

    public string ListSummary => !string.IsNullOrWhiteSpace(Draft.Text)
        ? Draft.Text.Trim()
        : Draft.Images.Count > 0
            ? "Image-based question — inspect the source visual and enter wording if needed."
            : "Question wording was not detected. Enter or correct it in the editor.";

    public bool HasSource => !string.IsNullOrWhiteSpace(Record.SourceLocation);

    public string ListSource => string.IsNullOrWhiteSpace(Record.SourceLocation)
        ? string.Empty
        : Record.SourceLocation;

    [ObservableProperty]
    private TaskCenterQuestionStatus status;

    [ObservableProperty]
    private bool isSelected = true;

    public TaskCenterQuestionItem(string recordId, DocumentImportRecord record, BulkQuestionDraft draft)
    {
        RecordId = recordId;
        Record = record;
        Draft = draft;
        Status = TaskCenterQuestionStatus.NeedsReview;
    }

    public void NotifyDraftChanged() => OnPropertyChanged(nameof(ListSummary));

    public override string ToString() => ListTitle;
}
