using System.Globalization;
using System.Text.RegularExpressions;

namespace OpenExamSuite.Creator.Engine.Services;

/// <summary>Result of source inspection; drafts are presented for user review before OEF insertion.</summary>
public sealed record BulkImportPreview(
    string SourceName,
    BulkQuestionImportMode Mode,
    IReadOnlyList<BulkQuestionDraft> Drafts,
    string ExtractedText,
    IReadOnlyList<EmbeddedDocumentImage> UnassignedDocumentImages,
    IReadOnlyList<PuzzleImageAsset> UnassignedPdfImages)
{
    public IReadOnlyList<string> Warnings { get; init; } = [];
}


/// <summary>One completed logical question emitted by progressive document extraction.</summary>
public sealed record ProgressiveQuestionRecord(
    int Ordinal,
    string Text,
    IReadOnlyList<string> Options,
    IReadOnlyList<string> Answers,
    IReadOnlyList<string> Explanations,
    string SourceLocation,
    bool RequiresHumanReview = false,
    IReadOnlyList<ImportedQuestionImage>? Images = null);

/// <summary>
/// Routes supported source formats into a common editable preview. It never guesses answers
/// or associates an image with a question unless the source provides a nearby explicit anchor.
/// </summary>
public sealed class BulkQuestionImportCoordinator
{
    private readonly BulkQuestionImportService _rules;
    private readonly ImportSourceTextExtractor _extractor;
    private readonly PdfImportProcessor _pdf;
    private readonly StandardQuestionTemplateService _template;

    public BulkQuestionImportCoordinator(
        BulkQuestionImportService? rules = null,
        ImportSourceTextExtractor? extractor = null,
        PdfImportProcessor? pdf = null,
        StandardQuestionTemplateService? template = null)
    {
        _rules = rules ?? new BulkQuestionImportService();
        _extractor = extractor ?? new ImportSourceTextExtractor();
        _pdf = pdf ?? new PdfImportProcessor(_extractor);
        _template = template ?? new StandardQuestionTemplateService();
    }

    /// <summary>Creates one review question for each embedded image in an image-collection PDF.</summary>
    public bool IsImageCollectionPdf(string filePath) => _pdf.IsImageCollectionPdf(filePath);

    public async Task<BulkImportPreview> PreviewPdfImagesAsQuestionsAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var pdf = await _pdf.ProcessAsync(filePath, cancellationToken: cancellationToken);
        var imageQuestions = pdf.ImageAssets
            .Select((image, index) => new PuzzleImageAsset(
                image.SourceName,
                index + 1,
                image.ImageBytes,
                image.SourcePage,
                image.SourceRegion,
                image.NearbyText))
            .ToArray();
        var drafts = _rules.CreatePuzzleImageDrafts(imageQuestions);
        for (var index = 0; index < drafts.Count; index++)
        {
            drafts[index].RequiresHumanReview = true;
            var image = imageQuestions[index];
            drafts[index].SourceLocation = image.SourcePage is int page
                ? $"Page {page}" + (string.IsNullOrWhiteSpace(image.SourceRegion) ? string.Empty : $" · {image.SourceRegion}")
                : image.SourceRegion ?? string.Empty;
        }

        var warning = drafts.Count == 0
            ? "No embedded images were found in the selected PDF."
            : $"Created {drafts.Count} visual question drafts, one per embedded PDF image. Original image bytes are preserved; add question wording and options during review.";
        return new BulkImportPreview(
            Path.GetFileName(filePath), BulkQuestionImportMode.TemplateMatch,
            drafts, pdf.ExtractedText, [], []) { Warnings = [warning] };
    }

    public async Task<BulkImportPreview> PreviewAsync(
        string filePath,
        BulkQuestionImportMode mode,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!_rules.IsSupportedSource(filePath))
            throw new NotSupportedException($"'{Path.GetExtension(filePath)}' is not a supported import format.");
        if (!File.Exists(filePath))
            throw new FileNotFoundException("The import source file was not found.", filePath);
        cancellationToken.ThrowIfCancellationRequested();

        var extension = Path.GetExtension(filePath).ToLowerInvariant();
        var name = Path.GetFileName(filePath);

        if (mode == BulkQuestionImportMode.ManualEntryAndStandardTemplate)
        {
            if (extension != ".xlsx")
                throw new InvalidDataException("The standard-template workflow accepts the downloaded text-only .xlsx template.");
            await using var stream = File.OpenRead(filePath);
            var templateDrafts = _template.ReadTemplate(stream, name);
            return new BulkImportPreview(name, mode, templateDrafts, string.Empty, [], []);
        }

        if (new[] { ".jpg", ".jpeg", ".png", ".bmp", ".tif", ".tiff", ".gif", ".webp" }.Contains(extension))
        {
            var bytes = await _extractor.ReadImageBytesAsync(filePath, cancellationToken);
            var drafts = _rules.CreatePuzzleImageDrafts([new PuzzleImageAsset(name, 1, bytes, SourceRegion: "full-image")]);
            return new BulkImportPreview(name, mode, drafts, string.Empty, [], []);
        }

        if (extension == ".pdf")
        {
            var pdf = await _pdf.ProcessAsync(filePath, cancellationToken: cancellationToken);
            var drafts = ParseQuestionText(name, pdf.ExtractedText);
            if (drafts.Count == 0 && string.IsNullOrWhiteSpace(pdf.ExtractedText))
                drafts.AddRange(_rules.CreatePuzzleImageDrafts(pdf.ImageAssets));
            else
                return new BulkImportPreview(name, mode, drafts, pdf.ExtractedText, [], pdf.ImageAssets);
            return new BulkImportPreview(name, mode, drafts, pdf.ExtractedText, [], []);
        }

        var text = await _extractor.ExtractTextAsync(filePath, cancellationToken);
        var parsed = extension == ".xlsx"
            ? ParseTabularText(name, text)
            : extension == ".csv"
                ? ParseCsvText(name, text)
                : ParseQuestionText(name, text);

        IReadOnlyList<EmbeddedDocumentImage> docxImages = extension == ".docx"
            ? _extractor.ExtractDocxImages(filePath)
            : [];

        // Images remain in a separate review bucket unless their paragraph explicitly carries
        // a recognizable question number. No positional guess can silently corrupt association.
        var unassigned = new List<EmbeddedDocumentImage>();
        foreach (var image in docxImages)
        {
            var match = Regex.Match(image.NearbyText, @"(?i)^\s*(?:Q(?:uestion)?\s*)?(\d{1,4})[.)]");
            if (match.Success && int.TryParse(match.Groups[1].Value, out var index)
                && index > 0 && index <= parsed.Count)
                parsed[index - 1].Images.Add(new ImportedQuestionImage(image.Data, ImportImageTarget.Question, SourceRegion: image.MediaPath));
            else
                unassigned.Add(image);
        }

        return new BulkImportPreview(name, mode, parsed, text, unassigned, []);
    }

    /// <summary>
    /// Build the same review model from the domain-neutral Python extraction result.
    /// The Python layer supplies extracted text, table cells and image assets; question
    /// interpretation remains in this consuming Creator layer.
    /// </summary>
    public BulkImportPreview PreviewFromExtractedData(
        string sourceName,
        string extractedText,
        string tabularText,
        IReadOnlyList<PuzzleImageAsset> imageAssets)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentNullException.ThrowIfNull(extractedText);
        ArgumentNullException.ThrowIfNull(tabularText);
        ArgumentNullException.ThrowIfNull(imageAssets);

        var extension = Path.GetExtension(sourceName).ToLowerInvariant();
        var isTabular = extension is ".xlsx" or ".csv";
        var sourceText = isTabular && !string.IsNullOrWhiteSpace(tabularText)
            ? tabularText
            : string.IsNullOrWhiteSpace(tabularText)
                || extractedText.Contains(tabularText, StringComparison.Ordinal)
                    ? extractedText
                    : $"{extractedText}{Environment.NewLine}{tabularText}";
        var drafts = isTabular
            ? ParseTabularText(sourceName, sourceText)
            : ParseQuestionText(sourceName, sourceText);

        var unassignedImages = new List<PuzzleImageAsset>();
        foreach (var image in imageAssets)
        {
            var anchor = Regex.Match(
                image.NearbyText ?? string.Empty,
                @"(?i)^\s*(?:Q(?:uestion)?\s*)?(\d{1,4})[.)]");
            if (anchor.Success
                && int.TryParse(anchor.Groups[1].Value, out var questionNumber)
                && questionNumber > 0
                && questionNumber <= drafts.Count)
            {
                drafts[questionNumber - 1].Images.Add(new ImportedQuestionImage(
                    image.ImageBytes,
                    ImportImageTarget.Question,
                    SourcePage: image.SourcePage,
                    SourceRegion: image.SourceRegion));
            }
            else
            {
                unassignedImages.Add(image);
            }
        }

        if (extension is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".tif" or ".tiff" or ".gif" or ".webp")
        {
            if (drafts.Count == 1 && unassignedImages.Count == 1)
            {
                drafts[0].Images.Add(new ImportedQuestionImage(
                    unassignedImages[0].ImageBytes,
                    ImportImageTarget.Question,
                    SourcePage: unassignedImages[0].SourcePage,
                    SourceRegion: unassignedImages[0].SourceRegion));
                unassignedImages.Clear();
            }
        }

        if (drafts.Count == 0 && unassignedImages.Count > 0)
        {
            drafts.AddRange(_rules.CreatePuzzleImageDrafts(unassignedImages));
            unassignedImages.Clear();
        }

        return new BulkImportPreview(
            Path.GetFileName(sourceName),
            BulkQuestionImportMode.TemplateMatch,
            drafts,
            extractedText,
            [],
            unassignedImages);
    }


    /// <summary>
    /// Creates editable drafts directly from completed progressive records. Structured
    /// options, answers and explanations are preserved instead of being flattened into text.
    /// </summary>
    public BulkImportPreview PreviewFromProgressiveRecords(
        string sourceName,
        IReadOnlyList<ProgressiveQuestionRecord> records,
        IReadOnlyList<PuzzleImageAsset> imageAssets)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(imageAssets);

        var drafts = records.Select(record => new BulkQuestionDraft
        {
            SourceName = sourceName,
            SourceIndex = record.Ordinal,
            Text = record.Text,
            Answer = string.Join(", ", record.Answers),
            Explanation = string.Join(Environment.NewLine + Environment.NewLine, record.Explanations),
            SourceLocation = record.SourceLocation,
            RequiresHumanReview = record.RequiresHumanReview
        }).ToList();

        // Record-scoped assets already have an authoritative owner. Never infer
        // their question association again from nearby text or page numbering.
        for (var recordIndex = 0; recordIndex < records.Count; recordIndex++)
        {
            foreach (var image in records[recordIndex].Images ?? [])
                drafts[recordIndex].Images.Add(image);
        }

        for (var recordIndex = 0; recordIndex < records.Count; recordIndex++)
        {
            var record = records[recordIndex];
            var draft = drafts[recordIndex];
            for (var optionIndex = 0; optionIndex < record.Options.Count; optionIndex++)
                draft.Options.Add((((char)('A' + optionIndex)).ToString(), record.Options[optionIndex]));
        }

        var draftsBySourceOrdinal = records
            .Select((record, index) => (record.Ordinal, Draft: drafts[index]))
            .GroupBy(item => item.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Draft);
        var unassignedImages = new List<PuzzleImageAsset>();
        foreach (var image in imageAssets)
        {
            var anchor = Regex.Match(image.NearbyText ?? string.Empty,
                @"(?i)^\s*(?:Q(?:uestion)?\s*)?(\d{1,4})[.)]");
            if (anchor.Success
                && int.TryParse(anchor.Groups[1].Value, out var questionNumber)
                && draftsBySourceOrdinal.TryGetValue(questionNumber, out var anchoredDraft))
                anchoredDraft.Images.Add(new ImportedQuestionImage(
                    image.ImageBytes, ImportImageTarget.Question,
                    SourcePage: image.SourcePage, SourceRegion: image.SourceRegion));
            else
                unassignedImages.Add(image);
        }

        if (drafts.Count == 0 && unassignedImages.Count > 0)
        {
            drafts.AddRange(_rules.CreatePuzzleImageDrafts(unassignedImages));
            unassignedImages.Clear();
        }

        var extractedText = string.Join(Environment.NewLine + Environment.NewLine,
            records.Select(record => record.Text));
        return new BulkImportPreview(Path.GetFileName(sourceName),
            BulkQuestionImportMode.TemplateMatch, drafts, extractedText, [], unassignedImages);
    }

    private static List<BulkQuestionDraft> ParseQuestionText(string source, string text)
    {
        var drafts = new List<BulkQuestionDraft>();
        if (string.IsNullOrWhiteSpace(text))
            return drafts;

        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        // Accept the common heading styles used in study material:
        // "Question 1 | Topic", "Question 1:", "Q1." and "1)".
        var headingPattern = new Regex(
            @"(?im)^\s*(?:Q(?:uestion)?\s*)?(?<number>\d{1,4})\s*(?<separator>[|:.)-])\s*(?<topic>.*)$");
        var headings = headingPattern.Matches(normalized);

        if (headings.Count == 0)
        {
            // A non-numbered source remains one editable draft rather than being discarded.
            drafts.Add(new BulkQuestionDraft
            {
                SourceName = source,
                SourceIndex = 1,
                Text = normalized.Trim()
            });
            return drafts;
        }

        for (var headingIndex = 0; headingIndex < headings.Count; headingIndex++)
        {
            var heading = headings[headingIndex];
            var contentStart = heading.Index + heading.Length;
            var contentEnd = headingIndex + 1 < headings.Count
                ? headings[headingIndex + 1].Index
                : normalized.Length;
            var body = normalized[contentStart..contentEnd].Trim();
            var topic = heading.Groups["topic"].Value.Trim();
            // Treat option/answer labels as structural boundaries even when the source
            // has no blank lines between rows (common in plain-text exports).
            var paragraphs = Regex.Split(
                    body,
                    @"(?:\n[ \t]*\n+|\n(?=\s*(?:\(?[A-D]\)?[.)]\s+|(?:Correct\s+)?Answer\s*:|Explanation\s*:|Rationale\s*:)))",
                    RegexOptions.IgnoreCase)
                .Select(value => Regex.Replace(value.Trim(), @"\s*\n\s*", " ").Trim())
                .Where(value => value.Length > 0)
                .ToList();

            var draft = new BulkQuestionDraft
            {
                SourceName = source,
                SourceIndex = int.TryParse(heading.Groups["number"].Value, out var sourceIndex)
                    ? sourceIndex : headingIndex + 1,
                Topic = topic
            };

            // Inline text after Q1./Question 1: is the question statement.
            // A vertical-bar heading (Question 1 | Topic) carries a topic instead.
            var questionParts = new List<string>();
            if (!string.Equals(heading.Groups["separator"].Value, "|", StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(topic))
                questionParts.Add(topic);
            var explanationParts = new List<string>();
            foreach (var paragraph in paragraphs)
            {
                var option = Regex.Match(paragraph, @"^\(?([A-D])\)?[.)]\s*(.+)$", RegexOptions.IgnoreCase);
                if (option.Success)
                {
                    draft.Options.Add((option.Groups[1].Value.ToUpperInvariant(), option.Groups[2].Value.Trim()));
                    continue;
                }

                var answer = Regex.Match(paragraph, @"^(?:Correct\s+)?Answer\s*:\s*(.*)$", RegexOptions.IgnoreCase);
                if (answer.Success)
                {
                    draft.Answer = answer.Groups[1].Value.Trim();
                    continue;
                }

                var explanation = Regex.Match(paragraph, @"^(?:Explanation|Rationale)\s*:\s*(.*)$", RegexOptions.IgnoreCase);
                if (explanation.Success)
                {
                    explanationParts.Add(explanation.Groups[1].Value.Trim());
                    continue;
                }

                if (draft.Options.Count > 0)
                    explanationParts.Add(paragraph);
                else if (questionParts.Count == 0)
                    questionParts.Add(paragraph);
                else
                    explanationParts.Add(paragraph);
            }

            draft.Text = string.Join(Environment.NewLine, questionParts);
            draft.Explanation = string.Join(Environment.NewLine + Environment.NewLine, explanationParts);
            // Keep heading-only/visual questions reviewable; never fabricate a statement or answer.
            drafts.Add(draft);
        }

        return drafts;
    }

    private static List<BulkQuestionDraft> ParseTabularText(string source, string text)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2) return [];
        var headers = lines[0].Split('\t').Select((value, index) => (Key: value.Trim(), Index: index))
            .ToDictionary(x => x.Key, x => x.Index, StringComparer.OrdinalIgnoreCase);
        if (!headers.ContainsKey("Question")) return ParseQuestionText(source, text);
        string Get(string[] cells, string key) => headers.TryGetValue(key, out var i) && i < cells.Length ? cells[i].Trim() : string.Empty;
        var result = new List<BulkQuestionDraft>();
        foreach (var line in lines.Skip(1))
        {
            var cells = line.Split('\t');
            var q = Get(cells, "Question");
            if (q.Length == 0) continue;
            var draft = new BulkQuestionDraft { SourceName = source, SourceIndex = result.Count + 2, Text = q, Answer = Get(cells, "Correct Answer(s)"), Explanation = Get(cells, "Explanation"), Difficulty = Get(cells, "Difficulty"), Tags = Get(cells, "Tags") };
            foreach (var key in new[] { "A", "B", "C", "D" })
            {
                var value = Get(cells, "Option " + key);
                if (value.Length > 0) draft.Options.Add((key, value));
            }
            if (double.TryParse(Get(cells, "Marks"), NumberStyles.Number, CultureInfo.InvariantCulture, out var marks)) draft.Marks = marks;
            if (double.TryParse(Get(cells, "Negative Marks"), NumberStyles.Number, CultureInfo.InvariantCulture, out var negative)) draft.NegativeMarks = negative;
            result.Add(draft);
        }
        return result;
    }

    private static List<BulkQuestionDraft> ParseCsvText(string source, string text)
    {
        // CSV extraction is emitted as tab-delimited rows by the source reader.
        return ParseTabularText(source, text);
    }
}
