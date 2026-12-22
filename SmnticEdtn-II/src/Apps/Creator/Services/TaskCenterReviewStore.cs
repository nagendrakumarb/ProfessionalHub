using System.Security.Cryptography;
using System.Text.Json;
using OpenExamSuite.Creator.Engine.Services;
using OpenExamSuite.Creator.ViewModels;

namespace OpenExamSuite.Creator.Services;

/// <summary>
/// Persists live review drafts locally and binds them to the exact source file contents.
/// User edits are stored independently from the Python extraction checkpoint.
/// </summary>
public sealed class TaskCenterReviewStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _root;

    public TaskCenterReviewStore(string? root = null)
    {
        _root = root ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OpenExamSuite", "Creator", "ReviewDrafts");
    }

    public string GetSourceFingerprint(string sourcePath) => GetFingerprint(sourcePath);

    public IReadOnlyList<TaskCenterQuestionItem> Load(string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            return [];

        var path = GetStorePath(sourcePath);
        if (!File.Exists(path))
            return [];

        try
        {
            var snapshot = JsonSerializer.Deserialize<ReviewSnapshot>(
                File.ReadAllText(path), JsonOptions);
            if (snapshot is null
                || !string.Equals(snapshot.SourceFingerprint, GetFingerprint(sourcePath), StringComparison.Ordinal))
                return [];

            return snapshot.Items.Select(item =>
            {
                var record = new DocumentImportRecord(
                    item.Ordinal, item.RecordText, item.RequiresHumanReview,
                    item.RecordOptions, item.Answers, item.Explanations, item.SourceLocation)
                {
                    RecordId = item.RecordId,
                    Representation = item.Representation,
                    ReviewReasons = item.ReviewReasons,
                    BoundaryConfidence = item.BoundaryConfidence,
                    Images = item.RecordImages.Select(image => new ImportedQuestionImage(
                        image.Data, image.Target, image.OptionKey, image.SourcePage,
                        image.SourceRegion, image.NearbyText)).ToList(),
                    RawJson = item.RawJson
                };
                var draft = new BulkQuestionDraft
                {
                    SourceName = item.SourceName,
                    SourceIndex = item.SourceIndex,
                    SourceLocation = item.DraftSourceLocation,
                    RequiresHumanReview = item.DraftRequiresHumanReview,
                    Topic = item.Topic,
                    Text = item.Text,
                    Explanation = item.Explanation,
                    Answer = item.Answer,
                    Section = item.Section,
                    Difficulty = item.Difficulty,
                    Tags = item.Tags,
                    Marks = item.Marks,
                    NegativeMarks = item.NegativeMarks
                };
                draft.Options.AddRange(item.Options.Select(option => (option.Key, option.Text)));
                draft.Images.AddRange(item.Images.Select(image => new ImportedQuestionImage(
                    image.Data, image.Target, image.OptionKey, image.SourcePage,
                    image.SourceRegion, image.NearbyText)));
                return new TaskCenterQuestionItem(item.RecordId, record, draft)
                {
                    Status = item.Status,
                    IsSelected = item.IsSelected
                };
            }).ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            // A damaged review cache must not prevent the source document from opening.
            return [];
        }
    }

    public void Save(string sourcePath, IEnumerable<TaskCenterQuestionItem> items)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            return;

        Save(sourcePath, items, GetFingerprint(sourcePath));
    }

    public void Save(string sourcePath, IEnumerable<TaskCenterQuestionItem> items, string sourceFingerprint)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            return;

        var snapshot = new ReviewSnapshot(
            Path.GetFullPath(sourcePath),
            sourceFingerprint,
            items.Select(item => new ReviewItemSnapshot(
                item.RecordId,
                item.Record.Ordinal,
                item.Record.Text,
                item.Record.RequiresHumanReview,
                item.Record.Options,
                item.Record.Answers,
                item.Record.Explanations,
                item.Record.SourceLocation,
                item.Draft.SourceName,
                item.Draft.SourceIndex,
                item.Draft.SourceLocation,
                item.Draft.RequiresHumanReview,
                item.Draft.Topic,
                item.Draft.Text,
                item.Draft.Explanation,
                item.Draft.Answer,
                item.Draft.Section,
                item.Draft.Difficulty,
                item.Draft.Tags,
                item.Draft.Marks,
                item.Draft.NegativeMarks,
                item.Draft.Options.Select(option => new OptionSnapshot(option.Key, option.Text)).ToList(),
                item.Draft.Images.Select(image => new ImageSnapshot(
                    image.Data, image.Target, image.OptionKey, image.SourcePage,
                    image.SourceRegion, image.NearbyText)).ToList(),
                item.Status,
                item.IsSelected)
            {
                Representation = item.Record.Representation,
                ReviewReasons = item.Record.ReviewReasons,
                BoundaryConfidence = item.Record.BoundaryConfidence,
                RawJson = item.Record.RawJson,
                RecordImages = item.Record.Images.Select(image => new ImageSnapshot(
                    image.Data, image.Target, image.OptionKey, image.SourcePage,
                    image.SourceRegion, image.NearbyText)).ToList()
            }).ToList());

        Directory.CreateDirectory(_root);
        var path = GetStorePath(sourcePath);
        var temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(snapshot, JsonOptions));
        File.Move(temporaryPath, path, overwrite: true);
    }

    public IReadOnlyList<string> LoadActivity(string sourcePath, string sourceFingerprint)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || string.IsNullOrWhiteSpace(sourceFingerprint)
            || !File.Exists(sourcePath))
            return [];

        var path = GetActivityStorePath(sourcePath, sourceFingerprint);
        if (!File.Exists(path))
            return [];

        var entries = new List<string>();
        try
        {
            foreach (var line in File.ReadLines(path))
            {
                try
                {
                    var entry = JsonSerializer.Deserialize<ActivityLogEntry>(line);
                    if (entry is not null
                        && string.Equals(entry.SourceFingerprint, sourceFingerprint, StringComparison.Ordinal))
                        entries.Add($"{entry.Timestamp:yyyy-MM-dd HH:mm:ss.fff}  {entry.Message}");
                }
                catch (JsonException)
                {
                    // Ignore an incomplete final JSONL line; earlier activity remains readable.
                }
            }
        }
        catch (IOException)
        {
            // Activity history is diagnostic and must not prevent the review window opening.
        }
        catch (UnauthorizedAccessException)
        {
            // Activity history is diagnostic and must not prevent the review window opening.
        }
        return entries;
    }

    public void AppendActivity(string sourcePath, string sourceFingerprint, string message)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || string.IsNullOrWhiteSpace(sourceFingerprint)
            || string.IsNullOrWhiteSpace(message) || !File.Exists(sourcePath))
            return;

        Directory.CreateDirectory(_root);
        var entry = new ActivityLogEntry(sourceFingerprint, DateTimeOffset.Now, message);
        using var stream = new FileStream(
            GetActivityStorePath(sourcePath, sourceFingerprint), FileMode.Append, FileAccess.Write, FileShare.Read);
        using var writer = new StreamWriter(stream);
        writer.WriteLine(JsonSerializer.Serialize(entry));
    }

    private string GetActivityStorePath(string sourcePath, string sourceFingerprint)
    {
        var sourceIdentity = Path.GetFileNameWithoutExtension(GetStorePath(sourcePath));
        return Path.Combine(_root, $"{sourceIdentity}.{sourceFingerprint}.activity.jsonl");
    }

    private string GetStorePath(string sourcePath)
    {
        var identity = Convert.ToHexString(SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(sourcePath).ToUpperInvariant())));
        return Path.Combine(_root, identity + ".review.json");
    }

    private static string GetFingerprint(string sourcePath)
    {
        using var stream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private sealed record ActivityLogEntry(
        string SourceFingerprint,
        DateTimeOffset Timestamp,
        string Message);

    private sealed record ReviewSnapshot(
        string SourcePath,
        string SourceFingerprint,
        List<ReviewItemSnapshot> Items);

    private sealed record ReviewItemSnapshot(
        string RecordId,
        int Ordinal,
        string RecordText,
        bool RequiresHumanReview,
        IReadOnlyList<string> RecordOptions,
        IReadOnlyList<string> Answers,
        IReadOnlyList<string> Explanations,
        string SourceLocation,
        string SourceName,
        int SourceIndex,
        string DraftSourceLocation,
        bool DraftRequiresHumanReview,
        string Topic,
        string Text,
        string Explanation,
        string Answer,
        string Section,
        string Difficulty,
        string Tags,
        double Marks,
        double NegativeMarks,
        List<OptionSnapshot> Options,
        List<ImageSnapshot> Images,
        TaskCenterQuestionStatus Status,
        bool IsSelected)
    {
        public string Representation { get; init; } = "unclassified";
        public IReadOnlyList<string> ReviewReasons { get; init; } = [];
        public string BoundaryConfidence { get; init; } = string.Empty;
        public string RawJson { get; init; } = string.Empty;
        public List<ImageSnapshot> RecordImages { get; init; } = [];
    }

    private sealed record OptionSnapshot(string Key, string Text);
    private sealed record ImageSnapshot(
        byte[] Data,
        ImportImageTarget Target,
        string? OptionKey,
        int? SourcePage,
        string? SourceRegion,
        string? NearbyText);
}
