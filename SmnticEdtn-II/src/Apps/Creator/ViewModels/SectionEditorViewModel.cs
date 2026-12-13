using CommunityToolkit.Mvvm.ComponentModel;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Shared.Avalonia.ViewModels;

namespace OpenExamSuite.Creator.ViewModels;

public sealed partial class SectionEditorViewModel : ViewModelBase
{
    private readonly ShellServices _shell;
    private readonly string _sectionId;
    private bool _isSyncing;

    public string SectionId => _sectionId;

    public SectionEditorViewModel(ShellServices shell, string sectionId)
    {
        _shell = shell;
        _sectionId = sectionId;
        if (_shell.Document.Nodes.TryGetValue(sectionId, out var node) && node.Section != null)
        {
            _name = node.Section.Title;
            _blueprintQuestionCount = node.Section.BlueprintQuestionCount;
            _blueprintWeightPercent = node.Section.BlueprintWeightPercent;
        }
        else
        {
            _name = string.Empty;
        }
    }

    [ObservableProperty] private string _name;
    [ObservableProperty] private int _blueprintQuestionCount;
    [ObservableProperty] private double _blueprintWeightPercent;

    partial void OnNameChanged(string value)
    {
        if (_isSyncing)
            return;
        _shell.Document.UpdateSectionName(_sectionId, value);
    }

    partial void OnBlueprintQuestionCountChanged(int value) => CommitBlueprint();
    partial void OnBlueprintWeightPercentChanged(double value) => CommitBlueprint();

    private void CommitBlueprint()
    {
        if (!_isSyncing)
            _shell.Document.UpdateSectionBlueprint(_sectionId, BlueprintQuestionCount, BlueprintWeightPercent);
    }

    internal void SyncFromDocument()
    {
        if (!_shell.Document.Nodes.TryGetValue(_sectionId, out var node) || node.Section == null)
            return;

        if (Name != node.Section.Title
            || BlueprintQuestionCount != node.Section.BlueprintQuestionCount
            || Math.Abs(BlueprintWeightPercent - node.Section.BlueprintWeightPercent) > 0.001)
        {
            _isSyncing = true;
            try
            {
                Name = node.Section.Title;
                BlueprintQuestionCount = node.Section.BlueprintQuestionCount;
                BlueprintWeightPercent = node.Section.BlueprintWeightPercent;
            }
            finally
            {
                _isSyncing = false;
            }
        }
    }
}
