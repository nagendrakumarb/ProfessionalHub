using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

public sealed class SpreadsheetTemplateDefinition : ICanonicalEntity<string>
{
    public string ModuleName => "Import";
    public string EntityFolder => "Templates";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Module { get; set; } = "";
    public string Name { get; set; } = "";
    public List<string> Headers { get; set; } = [];
    public List<SpreadsheetFieldMapping> Mappings { get; set; } = [];
}

public sealed class SpreadsheetFieldMapping
{
    public string SourceField { get; set; } = "";
    public string TargetField { get; set; } = "";
}

public sealed class SpreadsheetTemplateMapperDefinition : ICanonicalEntity<string>
{
    public string ModuleName => "Import";
    public string EntityFolder => "Mappers";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Module { get; set; } = "";
    public string Name { get; set; } = "";
    public List<SpreadsheetFieldMapping> Mappings { get; set; } = [];
}

public static class SpreadsheetTemplateMatcher
{
    public static IReadOnlyList<string> ExistingGridHeaders(string module) => module switch
    {
        "Medical Records" => ["Date", "Family member", "Family member ID (keep unchanged)", "Clinical category", "Record type", "Doctor / facility", "Test / visit", "Result", "Unit", "Reference range", "Notes", "Record ID (keep unchanged)"],
        "Income & Expenditure" => ["Date", "Type", "Category", "Amount (INR)", "Shop / person", "Reference", "Source", "Notes", "Record ID (keep unchanged)"],
        "Directory" => ["Name", "Entity type", "Relationship", "Mobile", "WhatsApp", "Email", "Birthday", "Address", "Notes", "Record ID (keep unchanged)"],
        "Quick Capture" => ["Date", "Key", "Value", "Captured", "Record ID (keep unchanged)"],
        "Household Stock" => ["Item", "Stock type", "Custom type", "Quantity", "Unit", "Low-stock threshold", "Average daily use", "Supplier lead days", "For person", "Notes", "Record ID (keep unchanged)", "Linked vault record", "Linked prescription"],
        "Personal Vault" => ["Record name", "Category", "Person", "Details (protected values require unlock)", "Maturity date", "Expiry date", "Renewal date", "Protect details?", "Record ID (keep unchanged)"],
        "Prescription medicines" => ["Brand / medicine", "Generic equivalent", "Composition", "Dosage", "Frequency", "Daily timing", "For person", "Prescriber", "Date", "Notes", "Record ID (keep unchanged)"],
        _ => []
    };

    public static SpreadsheetTemplateDefinition? FindBest(IEnumerable<SpreadsheetTemplateDefinition> templates, string module, IEnumerable<string> incomingHeaders)
    {
        var incoming = incomingHeaders.Select(Normalize).Where(x => x.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (incoming.Count == 0) return null;
        return templates.Where(t => t.Module.Equals(module, StringComparison.OrdinalIgnoreCase) && t.Headers.Count > 0)
            .Select(t => new { Template = t, Score = t.Headers.Sum(h => incoming.Max(i => Similarity(Normalize(h), i))) / t.Headers.Count })
            .Where(x => x.Score >= 0.6 && x.Template.Headers.Count(h => incoming.Max(i => Similarity(Normalize(h), i)) >= 0.65) >= Math.Min(2, incoming.Count))
            .OrderByDescending(x => x.Score).ThenByDescending(x => x.Template.Headers.Count).Select(x => x.Template).FirstOrDefault();
    }

    private static double Similarity(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0) return 0;
        if (a == b) return 1;
        if (a.Contains(b, StringComparison.Ordinal) || b.Contains(a, StringComparison.Ordinal)) return Math.Min(a.Length, b.Length) / (double)Math.Max(a.Length, b.Length) * .2 + .8;
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var current = new int[b.Length + 1]; current[0] = i;
            for (var j = 1; j <= b.Length; j++) current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            previous = current;
        }
        return 1 - previous[b.Length] / (double)Math.Max(a.Length, b.Length);
    }

    /// <summary>
    /// Builds a deterministic source-to-template column map. Saved field mappings take
    /// precedence; otherwise only exact normalized header matches are accepted.
    /// No aliases, semantic similarity, fuzzy matching, or positional inference occurs.
    /// </summary>
    public static Dictionary<int, int> BuildExactColumnMap(
        IReadOnlyList<string> templateHeaders,
        IReadOnlyList<string> sourceHeaders,
        IEnumerable<SpreadsheetFieldMapping>? explicitMappings)
    {
        var map = new Dictionary<int, int>();
        var usedSources = new HashSet<int>();

        foreach (var rule in explicitMappings ?? [])
        {
            var target = Enumerable.Range(0, templateHeaders.Count).FirstOrDefault(
                i => Normalize(templateHeaders[i]) == Normalize(rule.TargetField), -1);
            var source = Enumerable.Range(0, sourceHeaders.Count).FirstOrDefault(
                i => Normalize(sourceHeaders[i]) == Normalize(rule.SourceField), -1);
            if (target < 0 || source < 0 || map.ContainsKey(target) || !usedSources.Add(source))
                continue;
            map[target] = source;
        }

        for (var target = 0; target < templateHeaders.Count; target++)
        {
            if (map.ContainsKey(target)) continue;
            var source = Enumerable.Range(0, sourceHeaders.Count).FirstOrDefault(
                i => Normalize(sourceHeaders[i]) == Normalize(templateHeaders[target]), -1);
            if (source >= 0 && usedSources.Add(source)) map[target] = source;
        }

        return map;
    }

    public static string Normalize(string value) => new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}
