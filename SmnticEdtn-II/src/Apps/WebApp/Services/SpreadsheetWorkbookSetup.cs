using Radzen.Blazor.Spreadsheet;
using Radzen.Documents.Spreadsheet;

namespace ProfessionalHub.Services;

public static class SpreadsheetWorkbookSetup
{
    public static readonly Dictionary<string, SpreadsheetCellType> CellTypes = new(StringComparer.Ordinal)
    {
        ["date-picker"] = new() { EditorType = typeof(ProfessionalHub.Components.Spreadsheet.DateSpreadsheetCellEditor) },
        ["number-input"] = new() { EditorType = typeof(ProfessionalHub.Components.Spreadsheet.NumberSpreadsheetCellEditor) },
        ["integer-input"] = new() { EditorType = typeof(ProfessionalHub.Components.Spreadsheet.IntegerSpreadsheetCellEditor) },
        ["list-picker"] = new() { EditorType = typeof(ProfessionalHub.Components.Spreadsheet.ListSpreadsheetCellEditor) },
        ["boolean-checkbox"] = new()
        {
            EditorType = typeof(ProfessionalHub.Components.Spreadsheet.BooleanSpreadsheetCellEditor),
            RendererType = typeof(ProfessionalHub.Components.Spreadsheet.BooleanSpreadsheetCellRenderer)
        }
    };

    public static void SetDateColumn(Worksheet sheet, int column)
    {
        var range = DataRows(sheet, column);
        sheet.Cells.SetCustomType(range, "date-picker");
        for (var row = 1; row < sheet.RowCount; row++)
            sheet.Cells[row, column].Format.NumberFormat = "yyyy-mm-dd";
    }

    public static void SetNumberColumn(Worksheet sheet, int column, string format = "0.##")
    {
        sheet.Cells.SetCustomType(DataRows(sheet, column), "number-input");
        for (var row = 1; row < sheet.RowCount; row++)
            sheet.Cells[row, column].Format.NumberFormat = format;
    }

    public static void SetIntegerColumn(Worksheet sheet, int column, string format = "0")
    {
        sheet.Cells.SetCustomType(DataRows(sheet, column), "integer-input");
        for (var row = 1; row < sheet.RowCount; row++)
            sheet.Cells[row, column].Format.NumberFormat = format;
    }

    public static void SetBooleanColumn(Worksheet sheet, int column)
    {
        sheet.Cells.SetCustomType(DataRows(sheet, column), "boolean-checkbox");
    }

    public static void SetDropdownColumn(Worksheet sheet, int column, IEnumerable<string> choices, string message)
    {
        var values = choices.Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.Ordinal).ToArray();
        if (values.Length == 0) return;
        sheet.Cells.SetCustomType(DataRows(sheet, column), "list-picker");
        // Radzen uses this in-memory list for the cell dropdown. Most of these workbook lists are
        // below Excel's literal-list limit; custom user-entered values remain editable as text.
        var list = string.Join(",", values.Select(value => value.Replace("\"", "\"\"", StringComparison.Ordinal)));
        sheet.Validation.Add(DataRows(sheet, column), new DataValidationRule
        {
            Type = DataValidationType.List,
            Formula1 = $"\"{list}\"",
            AllowBlank = true,
            ErrorStyle = DataValidationErrorStyle.Warning,
            ShowErrorMessage = true,
            ErrorTitle = "Choose a listed value",
            Error = message
        });
    }

    public static string CellText(Cell cell) => cell.Value switch
    {
        bool value => value ? "Yes" : "No",
        DateTime date => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        decimal number => number.ToString(System.Globalization.CultureInfo.InvariantCulture),
        double number => number.ToString(System.Globalization.CultureInfo.InvariantCulture),
        _ => cell.Value?.ToString()?.Trim() ?? string.Empty
    };

    private static RangeRef DataRows(Worksheet sheet, int column) =>
        new(new CellRef(1, column), new CellRef(Math.Max(1, sheet.RowCount - 1), column));
}
