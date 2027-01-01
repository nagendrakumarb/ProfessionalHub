using OpenExamSuite.Shared;

namespace OpenExamSuite.Creator.Engine.Services;

/// <summary>
/// Defines the two supported bulk-authoring paths. The standard template is intentionally
/// text-only; source-file matching can retain question and option images.
/// </summary>
public enum BulkQuestionImportMode
{
    ManualEntryAndStandardTemplate,
    TemplateMatch
}

public enum ImportImageTarget
{
    Question,
    Option
}

/// <summary>
/// An image extracted from a source document with its source location and intended owner.
/// Keeping this relationship explicit prevents images being attached to unrelated questions.
/// </summary>
public sealed record ImportedQuestionImage(
    byte[] Data,
    ImportImageTarget Target,
    string? OptionKey = null,
    int? SourcePage = null,
    string? SourceRegion = null,
    string? NearbyText = null);

/// <summary>
/// A reviewable question draft. Null/empty text is preserved when the source contains only
/// a puzzle image; the importer must never invent question text or answers.
/// </summary>
public sealed class BulkQuestionDraft
{
    public string SourceName { get; init; } = string.Empty;
    public string ImportIdentity { get; set; } = string.Empty;
    public int SourceIndex { get; init; }
    public string SourceLocation { get; set; } = string.Empty;
    public bool RequiresHumanReview { get; set; }
    public bool IsSelected { get; set; } = true;
    public string Topic { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string Explanation { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
    public string Section { get; set; } = string.Empty;
    public string Difficulty { get; set; } = "Intermediate";
    public string Tags { get; set; } = string.Empty;
    public double Marks { get; set; } = 1;
    public double NegativeMarks { get; set; }
    public List<(string Key, string Text)> Options { get; } = [];
    public List<ImportedQuestionImage> Images { get; } = [];

    public Question ToQuestion(int questionNumber)
    {
        var question = new Question
        {
            No = questionNumber,
            Id = Guid.NewGuid().ToString("N"),
            ImportIdentity = ImportIdentity,
            Text = Text,
            Explanation = Explanation,
            Difficulty = string.IsNullOrWhiteSpace(Difficulty) ? "Intermediate" : Difficulty,
            Tags = Tags,
            Marks = Marks,
            NegativeMarks = NegativeMarks,
            Options = Options.Select(option => new Option
            {
                Alphabet = option.Key.Length > 0 ? option.Key[0] : '\0',
                Text = option.Text,
                ImageData = Images.FirstOrDefault(image =>
                    image.Target == ImportImageTarget.Option
                    && string.Equals(image.OptionKey, option.Key, StringComparison.OrdinalIgnoreCase))?.Data
            }).ToList(),
            ImageData = Images.FirstOrDefault(image => image.Target == ImportImageTarget.Question)?.Data
        };

        var answers = System.Text.RegularExpressions.Regex.Matches(
                Answer ?? string.Empty,
                @"(?i)(?:^|[\s,;|])([A-D])(?=$|[\s,;|])")
            .Select(match => char.ToUpperInvariant(match.Groups[1].Value[0]))
            .Distinct()
            .ToArray();
        question.Answers = answers;
        question.Answer = answers.Length == 1 ? answers[0] : '\0';
        question.IsMultipleChoice = answers.Length > 1;
        return question;
    }
}

public sealed record PuzzleImageAsset(
    string SourceName,
    int SourceIndex,
    byte[] ImageBytes,
    int? SourcePage = null,
    string? SourceRegion = null,
    string? NearbyText = null);

/// <summary>
/// Shared validation and draft-construction rules for Creator bulk imports.
/// File decoding/extraction is provided by format-specific readers in the desktop app.
/// </summary>
public sealed class BulkQuestionImportService
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".doc", ".docx", ".xls", ".xlsx", ".csv", ".pdf",
        ".jpg", ".jpeg", ".png", ".bmp", ".tif", ".tiff", ".gif", ".webp"
    };

    /// <summary>The downloadable standard spreadsheet has no image or OCR columns.</summary>
    public static IReadOnlyList<string> StandardTemplateColumns { get; } =
    [
        "Section",
        "Question",
        "Option A",
        "Option B",
        "Option C",
        "Option D",
        "Correct Answer(s)",
        "Explanation",
        "Difficulty",
        "Tags",
        "Marks",
        "Negative Marks"
    ];

    public bool IsSupportedSource(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return false;

        return SupportedExtensions.Contains(Path.GetExtension(fileName));
    }

    /// <summary>
    /// Creates one blank question draft per supplied puzzle image. The full image bytes are
    /// retained unchanged; cropping/rendering is deliberately performed by the PDF/image reader
    /// before this method is called.
    /// </summary>
    public IReadOnlyList<BulkQuestionDraft> CreatePuzzleImageDrafts(
        IEnumerable<PuzzleImageAsset> puzzleImages)
    {
        ArgumentNullException.ThrowIfNull(puzzleImages);

        var drafts = new List<BulkQuestionDraft>();
        foreach (var asset in puzzleImages)
        {
            if (asset is null)
                throw new ArgumentException("Puzzle image entries cannot be null.", nameof(puzzleImages));
            if (asset.ImageBytes is not { Length: > 0 })
                throw new ArgumentException($"Puzzle image '{asset.SourceName}' is empty.", nameof(puzzleImages));

            var draft = new BulkQuestionDraft
            {
                SourceName = asset.SourceName,
                SourceIndex = asset.SourceIndex
            };
            draft.Images.Add(new ImportedQuestionImage(
                asset.ImageBytes,
                ImportImageTarget.Question,
                SourcePage: asset.SourcePage,
                SourceRegion: asset.SourceRegion));
            drafts.Add(draft);
        }

        return drafts;
    }
}
