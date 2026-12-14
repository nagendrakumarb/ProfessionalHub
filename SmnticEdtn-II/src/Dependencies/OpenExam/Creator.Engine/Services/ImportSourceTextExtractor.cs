using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace OpenExamSuite.Creator.Engine.Services;

/// <summary>
/// Extracts text from common office and text sources without OCR or external services.
/// Images are returned as original bytes; PDF page rendering is handled by the PDF reader
/// integration and is intentionally not simulated here.
/// </summary>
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
            ".doc" or ".xls" => throw new NotSupportedException(
                $"The binary {extension} format is not supported by the built-in reader. Save it as { (extension == ".doc" ? ".docx" : ".xlsx") } and retry."),
            ".pdf" => throw new NotSupportedException(
                "PDF page text and image extraction requires the PDF rendering reader. This file has not been interpreted or altered."),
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

            var normalized = target.Replace('\\', '/').TrimStart('/');
            var entryPath = normalized.StartsWith("xl/", StringComparison.Ordinal)
                ? normalized
                : "xl/" + normalized;
            var sheetEntry = archive.GetEntry(entryPath)
                ?? archive.GetEntry("xl/" + Path.GetFileName(normalized));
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
