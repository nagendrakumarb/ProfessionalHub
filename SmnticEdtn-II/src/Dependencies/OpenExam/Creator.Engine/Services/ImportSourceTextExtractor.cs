using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using UglyToad.PdfPig;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using NPOI.HSSF.UserModel;
using NPOI.SS.UserModel;
using System.Globalization;

namespace OpenExamSuite.Creator.Engine.Services;

/// <summary>
/// Extracts text from common office and text sources without OCR or external services.
/// Images are returned as original bytes; PDF page rendering is handled by the PDF reader
/// integration and is intentionally not simulated here.
/// </summary>
public sealed record EmbeddedDocumentImage(byte[] Data, string RelationshipId, string MediaPath, string NearbyText, int DocumentOrder);

public sealed class ImportSourceTextExtractor
{
    private static readonly XNamespace WordNs = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace SheetNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";

    public async Task<string> ExtractTextAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
            throw new FileNotFoundException("The import source file was not found.", filePath);

        var extension = Path.GetExtension(filePath);
        return extension.ToLowerInvariant() switch
        {
            ".txt" => await File.ReadAllTextAsync(filePath, cancellationToken),
            ".csv" => FormatCsv(await File.ReadAllTextAsync(filePath, cancellationToken)),
            ".docx" => ExtractDocx(filePath),
            ".xlsx" => ExtractXlsx(filePath),
            ".doc" => ExtractDoc(filePath),
            ".xls" => ExtractXls(filePath),
            ".pdf" => ExtractPdfText(filePath),
            _ => throw new NotSupportedException($"Text extraction is not available for '{extension}'.")
        };
    }

    public async Task<byte[]> ReadImageBytesAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var extension = Path.GetExtension(filePath);
        if (!new[] { ".jpg", ".jpeg", ".png", ".bmp", ".tif", ".tiff", ".gif", ".webp" }
            .Contains(extension, StringComparer.OrdinalIgnoreCase))
            throw new NotSupportedException($"'{extension}' is not a supported standalone image format.");

        var bytes = await File.ReadAllBytesAsync(filePath, cancellationToken);
        if (bytes.Length == 0)
            throw new InvalidDataException("The selected image is empty.");
        return bytes;
    }


    /// <summary>
    /// Extracts original embedded PDF image objects with their page and placement bounds.
    /// Images that PdfPig cannot decode to PNG are retained in their original encoded form.
    /// </summary>
    public IReadOnlyList<PuzzleImageAsset> ExtractPdfImages(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
            throw new FileNotFoundException("The PDF source file was not found.", filePath);
        if (!string.Equals(Path.GetExtension(filePath), ".pdf", StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException("Embedded image extraction requires a .pdf source file.");

        using var document = PdfDocument.Open(filePath);
        var images = new List<PuzzleImageAsset>();
        foreach (var page in document.GetPages())
        {
            var imageIndex = 0;
            foreach (var image in page.GetImages())
            {
                byte[]? bytes = null;
                if (image.TryGetPng(out var pngBytes) && pngBytes is { Length: > 0 })
                    bytes = pngBytes;
                else if (!image.RawMemory.IsEmpty)
                    bytes = image.RawMemory.ToArray();

                if (bytes is not { Length: > 0 } || IsVisuallyBlankImage(bytes))
                    continue;

                var bounds = image.BoundingBox;
                var region = FormattableString.Invariant(
                    $"x={bounds.Left:0.##};y={bounds.Bottom:0.##};w={bounds.Width:0.##};h={bounds.Height:0.##}");
                images.Add(new PuzzleImageAsset(
                    Path.GetFileName(filePath),
                    ++imageIndex,
                    bytes,
                    page.Number,
                    region));
            }
        }

        return images;
    }

    private static bool IsVisuallyBlankImage(byte[] bytes)
    {
        try
        {
            using var image = Image.Load<Rgba32>(bytes);
            if (image.Width < 2 || image.Height < 2)
                return true;

            // Sample the inner image area so thin PDF frames do not turn an otherwise
            // empty white/transparent object into a question. Keep images with visible
            // variation, including small icons and diagrams.
            var colors = new HashSet<uint>();
            for (var row = 0; row < 10; row++)
            {
                var y = Math.Clamp((int)(image.Height * (0.1 + row * 0.08)), 0, image.Height - 1);
                var pixels = image.GetPixelRowSpan(y);
                for (var column = 0; column < 10; column++)
                {
                    var x = Math.Clamp((int)(image.Width * (0.1 + column * 0.08)), 0, image.Width - 1);
                    var pixel = pixels[x];
                    colors.Add(((uint)(pixel.R >> 4) << 12)
                        | ((uint)(pixel.G >> 4) << 8)
                        | ((uint)(pixel.B >> 4) << 4)
                        | (uint)(pixel.A >> 4));
                    if (colors.Count > 2)
                        return false;
                }
            }

            return true;
        }
        catch (UnknownImageFormatException)
        {
            return false;
        }
        catch (InvalidImageContentException)
        {
            return false;
        }
    }

    private static string ExtractPdfText(string path)
    {
        using var document = PdfDocument.Open(path);
        var pages = new List<string>(document.NumberOfPages);
        foreach (var page in document.GetPages())
        {
            var text = ContentOrderTextExtractor.GetText(page);
            pages.Add(text);
        }

        return string.Join(Environment.NewLine + Environment.NewLine, pages);
    }

    /// <summary>
    /// Legacy binary .doc files require the optional HWPF reader, which is not part of the
    /// NPOI package referenced by Creator.Engine. Fail clearly rather than referencing an
    /// unavailable namespace or silently returning empty content.
    /// </summary>
    private static string ExtractDoc(string path)
    {
        throw new NotSupportedException(
            "Legacy .doc files are not supported by the current Creator.Engine dependencies. Save the document as .docx and import it again.");
    }

    /// <summary>Extracts cell values from legacy Excel .xls workbooks.</summary>
    private static string ExtractXls(string path)
    {
        using var stream = File.OpenRead(path);
        using var workbook = new HSSFWorkbook(stream);
        var formatter = new DataFormatter(CultureInfo.InvariantCulture);
        var output = new StringBuilder();

        for (var sheetIndex = 0; sheetIndex < workbook.NumberOfSheets; sheetIndex++)
        {
            var sheet = workbook.GetSheetAt(sheetIndex);
            if (sheetIndex > 0)
                output.AppendLine();

            output.AppendLine($"[{sheet.SheetName}]");
            var evaluator = workbook.GetCreationHelper().CreateFormulaEvaluator();
            for (var rowIndex = sheet.FirstRowNum; rowIndex <= sheet.LastRowNum; rowIndex++)
            {
                var row = sheet.GetRow(rowIndex);
                if (row is null)
                {
                    output.AppendLine();
                    continue;
                }

                var values = Enumerable.Range(0, Math.Max(row.LastCellNum, (short)0))
                    .Select(cellIndex =>
                    {
                        var cell = row.GetCell(cellIndex);
                        return cell is null ? string.Empty : formatter.FormatCellValue(cell, evaluator);
                    });
                output.AppendLine(string.Join("\t", values));
            }
        }

        return output.ToString().TrimEnd();
    }

    private static string ExtractDocx(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        var entry = archive.GetEntry("word/document.xml")
            ?? throw new InvalidDataException("The Word document does not contain its main document part.");
        using var stream = entry.Open();
        var document = XDocument.Load(stream);
        return string.Join(Environment.NewLine,
            document.Descendants(WordNs + "p")
                .Select(paragraph => string.Concat(paragraph.Descendants(WordNs + "t").Select(text => text.Value)))
                .Where(text => !string.IsNullOrWhiteSpace(text)));
    }

    private static string ExtractXlsx(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        var workbookEntry = archive.GetEntry("xl/workbook.xml")
            ?? throw new InvalidDataException("The Excel workbook part is missing.");
        var relsEntry = archive.GetEntry("xl/_rels/workbook.xml.rels")
            ?? throw new InvalidDataException("The Excel workbook relationships are missing.");

        XDocument workbook;
        XDocument relationships;
        using (var stream = workbookEntry.Open()) workbook = XDocument.Load(stream);
        using (var stream = relsEntry.Open()) relationships = XDocument.Load(stream);

        var targets = relationships.Root?.Elements(PackageRelNs + "Relationship")
            .Where(rel => (string?)rel.Attribute("Id") != null)
            .ToDictionary(
                rel => (string)rel.Attribute("Id")!,
                rel => (string)rel.Attribute("Target")!,
                StringComparer.Ordinal)
            ?? new Dictionary<string, string>();

        var sharedStrings = new List<string>();
        if (archive.GetEntry("xl/sharedStrings.xml") is { } sharedEntry)
        {
            using var stream = sharedEntry.Open();
            var shared = XDocument.Load(stream);
            sharedStrings = shared.Descendants(SheetNs + "si")
                .Select(si => string.Concat(si.Descendants(SheetNs + "t").Select(t => t.Value)))
                .ToList();
        }

        var output = new StringBuilder();
        foreach (var sheet in workbook.Descendants(SheetNs + "sheet"))
        {
            var relationshipId = (string?)sheet.Attribute(RelNs + "id");
            if (relationshipId is null || !targets.TryGetValue(relationshipId, out var target))
                continue;

            var entryPath = ResolvePackagePath("xl/workbook.xml", target);
            var sheetEntry = archive.GetEntry(entryPath);
            if (sheetEntry is null)
                continue;

            output.AppendLine($"[{(string?)sheet.Attribute("name") ?? "Sheet"}]");
            using var stream = sheetEntry.Open();
            var sheetDocument = XDocument.Load(stream);
            foreach (var row in sheetDocument.Descendants(SheetNs + "row"))
            {
                var values = row.Elements(SheetNs + "c").Select(cell =>
                {
                    var value = cell.Element(SheetNs + "v")?.Value ?? string.Empty;
                    return (string?)cell.Attribute("t") == "s"
                        && int.TryParse(value, out var index)
                        && index >= 0 && index < sharedStrings.Count
                            ? sharedStrings[index]
                            : value;
                });
                output.AppendLine(string.Join("\t", values));
            }
        }

        return output.ToString().TrimEnd();
    }


    /// <summary>Reads embedded DOCX images in document order and retains nearby paragraph text for review-time association.</summary>
    public IReadOnlyList<EmbeddedDocumentImage> ExtractDocxImages(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
            throw new FileNotFoundException("The import source file was not found.", filePath);
        if (!string.Equals(Path.GetExtension(filePath), ".docx", StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException("Embedded image extraction is currently available for DOCX files.");

        using var archive = ZipFile.OpenRead(filePath);
        var documentEntry = archive.GetEntry("word/document.xml")
            ?? throw new InvalidDataException("The Word document does not contain its main document part.");
        var relationshipEntry = archive.GetEntry("word/_rels/document.xml.rels")
            ?? throw new InvalidDataException("The Word document image relationships are missing.");
        XDocument document;
        XDocument relationships;
        using (var stream = documentEntry.Open()) document = XDocument.Load(stream);
        using (var stream = relationshipEntry.Open()) relationships = XDocument.Load(stream);

        var targets = relationships.Root?.Elements(PackageRelNs + "Relationship")
            .Where(rel => (string?)rel.Attribute("Id") is not null
                && (string?)rel.Attribute("Target") is not null
                && (string?)rel.Attribute("TargetMode") != "External")
            .ToDictionary(rel => (string)rel.Attribute("Id")!, rel => (string)rel.Attribute("Target")!, StringComparer.Ordinal)
            ?? new Dictionary<string, string>();

        var results = new List<EmbeddedDocumentImage>();
        var order = 0;
        foreach (var paragraph in document.Descendants(WordNs + "p"))
        {
            var nearbyText = string.Concat(paragraph.Descendants(WordNs + "t").Select(t => t.Value));
            foreach (var embed in paragraph.Descendants().Attributes(RelNs + "embed"))
            {
                var id = embed.Value;
                if (!targets.TryGetValue(id, out var target)) continue;
                var mediaPath = ResolvePackagePath("word/document.xml", target);
                var imageEntry = archive.GetEntry(mediaPath);
                if (imageEntry is null) continue;
                using var imageStream = imageEntry.Open();
                using var buffer = new MemoryStream();
                imageStream.CopyTo(buffer);
                results.Add(new EmbeddedDocumentImage(buffer.ToArray(), id, mediaPath, nearbyText, order++));
            }
        }
        return results;
    }

    private static string ResolvePackagePath(string sourcePart, string target)
    {
        var normalizedTarget = target.Replace('\\', '/');
        var combined = normalizedTarget.StartsWith("/", StringComparison.Ordinal)
            ? normalizedTarget.TrimStart('/')
            : $"{Path.GetDirectoryName(sourcePart)?.Replace('\\', '/')}/{normalizedTarget}";
        var segments = new List<string>();
        foreach (var segment in combined.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == ".") continue;
            if (segment == "..") { if (segments.Count > 0) segments.RemoveAt(segments.Count - 1); continue; }
            segments.Add(segment);
        }
        return string.Join("/", segments);
    }

    private static string FormatCsv(string csv)
    {
        var rows = ParseCsv(csv);
        return string.Join(Environment.NewLine, rows.Select(row => string.Join("\t", row)));
    }

    private static IReadOnlyList<IReadOnlyList<string>> ParseCsv(string input)
    {
        var rows = new List<IReadOnlyList<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;

        for (var i = 0; i < input.Length; i++)
        {
            var ch = input[i];
            if (ch == '"')
            {
                if (quoted && i + 1 < input.Length && input[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else quoted = !quoted;
            }
            else if (!quoted && ch == ',')
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if (!quoted && (ch == '\r' || ch == '\n'))
            {
                if (ch == '\r' && i + 1 < input.Length && input[i + 1] == '\n') i++;
                row.Add(field.ToString());
                field.Clear();
                rows.Add(row);
                row = [];
            }
            else field.Append(ch);
        }

        if (quoted)
            throw new InvalidDataException("The CSV file contains an unclosed quoted field.");

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }

        return rows;
    }
}
