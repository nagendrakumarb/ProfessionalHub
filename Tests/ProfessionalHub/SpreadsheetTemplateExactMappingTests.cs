using ProfessionalHub.Services;
using Xunit;

namespace ProfessionalHub.Import.Tests;

public sealed class SpreadsheetTemplateExactMappingTests
{
    [Fact]
    public void UsesExactHeadersAndLeavesUnmatchedColumnsOutsideTheMap()
    {
        var headers = new[] { "Date", "Type", "Category", "Amount (INR)" };
        var source = new[] { "Date", "Item", "Grand Total" };

        var map = SpreadsheetTemplateMatcher.BuildExactColumnMap(headers, source, []);

        Assert.Equal(0, map[0]);
        Assert.False(map.ContainsKey(2));
        Assert.False(map.ContainsKey(3));
        Assert.DoesNotContain(1, map.Values);
        Assert.DoesNotContain(2, map.Values);
    }

    [Fact]
    public void UsesOnlyExplicitSavedMappingsForDifferentHeadings()
    {
        var headers = new[] { "Date", "Category", "Amount (INR)" };
        var source = new[] { "Bill Date", "Item", "Grand Total" };
        var explicitMappings = new[]
        {
            new SpreadsheetFieldMapping { SourceField = "Bill Date", TargetField = "Date" },
            new SpreadsheetFieldMapping { SourceField = "Item", TargetField = "Category" },
            new SpreadsheetFieldMapping { SourceField = "Grand Total", TargetField = "Amount (INR)" }
        };

        var map = SpreadsheetTemplateMatcher.BuildExactColumnMap(headers, source, explicitMappings);

        Assert.Equal(0, map[0]);
        Assert.Equal(1, map[1]);
        Assert.Equal(2, map[2]);
    }

    [Fact]
    public void DoesNotGuessFromSemanticSimilarity()
    {
        var headers = new[] { "Amount (INR)", "Category" };
        var source = new[] { "Grand Total", "Item" };

        var map = SpreadsheetTemplateMatcher.BuildExactColumnMap(headers, source, []);

        Assert.Empty(map);
    }
}
