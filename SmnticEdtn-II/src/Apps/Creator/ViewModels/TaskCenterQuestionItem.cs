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

    [ObservableProperty]
    private TaskCenterQuestionStatus status;

    [ObservableProperty]
    private bool isSelected = true;

    public TaskCenterQuestionItem(string recordId, DocumentImportRecord record, BulkQuestionDraft draft)
    {
        RecordId = recordId;
        Record = record;
        Draft = draft;
        Status = record.RequiresHumanReview
            ? TaskCenterQuestionStatus.NeedsReview
            : TaskCenterQuestionStatus.Extracted;
    }

    public override string ToString()
    {
        var text = string.IsNullOrWhiteSpace(Draft.Text) ? "(visual or empty question)" : Draft.Text;
        return $"{Record.Ordinal}. [{Status}] {text}";
    }
}
