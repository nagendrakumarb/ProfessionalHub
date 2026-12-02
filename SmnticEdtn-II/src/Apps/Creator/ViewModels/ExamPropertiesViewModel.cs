using CommunityToolkit.Mvvm.ComponentModel;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Shared;
using OpenExamSuite.Shared.Avalonia.ViewModels;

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
        _passMark = props.Passmark;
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

    public int ScaledPassMark => (int)PassMark * 10;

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

    private void Commit()
    {
        if (_isSyncing)
            return;

        _shell.Document.UpdateExamProperties(new Properties
        {
            Title = Title,
            Code = Code,
            Instructions = Instructions,
            Passmark = PassMark,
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
            Version = _shell.Document.Exam.Properties.Version
        });
    }

    internal void SyncFromDocument()
    {
        var props = _shell.Document.Exam.Properties;
        if (Title != props.Title
            || Code != props.Code
            || Instructions != props.Instructions
            || Math.Abs(PassMark - props.Passmark) > 0.001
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
            || MaximumFailedRetakes != props.MaximumFailedRetakes)
        {
            _isSyncing = true;
            try
            {
                Title = props.Title;
                Code = props.Code;
                Instructions = props.Instructions;
                PassMark = props.Passmark;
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
            }
            finally
            {
                _isSyncing = false;
            }
        }
    }
}
