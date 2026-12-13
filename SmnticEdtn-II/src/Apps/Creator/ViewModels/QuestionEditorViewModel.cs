using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Shared;
using OpenExamSuite.Shared.Avalonia.ViewModels;

namespace OpenExamSuite.Creator.ViewModels;

public sealed partial class QuestionEditorViewModel : ViewModelBase
{
    private readonly ShellServices _shell;
    private readonly string _questionId;
    private bool _isSyncing;

    public string QuestionId => _questionId;

    public QuestionEditorViewModel(ShellServices shell, string questionId)
    {
        _shell = shell;
        _questionId = questionId;
        Reload();
    }

    [ObservableProperty] private string _text = string.Empty;
    [ObservableProperty] private string _explanation = string.Empty;
    [ObservableProperty] private bool _isMultipleChoice;
    [ObservableProperty] private Bitmap? _image;
    [ObservableProperty] private bool _hasImage;
    [ObservableProperty] private string _pool = "Practice";
    [ObservableProperty] private string _difficulty = "Intermediate";
    [ObservableProperty] private string _objective = string.Empty;
    [ObservableProperty] private string _tags = string.Empty;
    [ObservableProperty] private double _marks = 1;
    [ObservableProperty] private double _negativeMarks;
    [ObservableProperty] private bool _isActive = true;

    public ObservableCollection<string> PoolOptions { get; } = ["Practice", "Real Exam", "Unassigned"];
    public ObservableCollection<string> DifficultyOptions { get; } = ["Foundational", "Intermediate", "Advanced"];
    public ObservableCollection<OptionViewModel> Options { get; } = [];

    [RelayCommand]
    private async Task AddImageAsync()
    {
        var path = await _shell.Dialogs.PickOpenFileAsync("Select image", new FilePickerFileType("Image")
        {
            Patterns = ["*.png", "*.jpg", "*.jpeg", "*.gif", "*.bmp"],
            MimeTypes = ["image/png", "image/jpeg"]
        });

        if (string.IsNullOrEmpty(path))
            return;

        var bytes = await File.ReadAllBytesAsync(path);
        _shell.Document.UpdateQuestionImage(_questionId, bytes);
        ReloadImage(bytes);
    }

    [RelayCommand]
    private void RemoveImage()
    {
        _shell.Document.UpdateQuestionImage(_questionId, null);
        Image = null;
        HasImage = false;
    }

    [RelayCommand]
    private void AddOption()
    {
        _shell.Document.AddOption(_questionId);
        ReloadOptions();
    }

    [RelayCommand]
    private void ToggleMultipleChoice()
    {
        _shell.Document.SetQuestionMultipleChoice(_questionId, !IsMultipleChoice);
    }

    partial void OnTextChanged(string value)
    {
        if (_isSyncing)
            return;
        _shell.Document.UpdateQuestionText(_questionId, value);
    }

    partial void OnExplanationChanged(string value)
    {
        if (_isSyncing)
            return;
        _shell.Document.UpdateQuestionExplanation(_questionId, value);
    }

    partial void OnIsMultipleChoiceChanged(bool value)
    {
        if (_isSyncing)
            return;
        _shell.Document.SetQuestionMultipleChoice(_questionId, value);
        ReloadOptions();
    }

    partial void OnPoolChanged(string value) => CommitBankMetadata();
    partial void OnDifficultyChanged(string value) => CommitBankMetadata();
    partial void OnObjectiveChanged(string value) => CommitBankMetadata();
    partial void OnTagsChanged(string value) => CommitBankMetadata();
    partial void OnMarksChanged(double value) => CommitBankMetadata();
    partial void OnNegativeMarksChanged(double value) => CommitBankMetadata();
    partial void OnIsActiveChanged(bool value) => CommitBankMetadata();

    private void CommitBankMetadata()
    {
        if (_isSyncing)
            return;

        _shell.Document.UpdateQuestionBankMetadata(
            _questionId,
            Pool,
            Difficulty,
            IsMultipleChoice ? "MultipleChoice" : "SingleChoice",
            Objective,
            Tags,
            Marks,
            IsActive,
            NegativeMarks);
    }

    internal void Reload()
    {
        if (!_shell.Document.Nodes.TryGetValue(_questionId, out var node) || node.Question == null)
            return;

        _isSyncing = true;
        try
        {
            var question = node.Question;
            Text = question.Text;
            Explanation = question.Explanation;
            IsMultipleChoice = question.IsMultipleChoice;
            Pool = question.Pool;
            Difficulty = question.Difficulty;
            Objective = question.Objective;
            Tags = question.Tags;
            Marks = question.Marks;
            NegativeMarks = question.NegativeMarks;
            IsActive = question.IsActive;
            ReloadImage(question.ImageData);
            ReloadOptions();
        }
        finally
        {
            _isSyncing = false;
        }
    }

    internal void SyncFromDocument()
    {
        if (!_shell.Document.Nodes.TryGetValue(_questionId, out var node) || node.Question == null)
            return;

        var question = node.Question;
        if (Text != question.Text || Explanation != question.Explanation || IsMultipleChoice != question.IsMultipleChoice
            || Pool != question.Pool || Difficulty != question.Difficulty || Objective != question.Objective
            || Tags != question.Tags || Math.Abs(Marks - question.Marks) > 0.0001
            || Math.Abs(NegativeMarks - question.NegativeMarks) > 0.0001 || IsActive != question.IsActive)
        {
            _isSyncing = true;
            try
            {
                Text = question.Text;
                Explanation = question.Explanation;
                IsMultipleChoice = question.IsMultipleChoice;
                Pool = question.Pool;
                Difficulty = question.Difficulty;
                Objective = question.Objective;
                Tags = question.Tags;
                Marks = question.Marks;
                NegativeMarks = question.NegativeMarks;
                IsActive = question.IsActive;
            }
            finally
            {
                _isSyncing = false;
            }
        }

        var currentAnswers = question.Answers.ToHashSet();
        var optionsChanged = Options.Count != question.Options.Count;
        if (!optionsChanged)
        {
            for (int i = 0; i < Options.Count; i++)
            {
                if (Options[i].Letter != question.Options[i].Alphabet.ToString()
                    || Options[i].Text != question.Options[i].Text
                    || Options[i].IsCorrect != currentAnswers.Contains(question.Options[i].Alphabet))
                {
                    optionsChanged = true;
                    break;
                }
            }
        }

        if (optionsChanged)
        {
            ReloadOptions();
        }

        if ((question.ImageData == null && HasImage) || (question.ImageData != null && !HasImage))
        {
            ReloadImage(question.ImageData);
        }
    }

    private void ReloadOptions()
    {
        Options.Clear();
        if (!_shell.Document.Nodes.TryGetValue(_questionId, out var node) || node.Question == null)
            return;

        var answers = node.Question.Answers.ToHashSet();
        foreach (var option in node.Question.Options)
        {
            Options.Add(new OptionViewModel(_shell, _questionId, option, answers.Contains(option.Alphabet)));
        }
    }

    private void ReloadImage(byte[]? data)
    {
        if (data == null || data.Length == 0)
        {
            Image = null;
            HasImage = false;
            return;
        }

        try
        {
            using var stream = new MemoryStream(data);
            Image = new Bitmap(stream);
            HasImage = true;
        }
        catch
        {
            Image = null;
            HasImage = false;
        }
    }
}

public sealed partial class OptionViewModel : ViewModelBase
{
    private readonly ShellServices _shell;
    private readonly string _questionId;
    private readonly Option _option;

    public OptionViewModel(ShellServices shell, string questionId, Option option, bool isCorrect)
    {
        _shell = shell;
        _questionId = questionId;
        _option = option;
        _text = option.Text;
        _isCorrect = isCorrect;
    }

    public string Letter => _option.Alphabet.ToString();

    [ObservableProperty] private string _text;
    [ObservableProperty] private bool _isCorrect;

    partial void OnTextChanged(string value) => _shell.Document.UpdateOptionText(_questionId, Letter, value);

    partial void OnIsCorrectChanged(bool value) => _shell.Document.SetOptionCorrect(_questionId, Letter, value);
}
