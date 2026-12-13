using CommunityToolkit.Mvvm.ComponentModel;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Shared;
using OpenExamSuite.Shared.Avalonia.ViewModels;
using System.Collections.ObjectModel;

namespace OpenExamSuite.Creator.ViewModels;

public sealed partial class ExamPropertiesViewModel : ViewModelBase
{
    private readonly ShellServices _shell;
    private bool _isSyncing;

    public ExamPropertiesViewModel(ShellServices shell)
    {
        _shell = shell;
        var props = _shell.Document.Exam.Properties;
        _title = props.Title;
        _code = props.Code;
        _instructions = props.Instructions;
        _passMark = props.Passmark / 10d;
        _timeLimit = props.TimeLimit;
        _hideAnswers = props.HideAnswers;
        _minimumAdvanceSchedulingHours = props.MinimumAdvanceSchedulingHours;
        _failureCooldownHours = props.FailureCooldownHours;
        _requiredPracticeAttempts = props.RequiredPracticeAttempts;
        _minimumPracticePassRatePercent = props.MinimumPracticePassRatePercent;
        _cancellationCutoffHours = props.CancellationCutoffHours;
        _noShowGraceMinutes = props.NoShowGraceMinutes;
        _allowPassedRetake = props.AllowPassedRetake;
        _maximumReschedules = props.MaximumReschedules;
        _maximumFailedRetakes = props.MaximumFailedRetakes;
        _providerId = props.ProviderId;
        _providerName = props.ProviderName;
        _blueprintAllocationMode = props.BlueprintAllocationMode;
        _blueprintQuestionCount = props.BlueprintQuestionCount;
        foreach (var provider in new ProviderCatalogService().LoadLocal().Where(p => p.Enabled).OrderBy(p => p.Name))
            ProviderOptions.Add(new ProviderChoice(provider.Id, provider.Name, $"{provider.Name} ({(provider.Published ? "Published" : "Draft")})"));
        if (!string.IsNullOrWhiteSpace(_providerId) && ProviderOptions.All(p => p.Id != _providerId))
            ProviderOptions.Add(new ProviderChoice(_providerId, _providerName, $"Unavailable provider ({_providerName})"));
        SelectedProvider = ProviderOptions.FirstOrDefault(p => p.Id == _providerId);
        RefreshQuestionBankSummary();
    }

    [ObservableProperty] private string _title;
    [ObservableProperty] private string _code;
    [ObservableProperty] private string _instructions;
    [ObservableProperty] private double _passMark;
    [ObservableProperty] private int _timeLimit;
    [ObservableProperty] private bool _hideAnswers;
    [ObservableProperty] private int _minimumAdvanceSchedulingHours = 24;
    [ObservableProperty] private int _failureCooldownHours = 24;
    [ObservableProperty] private int _requiredPracticeAttempts = 2;
    [ObservableProperty] private double _minimumPracticePassRatePercent = 70;
    [ObservableProperty] private int _cancellationCutoffHours = 24;
    [ObservableProperty] private int _noShowGraceMinutes = 15;
    [ObservableProperty] private bool _allowPassedRetake;
    [ObservableProperty] private int _maximumReschedules = 1;
    [ObservableProperty] private int _maximumFailedRetakes = 2;
    [ObservableProperty] private string _providerId = string.Empty;
    [ObservableProperty] private string _providerName = string.Empty;
    [ObservableProperty] private ProviderChoice? _selectedProvider;
    [ObservableProperty] private string _questionBankSummaryText = string.Empty;
    [ObservableProperty] private string _questionBankPublishReadinessText = string.Empty;
    [ObservableProperty] private string _blueprintAllocationMode = "QuestionCount";
    [ObservableProperty] private int _blueprintQuestionCount;

    public ObservableCollection<string> BlueprintAllocationModes { get; } = ["QuestionCount", "Weight"];

    public ObservableCollection<ProviderChoice> ProviderOptions { get; } = [];

    public sealed record ProviderChoice(string Id, string Name, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    public int ScaledPassMark => (int)Math.Round(PassMark * 10, MidpointRounding.AwayFromZero);

    partial void OnTitleChanged(string value) => Commit();
    partial void OnCodeChanged(string value) => Commit();
    partial void OnInstructionsChanged(string value) => Commit();
    partial void OnPassMarkChanged(double value) => Commit();
    partial void OnTimeLimitChanged(int value) => Commit();
    partial void OnHideAnswersChanged(bool value) => Commit();
    partial void OnMinimumAdvanceSchedulingHoursChanged(int value) => Commit();
    partial void OnFailureCooldownHoursChanged(int value) => Commit();
    partial void OnRequiredPracticeAttemptsChanged(int value) => Commit();
    partial void OnMinimumPracticePassRatePercentChanged(double value) => Commit();
    partial void OnCancellationCutoffHoursChanged(int value) => Commit();
    partial void OnNoShowGraceMinutesChanged(int value) => Commit();
    partial void OnAllowPassedRetakeChanged(bool value) => Commit();
    partial void OnMaximumReschedulesChanged(int value) => Commit();
    partial void OnMaximumFailedRetakesChanged(int value) => Commit();
    partial void OnBlueprintAllocationModeChanged(string value) => Commit();
    partial void OnBlueprintQuestionCountChanged(int value) => Commit();

    partial void OnSelectedProviderChanged(ProviderChoice? value)
    {
        ProviderId = value?.Id ?? string.Empty;
        ProviderName = value?.Name ?? string.Empty;
        Commit();
    }

    private void RefreshQuestionBankSummary()
    {
        var summary = new OpenExamSuite.Creator.Engine.Services.QuestionBankService()
            .GetSummary(_shell.Document.Exam);
        QuestionBankSummaryText =
            $"Practice: {summary.ActivePracticeQuestions} active   •   Real exam: {summary.ActiveRealExamQuestions} active   •   Unassigned: {summary.ActiveUnassignedQuestions}   •   Retired: {summary.InactiveQuestions}";
        var publishIssues = new OpenExamSuite.Creator.Engine.Services.QuestionBankService()
            .ValidateForPublishing(_shell.Document.Exam);
        QuestionBankPublishReadinessText = publishIssues.Count == 0
            ? "Ready to publish: question pools, active questions and answer configuration are valid."
            : $"Not ready to publish ({publishIssues.Count} issue(s)): {string.Join(" • ", publishIssues.Select(issue => issue.Message).Distinct().Take(3))}";
    }

    private void Commit()
    {
        if (_isSyncing)
            return;

        _shell.Document.UpdateExamProperties(new Properties
        {
            Title = Title,
            Code = Code,
            Instructions = Instructions,
            Passmark = PassMark * 10d,
            TimeLimit = TimeLimit,
            HideAnswers = HideAnswers,
            MinimumAdvanceSchedulingHours = Math.Clamp(MinimumAdvanceSchedulingHours, 24, 8760),
            FailureCooldownHours = Math.Clamp(FailureCooldownHours, 0, 8760),
            RequiredPracticeAttempts = Math.Clamp(RequiredPracticeAttempts, 0, 100),
            MinimumPracticePassRatePercent = Math.Clamp(MinimumPracticePassRatePercent, 0, 100),
            CancellationCutoffHours = Math.Clamp(CancellationCutoffHours, 0, 8760),
            NoShowGraceMinutes = Math.Clamp(NoShowGraceMinutes, 0, 1440),
            AllowPassedRetake = AllowPassedRetake,
            MaximumReschedules = Math.Clamp(MaximumReschedules, 0, 20),
            MaximumFailedRetakes = Math.Clamp(MaximumFailedRetakes, 0, 100),
            ProviderId = ProviderId,
            ProviderName = ProviderName,
            Version = _shell.Document.Exam.Properties.Version,
            ExamId = _shell.Document.Exam.Properties.ExamId,
            QuestionBankId = _shell.Document.Exam.Properties.QuestionBankId,
            QuestionBankVersion = _shell.Document.Exam.Properties.QuestionBankVersion,
            BlueprintAllocationMode = BlueprintAllocationMode,
            BlueprintQuestionCount = Math.Clamp(BlueprintQuestionCount, 0, 10000)
        });
    }

    internal void SyncFromDocument()
    {
        RefreshQuestionBankSummary();
        var props = _shell.Document.Exam.Properties;
        if (Title != props.Title
            || Code != props.Code
            || Instructions != props.Instructions
            || Math.Abs(PassMark - props.Passmark / 10d) > 0.001
            || TimeLimit != props.TimeLimit
            || HideAnswers != props.HideAnswers
            || MinimumAdvanceSchedulingHours != props.MinimumAdvanceSchedulingHours
            || FailureCooldownHours != props.FailureCooldownHours
            || RequiredPracticeAttempts != props.RequiredPracticeAttempts
            || Math.Abs(MinimumPracticePassRatePercent - props.MinimumPracticePassRatePercent) > .001
            || CancellationCutoffHours != props.CancellationCutoffHours
            || NoShowGraceMinutes != props.NoShowGraceMinutes
            || AllowPassedRetake != props.AllowPassedRetake
            || MaximumReschedules != props.MaximumReschedules
            || MaximumFailedRetakes != props.MaximumFailedRetakes
            || ProviderId != props.ProviderId
            || ProviderName != props.ProviderName
            || BlueprintAllocationMode != props.BlueprintAllocationMode
            || BlueprintQuestionCount != props.BlueprintQuestionCount)
        {
            _isSyncing = true;
            try
            {
                Title = props.Title;
                Code = props.Code;
                Instructions = props.Instructions;
                PassMark = props.Passmark / 10d;
                TimeLimit = props.TimeLimit;
                HideAnswers = props.HideAnswers;
                MinimumAdvanceSchedulingHours = props.MinimumAdvanceSchedulingHours;
                FailureCooldownHours = props.FailureCooldownHours;
                RequiredPracticeAttempts = props.RequiredPracticeAttempts;
                MinimumPracticePassRatePercent = props.MinimumPracticePassRatePercent;
                CancellationCutoffHours = props.CancellationCutoffHours;
                NoShowGraceMinutes = props.NoShowGraceMinutes;
                AllowPassedRetake = props.AllowPassedRetake;
                MaximumReschedules = props.MaximumReschedules;
                MaximumFailedRetakes = props.MaximumFailedRetakes;
                ProviderId = props.ProviderId;
                ProviderName = props.ProviderName;
                BlueprintAllocationMode = props.BlueprintAllocationMode;
                BlueprintQuestionCount = props.BlueprintQuestionCount;
                if (!string.IsNullOrWhiteSpace(ProviderId) && ProviderOptions.All(p => p.Id != ProviderId))
                    ProviderOptions.Add(new ProviderChoice(ProviderId, ProviderName, $"Unavailable provider ({ProviderName})"));
                SelectedProvider = ProviderOptions.FirstOrDefault(p => p.Id == ProviderId);
            }
            finally
            {
                _isSyncing = false;
            }
        }
    }
}
