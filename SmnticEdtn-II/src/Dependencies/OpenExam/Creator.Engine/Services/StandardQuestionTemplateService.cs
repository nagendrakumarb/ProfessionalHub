using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace OpenExamSuite.Creator.Engine.Services;

/// <summary>
/// Creates and reads the text-only standard question workbook. This workflow deliberately
/// does not create, read, or extract spreadsheet image parts.
/// </summary>
public sealed class StandardQuestionTemplateService
{
    private static readonly string[] Headers = BulkQuestionImportService.StandardTemplateColumns.ToArray();

    public byte[] CreateTemplate()
    {
        using var output = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(output, SpreadsheetDocumentType.Workbook))
        {
            var workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new Workbook();
            var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
            var sheetData = new SheetData();
            worksheetPart.Worksheet = new Worksheet(sheetData);

            var header = new Row { RowIndex = 1U };
            for (var column = 0; column < Headers.Length; column++)
                header.Append(CreateTextCell(Headers[column], column, 1));
            sheetData.Append(header);

            var example = new Row { RowIndex = 2U };
            var exampleValues = new[]
            {
                "General", "Replace this example with your question",
                "First option", "Second option", "Third option", "Fourth option",
                "A", "Optional explanation", "Medium", "sample", "1", "0"
            };
            for (var column = 0; column < exampleValues.Length; column++)
                example.Append(CreateTextCell(exampleValues[column], column, 2));
            sheetData.Append(example);

            var sheets = workbookPart.Workbook.AppendChild(new Sheets());
            sheets.Append(new Sheet
            {
                Id = workbookPart.GetIdOfPart(worksheetPart),
                SheetId = 1U,
                Name = "Questions"
            });
            workbookPart.Workbook.Save();
        }
        return output.ToArray();
    }

    public IReadOnlyList<BulkQuestionDraft> ReadTemplate(Stream source, string sourceName = "questions.xlsx")
    {
        ArgumentNullException.ThrowIfNull(source);
        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        buffer.Position = 0;
        using var document = SpreadsheetDocument.Open(buffer, false);
        var workbookPart = document.WorkbookPart
            ?? throw new InvalidDataException("The Excel workbook is missing its workbook part.");
        var sheet = workbookPart.Workbook.Sheets?.Elements<Sheet>().FirstOrDefault()
            ?? throw new InvalidDataException("The Excel workbook does not contain a worksheet.");
        var worksheetPart = (WorksheetPart)workbookPart.GetPartById(sheet.Id?.Value ?? throw new InvalidDataException("The worksheet relationship is missing."));
        var rows = worksheetPart.Worksheet.GetFirstChild<SheetData>()?.Elements<Row>().ToArray()
            ?? [];
        if (rows.Length == 0)
            throw new InvalidDataException("The standard question template is empty.");

        var sharedStrings = workbookPart.SharedStringTablePart?.SharedStringTable
            .Elements<SharedStringItem>()
            .Select(item => item.InnerText)
            .ToArray() ?? [];
        var headerCells = ReadRow(rows[0], sharedStrings);
        var columns = headerCells
            .Select((name, index) => (Name: name.Trim(), Index: index))
            .Where(item => item.Name.Length > 0)
            .ToDictionary(item => item.Name, item => item.Index, StringComparer.OrdinalIgnoreCase);

        foreach (var required in new[] { "Question", "Option A", "Option B", "Correct Answer(s)" })
            if (!columns.ContainsKey(required))
                throw new InvalidDataException($"The standard template is missing the '{required}' column.");

        var drafts = new List<BulkQuestionDraft>();
        for (var rowIndex = 1; rowIndex < rows.Length; rowIndex++)
        {
            var values = ReadRow(rows[rowIndex], sharedStrings);
            string Get(string name) => columns.TryGetValue(name, out var index) && index < values.Count
                ? values[index].Trim()
                : string.Empty;

            var questionText = Get("Question");
            var options = new[]
            {
                ("A", Get("Option A")), ("B", Get("Option B")),
                ("C", Get("Option C")), ("D", Get("Option D"))
            };
            if (string.IsNullOrWhiteSpace(questionText)
                && options.All(option => string.IsNullOrWhiteSpace(option.Item2))
                && string.IsNullOrWhiteSpace(Get("Correct Answer(s)")))
                continue;

            if (string.IsNullOrWhiteSpace(questionText))
                throw new InvalidDataException($"Row {rowIndex + 1} contains options or answers but no question text.");

            var draft = new BulkQuestionDraft
            {
                SourceName = sourceName,
                SourceIndex = rowIndex + 1,
                Text = questionText,
                Explanation = Get("Explanation"),
                Answer = Get("Correct Answer(s)")
            };
            foreach (var (key, text) in options.Where(option => !string.IsNullOrWhiteSpace(option.Item2)))
                draft.Options.Add((key, text));
            if (draft.Options.Count < 2)
                throw new InvalidDataException($"Row {rowIndex + 1} must contain at least two options.");

            var validKeys = draft.Options.Select(option => option.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var answerKeys = draft.Answer.Split(new[] { ',', ';', '|', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (answerKeys.Length == 0 || answerKeys.Any(key => !validKeys.Contains(key)))
                throw new InvalidDataException($"Row {rowIndex + 1} has a correct answer that does not match an available option.");

            drafts.Add(draft);
        }

        return drafts;
    }

    private static Cell CreateTextCell(string value, int columnIndex, int rowNumber) => new()
    {
        CellReference = GetColumnName(columnIndex) + rowNumber.ToString(CultureInfo.InvariantCulture),
        DataType = CellValues.InlineString,
        InlineString = new InlineString(new Text(value ?? string.Empty))
    };

    private static IReadOnlyList<string> ReadRow(Row row, IReadOnlyList<string> sharedStrings)
    {
        var values = new List<string>();
        foreach (var cell in row.Elements<Cell>())
        {
            var index = GetColumnIndex(cell.CellReference?.Value);
            while (values.Count <= index)
                values.Add(string.Empty);

            var value = cell.CellValue?.Text ?? cell.InlineString?.InnerText ?? string.Empty;
            if (cell.DataType?.Value == CellValues.SharedString
                && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var sharedIndex)
                && sharedIndex >= 0 && sharedIndex < sharedStrings.Count)
                value = sharedStrings[sharedIndex];
            values[index] = value;
        }
        return values;
    }

    private static string GetColumnName(int zeroBasedIndex)
    {
        var value = zeroBasedIndex + 1;
        var name = string.Empty;
        while (value > 0) { value--; name = (char)('A' + value % 26) + name; value /= 26; }
        return name;
    }

    private static int GetColumnIndex(string? cellReference)
    {
        if (string.IsNullOrWhiteSpace(cellReference))
            throw new InvalidDataException("An Excel cell is missing its reference.");
        var index = 0;
        foreach (var character in cellReference)
        {
            if (!char.IsLetter(character))
                break;
            index = checked(index * 26 + char.ToUpperInvariant(character) - 'A' + 1);
        }
        return index - 1;
    }
}
