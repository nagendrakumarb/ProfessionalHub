using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OpenExamSuite.Creator.Engine.Models;
using OpenExamSuite.Shared;
using OpenExamSuite.Shared.Enums;
using OpenExamSuite.Shared.Utilities;

namespace OpenExamSuite.Creator.Engine.Services;

/// <summary>
/// Document orchestration for the Avalonia Creator: load, save, dirty tracking, selection,
/// search, reorder, duplicate, undo coalescing, validation, and recovery-copy management.
/// The underlying <see cref="Exam"/> schema is unchanged; session IDs are maintained in memory.
/// </summary>
public sealed class CreatorDocument
{
    private const int MaxUndoStack = 50;
    private const int CoalesceMilliseconds = 400;

    private readonly Reader _reader;
    private readonly Writer _writer;
    private readonly ILogger<CreatorDocument> _logger;
    private readonly List<DocumentSnapshot> _undoStack = [];
    private readonly List<DocumentSnapshot> _redoStack = [];
    private readonly Dictionary<string, DocumentNode> _nodes = new(StringComparer.Ordinal);

    private Exam _exam = new();
    private string? _filePath;
    private string? _selectedNodeId;
    private bool _isDirty;
    private bool _isLegacy;
    private bool _questionBankDirty;
    private bool _hasDocument;
    private DateTime _lastTextEdit = DateTime.MinValue;
    private bool _coalescing;

    public CreatorDocument(Reader reader, Writer writer, ILogger<CreatorDocument>? logger = null)
    {
        _reader = reader;
        _writer = writer;
        _logger = logger ?? NullLogger<CreatorDocument>.Instance;
    }

    public event Action? Changed;
    public event Action<string?>? SelectionChanged;
    public event Action<IReadOnlyList<ValidationProblem>>? ProblemsChanged;

    /// <summary>Raised once an exam has been created or loaded. The host shows the workspace.</summary>
    public event Action? Opened;

    public Exam Exam => _exam;

    public string? FilePath => _filePath;

    /// <summary>True once an exam has been created or loaded. The Creator start screen shows while false.</summary>
    public bool HasDocument => _hasDocument;

    public bool IsDirty
    {
        get => _isDirty;
        private set
        {
            if (_isDirty == value)
                return;

            _isDirty = value;
            Changed?.Invoke();
        }
    }

    public bool IsLegacy => _isLegacy;

    public string? SelectedNodeId
    {
        get => _selectedNodeId;
        set
        {
            if (_selectedNodeId == value)
                return;

            _selectedNodeId = value;
            SelectionChanged?.Invoke(value);
        }
    }

    public IReadOnlyDictionary<string, DocumentNode> Nodes => _nodes;

    public bool CanUndo => _undoStack.Count > 0;

    public bool CanRedo => _redoStack.Count > 0;

    public IReadOnlyList<ValidationProblem> Problems { get; private set; } = Array.Empty<ValidationProblem>();

    public DocumentLoadResult NewDocument()
    {
        _exam = new Exam
        {
            Properties = new Properties
            {
                Title = "Untitled Exam",
                Code = string.Empty,
                Instructions = string.Empty,
                Passmark = 700,
                TimeLimit = 60,
                HideAnswers = false
            }
        };
        _filePath = null;
        _isLegacy = false;
        _questionBankDirty = false;
        RebuildNodes();
        ClearUndoRedo();
        IsDirty = false;
        SelectedNodeId = _nodes.Values.First(n => n.Type == NodeType.Exam).Id;
        Revalidate();
        _hasDocument = true;
        Opened?.Invoke();
        return DocumentLoadResult.Ok(string.Empty, false);
    }

    /// <summary>Drops the open exam and returns to the start screen. Does not raise <see cref="Opened"/>.</summary>
    public void CloseDocument()
    {
        _exam = new Exam();
        _filePath = null;
        _isLegacy = false;
        _questionBankDirty = false;
        _nodes.Clear();
        ClearUndoRedo();
        Problems = [];
        _hasDocument = false;
        _coalescing = false;
        _isDirty = false;
        _selectedNodeId = null;
        ProblemsChanged?.Invoke(Problems);
        SelectionChanged?.Invoke(null);
        Changed?.Invoke();
    }

    public DocumentLoadResult Load(string filePath)
    {
        var result = _reader.FromOefFile(filePath);
        if (!result.Success || result.Exam == null)
            return DocumentLoadResult.Fail(result.Error, filePath);

        _exam = result.Exam;
        _filePath = filePath;
        _isLegacy = result.IsLegacy;
        _questionBankDirty = false;
        RebuildNodes();
        ClearUndoRedo();
        IsDirty = false;

        var firstSection = _nodes.Values.FirstOrDefault(n => n.Type == NodeType.Section);
        SelectedNodeId = firstSection?.Id ?? _nodes.Values.First(n => n.Type == NodeType.Exam).Id;

        Revalidate();
        _logger.LogInformation("Loaded exam '{Title}' from '{FilePath}'.", _exam.Properties.Title, filePath);
        _hasDocument = true;
        Opened?.Invoke();
        return DocumentLoadResult.Ok(filePath, result.IsLegacy);
    }

    public DocumentLoadResult LoadJson(string filePath)
    {
        var result = _reader.FromJsonFile(filePath);
        if (!result.Success || result.Exam == null)
            return DocumentLoadResult.Fail(result.Error, filePath);

        _exam = result.Exam;
        _filePath = Path.ChangeExtension(filePath, ".oef");
        _isLegacy = false;
        _questionBankDirty = false;
        RebuildNodes();
        ClearUndoRedo();
        IsDirty = true;

        var firstSection = _nodes.Values.FirstOrDefault(n => n.Type == NodeType.Section);
        SelectedNodeId = firstSection?.Id ?? _nodes.Values.First(n => n.Type == NodeType.Exam).Id;

        Revalidate();
        _hasDocument = true;
        Opened?.Invoke();
        return DocumentLoadResult.Ok(_filePath, false);
    }

    public DocumentLoadResult LoadXml(string filePath)
    {
        var result = _reader.FromXmlFile(filePath);
        if (!result.Success || result.Exam == null)
            return DocumentLoadResult.Fail(result.Error, filePath);

        _exam = result.Exam;
        _filePath = Path.ChangeExtension(filePath, ".oef");
        _isLegacy = false;
        _questionBankDirty = false;
        RebuildNodes();
        ClearUndoRedo();
        IsDirty = true;

        var firstSection = _nodes.Values.FirstOrDefault(n => n.Type == NodeType.Section);
        SelectedNodeId = firstSection?.Id ?? _nodes.Values.First(n => n.Type == NodeType.Exam).Id;

        Revalidate();
        _hasDocument = true;
        Opened?.Invoke();
        return DocumentLoadResult.Ok(_filePath, false);
    }

    public DocumentLoadResult LoadRecovered(string recoveryPath, string? originalPath)
    {
        var loaded = Load(recoveryPath);
        if (!loaded.Success)
            return loaded;

        _filePath = string.IsNullOrWhiteSpace(originalPath) ? null : originalPath;
        _isLegacy = false;
        IsDirty = true;
        return DocumentLoadResult.Ok(_filePath ?? string.Empty, false);
    }

    public DocumentSaveResult Save(string? filePath = null)
    {
        var target = filePath ?? _filePath;
        if (string.IsNullOrWhiteSpace(target))
            return DocumentSaveResult.Fail(ExamIoError.WriteFailed, "A file name is required.");

        var previousBankVersion = _exam.Properties.QuestionBankVersion;
        if (_questionBankDirty)
            _exam.Properties.QuestionBankVersion = previousBankVersion == int.MaxValue
                ? int.MaxValue
                : previousBankVersion + 1;

        var result = _writer.ToOef(_exam, target);
        if (!result.Success)
        {
            _exam.Properties.QuestionBankVersion = previousBankVersion;
            return DocumentSaveResult.Fail(result.Error, result.Detail);
        }

        _questionBankDirty = false;

        _filePath = target;
        _isLegacy = false;
        _isDirty = false;
        _coalescing = false;
        Changed?.Invoke();
        _logger.LogInformation("Saved exam '{Title}' to '{FilePath}'.", _exam.Properties.Title, target);
        return DocumentSaveResult.Ok(target);
    }

    /// <summary>
    /// Writes the current exam to <paramref name="filePath"/> without changing the open path,
    /// the dirty flag, or the selection. Used for preview and autosave copies.
    /// </summary>
    public DocumentSaveResult WriteCopy(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return DocumentSaveResult.Fail(ExamIoError.WriteFailed, "A file name is required.");

        var result = _writer.ToOef(_exam, filePath);
        return result.Success
            ? DocumentSaveResult.Ok(filePath)
            : DocumentSaveResult.Fail(result.Error, result.Detail);
    }

    public DocumentSaveResult SaveJson(string filePath)
    {
        var result = _writer.ToJson(_exam, filePath);
        if (!result.Success)
            return DocumentSaveResult.Fail(result.Error, result.Detail);

        return DocumentSaveResult.Ok(filePath);
    }

    public DocumentSaveResult SaveXml(string filePath)
    {
        var result = _writer.ToXml(_exam, filePath);
        if (!result.Success)
            return DocumentSaveResult.Fail(result.Error, result.Detail);

        return DocumentSaveResult.Ok(filePath);
    }

    public DocumentSaveResult SavePdf(string filePath)
    {
        var result = _writer.ToPdf(_exam, filePath);
        if (!result.Success)
            return DocumentSaveResult.Fail(result.Error, result.Detail);

        return DocumentSaveResult.Ok(filePath);
    }

    public void MarkDirty()
    {
        IsDirty = true;
    }

    // ---- Node creation -----------------------------------------------------------------------

    public DocumentNode AddSection(string? title = null)
    {
        PushUndo("Add section");
        var section = new Section { Id = Guid.NewGuid().ToString("N"), Title = title ?? NewSectionName() };
        _exam.Sections.Add(section);
        var sectionIndex = _exam.Sections.Count - 1;
        var node = new DocumentNode(section.Id, NodeType.Section) { Section = section };
        _nodes[node.Id] = node;
        RenumberQuestions();
        Revalidate();
        SelectedNodeId = node.Id;
        return node;
    }

    /// <summary>
    /// Adds a complete import batch as one undoable document operation. Existing manual
    /// question editing remains unchanged; imported questions enter the same canonical OEF.
    /// </summary>
    public IReadOnlyList<DocumentNode> ImportQuestions(string sectionId, IEnumerable<BulkQuestionDraft> drafts)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        if (!_nodes.TryGetValue(sectionId, out var sectionNode) || sectionNode.Section == null)
            throw new ArgumentException("Section not found.", nameof(sectionId));

        var requested = drafts.ToArray();
        if (requested.Length == 0)
            return Array.Empty<DocumentNode>();
        if (requested.Any(draft => draft == null))
            throw new ArgumentException("Import drafts cannot contain null entries.", nameof(drafts));

        // ImportIdentity is persisted with the question, so replay after a crash is
        // idempotent even when the Task Center status snapshot was not yet saved.
        var existingIdentities = _exam.Sections
            .SelectMany(section => section.Questions)
            .Select(question => question.ImportIdentity)
            .Where(identity => !string.IsNullOrWhiteSpace(identity))
            .ToHashSet(StringComparer.Ordinal);
        var imported = requested
            .Where(draft => string.IsNullOrWhiteSpace(draft.ImportIdentity)
                || existingIdentities.Add(draft.ImportIdentity))
            .ToArray();
        if (imported.Length == 0)
            return Array.Empty<DocumentNode>();

        PushUndo($"Import {imported.Length} questions");
        var section = sectionNode.Section;
        var nodes = new List<DocumentNode>(imported.Length);
        foreach (var draft in imported)        {
            var question = draft.ToQuestion(section.Questions.Count + 1);
            question.Id = Guid.NewGuid().ToString("N");
            question.Pool = "Practice";
            section.Questions.Add(question);
            nodes.Add(new DocumentNode(question.Id, NodeType.Question, sectionNode.Id) { Question = question });
        }

        RenumberQuestions();
        RebuildNodes();
        Revalidate();
        SelectedNodeId = nodes[^1].Id;
        return nodes;
    }

    public DocumentNode AddQuestion(string sectionId)
    {
        if (!_nodes.TryGetValue(sectionId, out var sectionNode) || sectionNode.Section == null)
            throw new ArgumentException("Section not found", nameof(sectionId));

        PushUndo("Add question");
        var question = new Question
        {
            Id = Guid.NewGuid().ToString("N"),
            Pool = "Practice",
            No = sectionNode.Section.Questions.Count + 1,
            Text = string.Empty,
            Options = CreateDefaultOptions()
        };
        sectionNode.Section.Questions.Add(question);
        var node = new DocumentNode(question.Id, NodeType.Question, sectionNode.Id) { Question = question };
        _nodes[node.Id] = node;
        Revalidate();
        SelectedNodeId = node.Id;
        return node;
    }

    public void DuplicateNode(string nodeId)
    {
        if (!_nodes.TryGetValue(nodeId, out var node))
            return;

        switch (node.Type)
        {
            case NodeType.Section when node.Section != null:
                PushUndo("Duplicate section");
                var clonedSection = CloneSection(node.Section);
                var insertIndex = _exam.Sections.IndexOf(node.Section) + 1;
                _exam.Sections.Insert(insertIndex, clonedSection);
                RebuildNodes();
                RenumberQuestions();
                Revalidate();
                SelectedNodeId = _nodes.Values.First(n => n.Section == clonedSection).Id;
                break;

            case NodeType.Question when node.Question != null && node.ParentId != null
                && _nodes.TryGetValue(node.ParentId, out var parentNode) && parentNode.Section != null:
                PushUndo("Duplicate question");
                var clonedQuestion = CloneQuestion(node.Question, newIdentity: true);
                var qIndex = parentNode.Section.Questions.IndexOf(node.Question) + 1;
                parentNode.Section.Questions.Insert(qIndex, clonedQuestion);
                RebuildNodes();
                RenumberQuestions();
                Revalidate();
                SelectedNodeId = _nodes.Values.Last(n => n.Question == clonedQuestion).Id;
                break;
        }
    }

    public void DeleteNodes(IEnumerable<string> nodeIds)
    {
        var ids = nodeIds.Distinct(StringComparer.Ordinal).ToArray();
        var questions = ids
            .Where(id => _nodes.TryGetValue(id, out var node) && node.Type == NodeType.Question && node.Question != null && node.ParentId != null)
            .Select(id => _nodes[id])
            .ToArray();
        if (questions.Length == 0) return;

        var selectedWasDeleted = questions.Any(node => node.Id == SelectedNodeId);
        PushUndo($"Delete {questions.Length} questions");
        foreach (var questionNode in questions)
        {
            if (questionNode.ParentId != null && _nodes.TryGetValue(questionNode.ParentId, out var parent) && parent.Section != null && questionNode.Question != null)
                parent.Section.Questions.Remove(questionNode.Question);
        }

        RebuildNodes();
        RenumberQuestions();
        Revalidate();
        if (selectedWasDeleted || SelectedNodeId == null || !_nodes.ContainsKey(SelectedNodeId))
            SelectedNodeId = _nodes.Values.First(node => node.Type == NodeType.Exam).Id;
    }

    public void DeleteNode(string nodeId)
    {
        if (!_nodes.TryGetValue(nodeId, out var node) || node.Type == NodeType.Exam)
            return;

        var nextSelection = SelectedNodeId == nodeId
            ? node.Type == NodeType.Question
                ? node.ParentId
                : _nodes.Values.First(n => n.Type == NodeType.Exam).Id
            : SelectedNodeId;

        PushUndo("Delete");

        switch (node.Type)
        {
            case NodeType.Section when node.Section != null:
                _exam.Sections.Remove(node.Section);
                break;

            case NodeType.Question when node.Question != null && node.ParentId != null
                && _nodes.TryGetValue(node.ParentId, out var parentNode) && parentNode.Section != null:
                parentNode.Section.Questions.Remove(node.Question);
                break;
        }

        RebuildNodes();
        RenumberQuestions();
        Revalidate();

        if (nextSelection == null || !_nodes.ContainsKey(nextSelection))
            nextSelection = _nodes.Values.First(n => n.Type == NodeType.Exam).Id;

        SelectedNodeId = nextSelection;
    }

    // ---- Reorder -----------------------------------------------------------------------------

    public void MoveQuestion(string questionId, string targetSectionId, int targetIndex)
    {
        if (!_nodes.TryGetValue(questionId, out var qNode) || qNode.Question == null
            || qNode.ParentId == null
            || !_nodes.TryGetValue(targetSectionId, out var targetSectionNode) || targetSectionNode.Section == null)
            return;

        if (!_nodes.TryGetValue(qNode.ParentId, out var sourceSectionNode) || sourceSectionNode.Section == null)
            return;

        var currentIndex = sourceSectionNode.Section.Questions.IndexOf(qNode.Question);
        if (ReferenceEquals(sourceSectionNode.Section, targetSectionNode.Section)
            && IsSameSlot(currentIndex, targetIndex, sourceSectionNode.Section.Questions.Count))
            return;

        PushUndo("Move question");
        var question = qNode.Question;
        sourceSectionNode.Section.Questions.Remove(question);
        var clampedIndex = Math.Clamp(targetIndex, 0, targetSectionNode.Section.Questions.Count);
        targetSectionNode.Section.Questions.Insert(clampedIndex, question);
        RebuildNodes();
        RenumberQuestions();
        Revalidate();
        SelectedNodeId = questionId;
    }

    public void ReorderQuestion(string questionId, int newIndex)
    {
        if (!_nodes.TryGetValue(questionId, out var qNode) || qNode.Question == null
            || qNode.ParentId == null
            || !_nodes.TryGetValue(qNode.ParentId, out var sectionNode) || sectionNode.Section == null)
            return;

        var currentIndex = sectionNode.Section.Questions.IndexOf(qNode.Question);
        if (IsSameSlot(currentIndex, newIndex, sectionNode.Section.Questions.Count))
            return;

        PushUndo("Reorder question");
        var question = qNode.Question;
        sectionNode.Section.Questions.Remove(question);
        var clampedIndex = Math.Clamp(newIndex, 0, sectionNode.Section.Questions.Count);
        sectionNode.Section.Questions.Insert(clampedIndex, question);
        RebuildNodes();
        RenumberQuestions();
        Revalidate();
        SelectedNodeId = questionId;
    }

    public void ReorderSection(string sectionId, int newIndex)
    {
        if (!_nodes.TryGetValue(sectionId, out var sectionNode) || sectionNode.Section == null)
            return;

        var currentIndex = _exam.Sections.IndexOf(sectionNode.Section);
        if (IsSameSlot(currentIndex, newIndex, _exam.Sections.Count))
            return;

        PushUndo("Reorder section");
        var section = sectionNode.Section;
        _exam.Sections.Remove(section);
        var clampedIndex = Math.Clamp(newIndex, 0, _exam.Sections.Count);
        _exam.Sections.Insert(clampedIndex, section);
        RebuildNodes();
        Revalidate();
        SelectedNodeId = sectionId;
    }

    public void ReorderOption(string questionId, string optionId, int newIndex)
    {
        if (!_nodes.TryGetValue(questionId, out var qNode) || qNode.Question == null)
            return;

        var option = qNode.Question.Options.FirstOrDefault(o => o.Alphabet.ToString() == optionId);
        if (option == null)
            return;

        PushUndo("Reorder option");
        qNode.Question.Options.Remove(option);
        var clampedIndex = Math.Clamp(newIndex, 0, qNode.Question.Options.Count);
        qNode.Question.Options.Insert(clampedIndex, option);
        ReassignOptionLetters(qNode.Question);
        Revalidate();
        SelectedNodeId = questionId;
    }

    // ---- Editing ------------------------------------------------------------------------------

    public void UpdateExamProperties(Properties properties)
    {
        var current = _exam.Properties;
        if (current.Title == properties.Title
            && current.Code == properties.Code
            && current.Version == properties.Version
            && current.Passmark == properties.Passmark
            && current.TimeLimit == properties.TimeLimit
            && current.Instructions == properties.Instructions
            && current.HideAnswers == properties.HideAnswers
            && current.ExamId == properties.ExamId
            && current.QuestionBankId == properties.QuestionBankId
            && current.QuestionBankVersion == properties.QuestionBankVersion
            && current.MinimumAdvanceSchedulingHours == properties.MinimumAdvanceSchedulingHours
            && current.FailureCooldownHours == properties.FailureCooldownHours
            && current.RequiredPracticeAttempts == properties.RequiredPracticeAttempts
            && current.MinimumPracticePassRatePercent == properties.MinimumPracticePassRatePercent
            && current.CancellationCutoffHours == properties.CancellationCutoffHours
            && current.NoShowGraceMinutes == properties.NoShowGraceMinutes
            && current.AllowPassedRetake == properties.AllowPassedRetake
            && current.MaximumReschedules == properties.MaximumReschedules
            && current.MaximumFailedRetakes == properties.MaximumFailedRetakes
            && current.ProviderId == properties.ProviderId
            && current.ProviderName == properties.ProviderName
            && current.BlueprintAllocationMode == properties.BlueprintAllocationMode
            && current.BlueprintQuestionCount == properties.BlueprintQuestionCount)
        {
            return;
        }

        PushUndo("Update properties", questionBankChanged: false);
        _exam.Properties = properties;
        Revalidate();
    }

    public void UpdateSectionName(string sectionId, string name)
    {
        if (!_nodes.TryGetValue(sectionId, out var node) || node.Section == null)
            return;

        if (node.Section.Title == name)
            return;

        PushUndo("Rename section");
        node.Section.Title = name;
        Revalidate();
    }

    public void UpdateSectionBlueprint(
        string sectionId,
        int questionCount,
        double weightPercent,
        double foundationalDifficultyPercent = 0,
        double intermediateDifficultyPercent = 0,
        double advancedDifficultyPercent = 0)
    {
        if (!_nodes.TryGetValue(sectionId, out var node) || node.Section == null)
            return;

        var section = node.Section;
        questionCount = Math.Max(0, questionCount);
        weightPercent = double.IsFinite(weightPercent) ? Math.Clamp(weightPercent, 0, 100) : 0;
        foundationalDifficultyPercent = double.IsFinite(foundationalDifficultyPercent) ? Math.Clamp(foundationalDifficultyPercent, 0, 100) : 0;
        intermediateDifficultyPercent = double.IsFinite(intermediateDifficultyPercent) ? Math.Clamp(intermediateDifficultyPercent, 0, 100) : 0;
        advancedDifficultyPercent = double.IsFinite(advancedDifficultyPercent) ? Math.Clamp(advancedDifficultyPercent, 0, 100) : 0;
        if (section.BlueprintQuestionCount == questionCount
            && Math.Abs(section.BlueprintWeightPercent - weightPercent) < 0.0001
            && Math.Abs(section.FoundationalDifficultyPercent - foundationalDifficultyPercent) < 0.0001
            && Math.Abs(section.IntermediateDifficultyPercent - intermediateDifficultyPercent) < 0.0001
            && Math.Abs(section.AdvancedDifficultyPercent - advancedDifficultyPercent) < 0.0001)
            return;

        PushUndo("Update section blueprint");
        section.BlueprintQuestionCount = questionCount;
        section.BlueprintWeightPercent = weightPercent;
        section.FoundationalDifficultyPercent = foundationalDifficultyPercent;
        section.IntermediateDifficultyPercent = intermediateDifficultyPercent;
        section.AdvancedDifficultyPercent = advancedDifficultyPercent;
        Revalidate();
    }

    public void UpdateQuestionText(string questionId, string text)
    {
        if (!_nodes.TryGetValue(questionId, out var node) || node.Question == null)
            return;

        if (node.Question.Text == text)
            return;

        CoalesceEdit("Update question text", () => node.Question!.Text = text);
    }

    /// <summary>Applies one validated metadata patch to a set of questions as a single undoable operation.</summary>
    public BulkQuestionMetadataUpdateResult UpdateQuestionsBankMetadata(
        IEnumerable<string> questionIds,
        BulkQuestionMetadataUpdate update)
    {
        ArgumentNullException.ThrowIfNull(questionIds);
        ArgumentNullException.ThrowIfNull(update);
        var ids = questionIds.Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal).ToArray();
        if (ids.Length == 0)
            return new BulkQuestionMetadataUpdateResult(0, 0, ["Select at least one question."]);
        var targets = ids.Select(id => _nodes.TryGetValue(id, out var node) ? node.Question : null).ToArray();
        if (targets.Any(question => question is null))
            return new BulkQuestionMetadataUpdateResult(0, 0, ["One or more selected questions no longer exist. Refresh the selection and try again."]);
        var validation = BulkQuestionMetadataUpdateService.Validate(update);
        if (validation.Count > 0)
            return new BulkQuestionMetadataUpdateResult(0, 0, validation);

        var changes = targets.Zip(ids).Select(pair =>
        {
            var q = pair.First!;
            var before = BulkQuestionMetadataUpdateService.Snapshot(q);
            var after = BulkQuestionMetadataUpdateService.Apply(q, update);
            return (Question: q, Before: before, After: after);
        }).Where(item => item.Before != item.After).ToArray();
        if (changes.Length == 0)
            return new BulkQuestionMetadataUpdateResult(ids.Length, 0, []);
        PushUndo($"Bulk update question metadata ({changes.Length})");
        foreach (var item in changes)
            BulkQuestionMetadataUpdateService.Restore(item.Question, item.After);
        Revalidate();
        return new BulkQuestionMetadataUpdateResult(ids.Length, changes.Length, []);
    }

    public void UpdateQuestionBankMetadata(
        string questionId,
        string pool,
        string difficulty,
        string questionType,
        string objective,
        string tags,
        double marks,
        bool isActive,
        double negativeMarks = 0)
    {
        if (!_nodes.TryGetValue(questionId, out var node) || node.Question == null)
            return;

        var question = node.Question;        if (question.Pool == pool && question.Difficulty == difficulty
            && question.QuestionType == questionType && question.Objective == objective
            && question.Tags == tags && Math.Abs(question.Marks - marks) < 0.0001
            && question.IsActive == isActive
            && Math.Abs(question.NegativeMarks - negativeMarks) < 0.0001)
            return;

        PushUndo("Update question bank details");
        question.Pool = pool;
        question.Difficulty = difficulty;
        question.QuestionType = questionType;
        question.Objective = objective;
        question.Tags = tags;
        question.Marks = Math.Max(0, marks);
        question.IsActive = isActive;
        question.NegativeMarks = Math.Max(0, negativeMarks);
        Revalidate();
    }

    public void UpdateQuestionImage(string questionId, byte[]? imageData)
    {
        if (!_nodes.TryGetValue(questionId, out var node) || node.Question == null)
            return;

        PushUndo("Update image");
        node.Question.ImageData = imageData;
        Revalidate();
    }

    public void UpdateQuestionExplanation(string questionId, string explanation)
    {
        if (!_nodes.TryGetValue(questionId, out var node) || node.Question == null)
            return;

        if (node.Question.Explanation == explanation)
            return;

        CoalesceEdit("Update explanation", () => node.Question!.Explanation = explanation);
    }

    public void SetQuestionMultipleChoice(string questionId, bool isMultipleChoice)
    {
        if (!_nodes.TryGetValue(questionId, out var node) || node.Question == null)
            return;

        if (node.Question.IsMultipleChoice == isMultipleChoice)
            return;

        PushUndo("Toggle multiple choice");
        node.Question.IsMultipleChoice = isMultipleChoice;
        node.Question.QuestionType = isMultipleChoice ? "MultipleChoice" : "SingleChoice";
        if (!isMultipleChoice)
        {
            var firstCorrect = node.Question.Answers.FirstOrDefault();
            node.Question.Answers = firstCorrect == '\0' ? [] : [firstCorrect];
        }

        Revalidate();
    }

    public void AddOption(string questionId)
    {
        if (!_nodes.TryGetValue(questionId, out var node) || node.Question == null)
            return;

        PushUndo("Add option");
        var nextLetter = node.Question.Options.Count == 0
            ? 'A'
            : (char)(node.Question.Options.Max(o => o.Alphabet) + 1);
        node.Question.Options.Add(new Option { Alphabet = nextLetter, Text = string.Empty });
        Revalidate();
    }

    public void UpdateOptionText(string questionId, string optionId, string text)
    {
        if (!_nodes.TryGetValue(questionId, out var node) || node.Question == null)
            return;

        var option = node.Question.Options.FirstOrDefault(o => o.Alphabet.ToString() == optionId);
        if (option == null)
            return;

        if (option.Text == text)
            return;

        CoalesceEdit("Update option text", () => option.Text = text);
    }

    public void UpdateOptionImage(string questionId, string optionId, byte[]? imageData)
    {
        if (!_nodes.TryGetValue(questionId, out var node) || node.Question == null)
            return;

        var option = node.Question.Options.FirstOrDefault(o => o.Alphabet.ToString() == optionId);
        if (option == null)
            return;

        if (option.ImageData is null && imageData is null)
            return;
        if (option.ImageData is not null && imageData is not null
            && option.ImageData.AsSpan().SequenceEqual(imageData))
            return;

        PushUndo("Update option image");
        option.ImageData = imageData?.ToArray();
        Revalidate();
    }

    public void SetOptionCorrect(string questionId, string optionId, bool correct)
    {
        if (!_nodes.TryGetValue(questionId, out var node) || node.Question == null)
            return;

        var option = node.Question.Options.FirstOrDefault(o => o.Alphabet.ToString() == optionId);
        if (option == null)
            return;

        var isCurrentlyCorrect = node.Question.Answers.Contains(option.Alphabet);
        if (isCurrentlyCorrect == correct)
            return;

        PushUndo("Set correct option");
        var answers = node.Question.Answers.ToList();
        if (correct)
        {
            if (node.Question.IsMultipleChoice)
            {
                if (!answers.Contains(option.Alphabet))
                    answers.Add(option.Alphabet);
            }
            else
            {
                answers = [option.Alphabet];
            }
        }
        else
        {
            answers.Remove(option.Alphabet);
        }

        node.Question.Answers = answers.ToArray();
        if (!node.Question.IsMultipleChoice && answers.Count > 0)
            node.Question.Answer = answers[0];
        else if (answers.Count == 0)
            node.Question.Answer = '\0';

        Revalidate();
    }

    public void DeleteOption(string questionId, string optionId)
    {
        if (!_nodes.TryGetValue(questionId, out var node) || node.Question == null)
            return;

        var option = node.Question.Options.FirstOrDefault(o => o.Alphabet.ToString() == optionId);
        if (option == null)
            return;

        PushUndo("Delete option");
        node.Question.Options.Remove(option);
        ReassignOptionLetters(node.Question);
        var answers = node.Question.Answers.Where(a => node.Question.Options.Any(o => o.Alphabet == a)).ToArray();
        node.Question.Answers = answers;
        node.Question.Answer = answers.FirstOrDefault();
        Revalidate();
    }

    // ---- Undo / Redo -------------------------------------------------------------------------

    public void Undo()
    {
        if (_undoStack.Count == 0)
            return;

        var current = CaptureSnapshot();
        var snapshot = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        _redoStack.Add(current);
        RestoreSnapshot(snapshot);
    }

    public void Redo()
    {
        if (_redoStack.Count == 0)
            return;

        var current = CaptureSnapshot();
        var snapshot = _redoStack[^1];
        _redoStack.RemoveAt(_redoStack.Count - 1);
        _undoStack.Add(current);
        RestoreSnapshot(snapshot);
    }

    // ---- Search -------------------------------------------------------------------------------

    public IReadOnlyList<DocumentNode> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return _nodes.Values.ToList();

        var lower = query.ToLowerInvariant();
        var matchedQuestions = _nodes.Values
            .Where(n => n.Type == NodeType.Question
                && n.Question != null
                && (n.Question.Text.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || n.Question.Options.Any(o => o.Text.Contains(query, StringComparison.OrdinalIgnoreCase))))
            .ToList();

        var matchedSections = _nodes.Values
            .Where(n => n.Type == NodeType.Section
                && n.Section != null
                && n.Section.Title.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var examNode = _nodes.Values.First(n => n.Type == NodeType.Exam);
        var result = new List<DocumentNode> { examNode };
        result.AddRange(matchedSections);
        result.AddRange(matchedQuestions);
        return result;
    }

    // ---- Validation ----------------------------------------------------------------------------

    public void Revalidate()
    {
        var problems = new List<ValidationProblem>();
        var sectionTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var sectionNode in _nodes.Values.Where(n => n.Type == NodeType.Section))
        {
            if (sectionNode.Section == null)
                continue;

            if (!sectionTitles.Add(sectionNode.Section.Title))
            {
                problems.Add(new ValidationProblem(
                    ProblemKind.DuplicateSectionName,
                    sectionNode.Id,
                    $"Duplicate section name: {sectionNode.Section.Title}"));
            }

            foreach (var qNode in _nodes.Values
                .Where(n => n.Type == NodeType.Question && n.ParentId == sectionNode.Id))
            {
                if (qNode.Question == null)
                    continue;

                // A visual-only puzzle is a complete question when its original image is
                // present. Do not report text/choice/answer errors for that question type.
                var isImageOnlyQuestion =
                    string.IsNullOrWhiteSpace(qNode.Question.Text)
                    && qNode.Question.ImageData is { Length: > 0 };

                if (isImageOnlyQuestion)
                    continue;

                if (string.IsNullOrWhiteSpace(qNode.Question.Text))
                {
                    problems.Add(new ValidationProblem(
                        ProblemKind.EmptyQuestionText,
                        qNode.Id,
                        "Empty question text"));
                }

                if (qNode.Question.Options.Count < 2)
                {
                    problems.Add(new ValidationProblem(
                        ProblemKind.FewerThanTwoOptions,
                        qNode.Id,
                        "Fewer than 2 options"));
                }

                if (qNode.Question.Answers.Length == 0 || qNode.Question.Answers.All(a => a == '\0'))
                {
                    problems.Add(new ValidationProblem(
                        ProblemKind.NoCorrectAnswer,
                        qNode.Id,
                        "No correct answer"));
                }
            }
        }

        var bankService = new QuestionBankService();
        foreach (var issue in bankService.Validate(_exam))
        {
            problems.Add(new ValidationProblem(
                ProblemKind.QuestionBankConfiguration,
                string.IsNullOrWhiteSpace(issue.NodeId) ? _exam.Properties.ExamId : issue.NodeId,
                issue.Message));
        }

        Problems = problems;
        ProblemsChanged?.Invoke(problems);
        Changed?.Invoke();
    }

    // ---- Recovery copy ------------------------------------------------------------------------

    public bool WriteRecoveryCopy(string recoveryPath)
    {
        if (!IsDirty || string.IsNullOrWhiteSpace(recoveryPath))
            return false;

        var recoveryExam = CloneExam(_exam);
        if (_questionBankDirty && recoveryExam.Properties.QuestionBankVersion < int.MaxValue)
            recoveryExam.Properties.QuestionBankVersion++;

        var result = _writer.ToOef(recoveryExam, recoveryPath);
        if (!result.Success)
            _logger.LogError("Failed to write recovery copy to '{RecoveryPath}': {Detail}", recoveryPath, result.Detail);

        return result.Success;
    }

    public bool IsRecoveryNewerThan(string recoveryPath, string? sourcePath)
    {
        if (string.IsNullOrWhiteSpace(recoveryPath) || !File.Exists(recoveryPath))
            return false;

        if (new FileInfo(recoveryPath).Length == 0)
            return false;

        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            return true;

        return File.GetLastWriteTimeUtc(recoveryPath) > File.GetLastWriteTimeUtc(sourcePath);
    }

    public bool HasRecoveryCopy(string recoveryPath) =>
        File.Exists(recoveryPath) && new FileInfo(recoveryPath).Length > 0;

    public DateTime? RecoveryCopyTimestamp(string recoveryPath) =>
        File.Exists(recoveryPath) ? File.GetLastWriteTimeUtc(recoveryPath) : null;

    // ---- Helpers -------------------------------------------------------------------------------

    private void RebuildNodes(IReadOnlyDictionary<NodeIdentity, string>? identityMap = null)
    {
        Dictionary<Section, string>? preservedSections = null;
        Dictionary<Question, string>? preservedQuestions = null;
        if (identityMap == null)
        {
            preservedSections = new Dictionary<Section, string>();
            preservedQuestions = new Dictionary<Question, string>();
            foreach (var node in _nodes.Values)
            {
                if (node.Section != null)
                    preservedSections[node.Section] = node.Id;
                else if (node.Question != null)
                    preservedQuestions[node.Question] = node.Id;
            }
        }

        _nodes.Clear();
        if (string.IsNullOrWhiteSpace(_exam.Properties.QuestionBankId))
            _exam.Properties.QuestionBankId = Guid.NewGuid().ToString("N");
        if (_exam.Properties.QuestionBankVersion < 1)
            _exam.Properties.QuestionBankVersion = 1;

        var examId = ResolveId(new NodeIdentity(NodeType.Exam, -1, -1), identityMap,
            string.IsNullOrWhiteSpace(_exam.Properties.ExamId) ? Guid.NewGuid().ToString("N") : _exam.Properties.ExamId);
        _exam.Properties.ExamId = examId;
        var usedNodeIds = new HashSet<string>(StringComparer.Ordinal) { examId };
        var examNode = new DocumentNode(examId, NodeType.Exam);
        _nodes[examId] = examNode;

        for (var sectionIndex = 0; sectionIndex < _exam.Sections.Count; sectionIndex++)
        {
            var section = _exam.Sections[sectionIndex];
            var keptSectionId = preservedSections != null && preservedSections.TryGetValue(section, out var sectionId)
                ? sectionId
                : null;
            var resolvedSectionId = ResolveId(new NodeIdentity(NodeType.Section, sectionIndex, -1), identityMap,
                keptSectionId ?? section.Id);
            if (string.IsNullOrWhiteSpace(resolvedSectionId) || !usedNodeIds.Add(resolvedSectionId))
            {
                resolvedSectionId = Guid.NewGuid().ToString("N");
                usedNodeIds.Add(resolvedSectionId);
            }
            section.Id = resolvedSectionId;
            var sectionNode = new DocumentNode(resolvedSectionId, NodeType.Section) { Section = section };
            _nodes[resolvedSectionId] = sectionNode;

            for (var questionIndex = 0; questionIndex < section.Questions.Count; questionIndex++)
            {
                var question = section.Questions[questionIndex];
                var keptQuestionId = preservedQuestions != null && preservedQuestions.TryGetValue(question, out var questionId)
                    ? questionId
                    : null;
                var resolvedQuestionId = ResolveId(
                    new NodeIdentity(NodeType.Question, sectionIndex, questionIndex),
                    identityMap,
                    keptQuestionId ?? question.Id);
                if (string.IsNullOrWhiteSpace(resolvedQuestionId) || !usedNodeIds.Add(resolvedQuestionId))
                {
                    resolvedQuestionId = Guid.NewGuid().ToString("N");
                    usedNodeIds.Add(resolvedQuestionId);
                }
                if (string.IsNullOrWhiteSpace(question.Pool))
                    question.Pool = QuestionBankService.UnassignedPool;
                if (string.IsNullOrWhiteSpace(question.QuestionType))
                    question.QuestionType = question.IsMultipleChoice ? "MultipleChoice" : "SingleChoice";
                if (question.Marks < 0)
                    question.Marks = 0;
                question.Id = resolvedQuestionId;
                var questionNode = new DocumentNode(resolvedQuestionId, NodeType.Question, resolvedSectionId) { Question = question };
                _nodes[resolvedQuestionId] = questionNode;
            }
        }
    }

    private static string ResolveId(NodeIdentity identity, IReadOnlyDictionary<NodeIdentity, string>? map, string? preserved)
    {
        if (map != null && map.TryGetValue(identity, out var id))
            return id;

        if (map == null && !string.IsNullOrEmpty(preserved))
            return preserved;

        return Guid.NewGuid().ToString("N");
    }

    private IReadOnlyDictionary<NodeIdentity, string> CaptureNodeIdentities()
    {
        var map = new Dictionary<NodeIdentity, string>();
        var exam = _nodes.Values.FirstOrDefault(n => n.Type == NodeType.Exam);
        if (exam != null)
            map[new NodeIdentity(NodeType.Exam, -1, -1)] = exam.Id;

        for (var sectionIndex = 0; sectionIndex < _exam.Sections.Count; sectionIndex++)
        {
            var section = _exam.Sections[sectionIndex];
            var sectionNode = _nodes.Values.FirstOrDefault(n => ReferenceEquals(n.Section, section));
            if (sectionNode == null)
                continue;

            map[new NodeIdentity(NodeType.Section, sectionIndex, -1)] = sectionNode.Id;
            for (var questionIndex = 0; questionIndex < section.Questions.Count; questionIndex++)
            {
                var question = section.Questions[questionIndex];
                var questionNode = _nodes.Values.FirstOrDefault(n => ReferenceEquals(n.Question, question));
                if (questionNode == null)
                    continue;

                map[new NodeIdentity(NodeType.Question, sectionIndex, questionIndex)] = questionNode.Id;
            }
        }

        return map;
    }

    /// <summary>
    /// True when inserting at <paramref name="requested"/> would leave the item in its current slot.
    /// An index equal to <paramref name="count"/> means "append", which is a no-op for the last item.
    /// </summary>
    private static bool IsSameSlot(int current, int requested, int count)
    {
        if (current < 0)
            return true;

        var clamped = Math.Clamp(requested, 0, count);
        return clamped == current || (clamped == count && current == count - 1);
    }

    private void RenumberQuestions()
    {
        foreach (var section in _exam.Sections)
        {
            for (var i = 0; i < section.Questions.Count; i++)
                section.Questions[i].No = i + 1;
        }
    }

    private void ReassignOptionLetters(Question question)
    {
        var letter = 'A';
        foreach (var option in question.Options)
            option.Alphabet = letter++;
    }

    private static List<Option> CreateDefaultOptions() =>
        [new() { Alphabet = 'A', Text = string.Empty }, new() { Alphabet = 'B', Text = string.Empty }];

    private string NewSectionName()
    {
        var index = 1;
        var names = new HashSet<string>(_exam.Sections.Select(s => s.Title), StringComparer.OrdinalIgnoreCase);
        while (names.Contains($"Section {index}"))
            index++;

        return $"Section {index}";
    }

    private static Section CloneSection(Section section)
    {
        return new Section
        {
            Id = Guid.NewGuid().ToString("N"),
            Title = $"{section.Title} (Copy)",
            BlueprintQuestionCount = section.BlueprintQuestionCount,
            BlueprintWeightPercent = section.BlueprintWeightPercent,
            FoundationalDifficultyPercent = section.FoundationalDifficultyPercent,
            IntermediateDifficultyPercent = section.IntermediateDifficultyPercent,
            AdvancedDifficultyPercent = section.AdvancedDifficultyPercent,
            Questions = section.Questions.Select(q => CloneQuestion(q, newIdentity: true)).ToList()
        };
    }

    private static Question CloneQuestion(Question question, bool newIdentity = false)
    {
        return new Question
        {
            Id = newIdentity ? Guid.NewGuid().ToString("N") : question.Id,
            Pool = question.Pool,
            Difficulty = question.Difficulty,
            QuestionType = question.QuestionType,
            Objective = question.Objective,
            Tags = question.Tags,
            Marks = question.Marks,
            IsActive = question.IsActive,
            NegativeMarks = question.NegativeMarks,
            No = question.No,
            Text = question.Text,
            ImageData = question.ImageData?.ToArray(),
            Answer = question.Answer,
            IsMultipleChoice = question.IsMultipleChoice,
            Answers = question.Answers.ToArray(),
            Options = question.Options.Select(o => new Option { Alphabet = o.Alphabet, Text = o.Text }).ToList(),
            Explanation = question.Explanation,
            ImportIdentity = question.ImportIdentity
        };
    }

    private void PushUndo(string label, bool questionBankChanged = true)
    {
        _redoStack.Clear();
        _undoStack.Add(CaptureSnapshot(label));
        TrimUndoStack();
        if (questionBankChanged)
            _questionBankDirty = true;
        IsDirty = true;
        _coalescing = false;
    }

    private void CoalesceEdit(string label, Action apply)
    {
        var now = DateTime.UtcNow;
        var sinceLast = now - _lastTextEdit;
        _lastTextEdit = now;

        if (!_coalescing || sinceLast.TotalMilliseconds > CoalesceMilliseconds)
        {
            PushUndo(label);
            _coalescing = true;
        }

        apply();
        Revalidate();
    }

    private void TrimUndoStack()
    {
        while (_undoStack.Count > MaxUndoStack)
            _undoStack.RemoveAt(0);
    }

    private DocumentSnapshot CaptureSnapshot(string? label = null)
    {
        return new DocumentSnapshot(CloneExam(_exam), CaptureNodeIdentities(), _selectedNodeId, label, _questionBankDirty);
    }

    private void RestoreSnapshot(DocumentSnapshot snapshot)
    {
        var currentBankVersion = _exam.Properties.QuestionBankVersion;
        _exam = snapshot.Exam;
        var restoredBankVersion = _exam.Properties.QuestionBankVersion;
        _exam.Properties.QuestionBankVersion = Math.Max(currentBankVersion, restoredBankVersion);
        _questionBankDirty = snapshot.QuestionBankDirty || restoredBankVersion < currentBankVersion;
        RebuildNodes(snapshot.Identities);
        RenumberQuestions();
        _selectedNodeId = snapshot.SelectedNodeId;
        if (_selectedNodeId != null && !_nodes.ContainsKey(_selectedNodeId))
            _selectedNodeId = _nodes.Values.FirstOrDefault(n => n.Type == NodeType.Exam)?.Id;

        Revalidate();
        IsDirty = true;
        SelectionChanged?.Invoke(_selectedNodeId);
    }

    private void ClearUndoRedo()
    {
        _undoStack.Clear();
        _redoStack.Clear();
        _coalescing = false;
    }

    private static Exam CloneExam(Exam exam)
    {
        return new Exam
        {
            Properties = new Properties
            {
                Title = exam.Properties.Title,
                Code = exam.Properties.Code,
                Version = exam.Properties.Version,
                Passmark = exam.Properties.Passmark,
                TimeLimit = exam.Properties.TimeLimit,
                Instructions = exam.Properties.Instructions,
                HideAnswers = exam.Properties.HideAnswers,
                ExamId = exam.Properties.ExamId,
                QuestionBankId = exam.Properties.QuestionBankId,
                QuestionBankVersion = exam.Properties.QuestionBankVersion,
                MinimumAdvanceSchedulingHours = exam.Properties.MinimumAdvanceSchedulingHours,
                FailureCooldownHours = exam.Properties.FailureCooldownHours,
                RequiredPracticeAttempts = exam.Properties.RequiredPracticeAttempts,
                MinimumPracticePassRatePercent = exam.Properties.MinimumPracticePassRatePercent,
                CancellationCutoffHours = exam.Properties.CancellationCutoffHours,
                NoShowGraceMinutes = exam.Properties.NoShowGraceMinutes,
                AllowPassedRetake = exam.Properties.AllowPassedRetake,
                MaximumReschedules = exam.Properties.MaximumReschedules,
                MaximumFailedRetakes = exam.Properties.MaximumFailedRetakes,
                ProviderId = exam.Properties.ProviderId,
                ProviderName = exam.Properties.ProviderName
            },
            Sections = exam.Sections.Select(CloneSectionExact).ToList()
        };
    }

    private static Section CloneSectionExact(Section section)
    {
        return new Section
        {
            Id = section.Id,
            Title = section.Title,
            BlueprintQuestionCount = section.BlueprintQuestionCount,
            BlueprintWeightPercent = section.BlueprintWeightPercent,
            FoundationalDifficultyPercent = section.FoundationalDifficultyPercent,
            IntermediateDifficultyPercent = section.IntermediateDifficultyPercent,
            AdvancedDifficultyPercent = section.AdvancedDifficultyPercent,
            Questions = section.Questions.Select(question => CloneQuestion(question)).ToList()
        };
    }

    private sealed record NodeIdentity(NodeType Type, int SectionIndex, int QuestionIndex);

    private sealed record DocumentSnapshot(Exam Exam, IReadOnlyDictionary<NodeIdentity, string> Identities, string? SelectedNodeId, string? Label, bool QuestionBankDirty);
}
