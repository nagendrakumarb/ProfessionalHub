using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace ProfessionalHub.CanonicalWorkspace;

public interface IYamlRecordSerializer
{
    string Serialize<T>(T value);
    T? Deserialize<T>(string yaml);
}

public static class YamlRecordPath
{
    public static string Build(string module, string entityFolder, string id)
    {
        static string Safe(string segment)
        {
            if (string.IsNullOrWhiteSpace(segment) || !System.Text.RegularExpressions.Regex.IsMatch(segment, "^[A-Za-z0-9._-]+$") || segment is "." or "..")
                throw new ArgumentException("Canonical module and entity path segments must be simple names.");
            return segment.Trim();
        }

        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A canonical entity ID is required.", nameof(id));
        var encodedId = Uri.EscapeDataString(id)
            .Replace("!", "%21", StringComparison.Ordinal)
            .Replace("'", "%27", StringComparison.Ordinal)
            .Replace("(", "%28", StringComparison.Ordinal)
            .Replace(")", "%29", StringComparison.Ordinal)
            .Replace("*", "%2A", StringComparison.Ordinal);
        return $"{Safe(module)}/{Safe(entityFolder)}/{encodedId}.yaml";
    }
}

public sealed record ParsedInput(string Text, IReadOnlyList<IReadOnlyList<string>> Rows, string SourceFormat);
public sealed record ToleranceNormalizationResult(IReadOnlyList<string[]> Rows,int AdjustedRows,int RemovedSeparatorFields);
public static class MediumImportNormalizer
{
    public static ToleranceNormalizationResult Normalize(IReadOnlyList<string[]> input)
    {
        if(input.Count==0)return new([],0,0);
        static bool IsSeparator(string value)=>value.Trim().Length>0&&value.Trim().All(c=>c is '-' or '–' or '—' or ':' or '|');
        var headers=input[0].Where(x=>!IsSeparator(x)).Select(x=>x.Trim()).ToArray();
        var width=Math.Max(1,headers.Length);var result=new List<string[]>{headers};var adjusted=0;var removed=0;
        foreach(var original in input.Skip(1))
        {
            var fields=original.Select(x=>x.Trim()).ToList();var filtered=fields.Where(x=>!IsSeparator(x)).ToList();var removedThisRow=fields.Count-filtered.Count;removed+=removedThisRow;
            if(filtered.Count>width)
            {
                // In two-column free-text ledgers, keep the final field as the value and
                // join any spacing-induced splits back into the description.
                filtered=[string.Join(" ",filtered.Take(filtered.Count-1)),filtered[^1]];
            }
            if(filtered.Count<width)filtered.AddRange(Enumerable.Repeat(string.Empty,width-filtered.Count));
            if(fields.Count!=width||removedThisRow>0||original.Length!=filtered.Count||!original.SequenceEqual(filtered,StringComparer.Ordinal))adjusted++;
            result.Add(filtered.ToArray());
        }
        return new(result,adjusted,removed);
    }
}
public sealed record TemplateDefinition(string Key, string Name, IReadOnlyList<string> Terms);
public sealed record TemplateMatch(string TemplateKey, double Score);

/// <summary>Headless normalization and matching APIs. File bytes are extracted by host-specific adapters.</summary>
public sealed class IngestionService
{
    public ParsedInput ParseText(string text, string format = "text")
    {
        text ??= string.Empty;
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Where(x=>!string.IsNullOrWhiteSpace(x)).ToArray();
        if(lines.Length>1&&lines.All(x=>x.Contains(':')&&x.IndexOf(':')>0))
        {
            var pairs=lines.Select(x=>(At:x.IndexOf(':'),Line:x)).Where(x=>x.At>0).ToArray();
            if(pairs.Length>=2)return new ParsedInput(text,[pairs.Select(x=>x.Line[..x.At].Trim()).ToArray(),pairs.Select(x=>x.Line[(x.At+1)..].Trim()).ToArray()],format);
        }
        var delimiter = lines.Select(GuessDelimiter).GroupBy(x => x).OrderByDescending(x => x.Count()).Select(x => x.Key).FirstOrDefault('\t');
        var hasDelimited=lines.Any(x=>x.Contains('\t')||x.Contains(',')||x.Contains(';')||x.Contains('|'));
        IReadOnlyList<string>[] rows;
        if(!hasDelimited&&lines.Any(x=>System.Text.RegularExpressions.Regex.IsMatch(x,@"\s{2,}"))) rows=lines.Select(x=>(IReadOnlyList<string>)System.Text.RegularExpressions.Regex.Split(x,@"\s{2,}").Select(v=>v.Trim()).ToArray()).ToArray();
        else if(!hasDelimited) rows=lines.Select(x=>(IReadOnlyList<string>)new[]{x}).ToArray();
        else rows=lines.Select(x=>(IReadOnlyList<string>)SplitDelimited(x,delimiter)).ToArray();
        return new ParsedInput(text, rows, format);
    }

    public ParsedInput FromStructuredRecords<T>(IEnumerable<T> records)
    {
        var values = records.Select(x => (IReadOnlyList<string>)(x is IDictionary<string, object?> d
            ? d.Values.Select(v => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "").ToArray()
            : x?.ToString()?.Split('\t') ?? [])).ToArray();
        return new ParsedInput(string.Join(Environment.NewLine, values.Select(x => string.Join('\t', x))), values, "records");
    }

    public IReadOnlyList<TemplateMatch> MatchTemplates(string input, IEnumerable<TemplateDefinition> templates)
    {
        var terms = Tokenize(input);
        return templates.Select(t => { var expected=t.Terms.SelectMany(Tokenize).Distinct().ToArray(); return new TemplateMatch(t.Key, expected.Length == 0 ? 0 : (double)expected.Count(terms.Contains) / expected.Length); })
            .OrderByDescending(x => x.Score).ToArray();
    }

    private static char GuessDelimiter(string s) => new[] { '\t', ',', ';', '|' }.OrderByDescending(c => s.Count(x => x == c)).First();
    private static string[] SplitDelimited(string line, char delimiter)
    {
        if (delimiter == '\t') return line.Split('\t');
        var output = new List<string>(); var field = new StringBuilder(); var quoted = false;
        for (var i = 0; i < line.Length; i++) { var c = line[i]; if (c == '"') { if (quoted && i + 1 < line.Length && line[i + 1] == '"') { field.Append('"'); i++; } else quoted = !quoted; } else if (c == delimiter && !quoted) { output.Add(field.ToString()); field.Clear(); } else field.Append(c); }
        output.Add(field.ToString()); return output.ToArray();
    }
    private static HashSet<string> Tokenize(string s) => s.Split(new[] { ' ', '\t', '\r', '\n', ',', ';', ':', '.', '/', '-', '_' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(x => x.ToLowerInvariant()).ToHashSet();
}

public sealed record FileExtraction(string FileName, string Extension, string Text, IReadOnlyList<IReadOnlyList<string>> Rows, double Confidence = 1);
public interface IFileContentExtractor { string Extension { get; } ValueTask<FileExtraction> ExtractAsync(string fileName, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default); }
public sealed record FileIngestionContext(string TaskId = "",string Destination = "",string Module = "");
public interface IContextualFileContentExtractor : IFileContentExtractor { ValueTask<FileExtraction> ExtractAsync(string fileName,ReadOnlyMemory<byte> bytes,FileIngestionContext? context,CancellationToken cancellationToken = default); }
public sealed class MultiFormatIngestionRouter(IEnumerable<IFileContentExtractor> extractors)
{
    private readonly Dictionary<string,IFileContentExtractor> byExtension = extractors.ToDictionary(x=>x.Extension,StringComparer.OrdinalIgnoreCase);
    public IReadOnlyCollection<string> SupportedExtensions => byExtension.Keys.ToArray();
    public ValueTask<FileExtraction> ExtractAsync(string fileName, ReadOnlyMemory<byte> bytes, CancellationToken ct = default)
        => ExtractAsync(fileName,bytes,null,ct);
    public ValueTask<FileExtraction> ExtractAsync(string fileName, ReadOnlyMemory<byte> bytes,FileIngestionContext? context,CancellationToken ct = default)
    {
        var extension = Path.GetExtension(fileName);
        if(!byExtension.TryGetValue(extension,out var extractor)) throw new NotSupportedException($"No extractor is registered for '{extension}'.");
        if(bytes.IsEmpty) throw new InvalidDataException("The selected file is empty.");
        return extractor is IContextualFileContentExtractor contextual?contextual.ExtractAsync(fileName,bytes,context,ct):extractor.ExtractAsync(fileName,bytes,ct);
    }
}

public sealed record EditorTab(Guid Id, string Name, string Text, string OriginalText, string Source, bool Dirty);
public sealed class MultiTabBuffer
{
    private readonly List<EditorTab> tabs = [];
    public Guid? ActiveTabId { get; private set; }
    public IReadOnlyList<EditorTab> Tabs => tabs;
    public EditorTab CreateTab(string name, string text = "", string source = "paste") { var t = new EditorTab(Guid.NewGuid(), name, text, text, source, false); tabs.Add(t); ActiveTabId = t.Id; return t; }
    public EditorTab OpenFromSource(string source, string text, string? name = null) => CreateTab(name ?? source, text, source);
    public EditorTab? SwitchTab(Guid id) { ActiveTabId = tabs.Any(x => x.Id == id) ? id : ActiveTabId; return GetTabState(id); }
    public EditorTab RenameTab(Guid id, string name) => Update(id, x => x with { Name = name });
    public EditorTab UpdateText(Guid id, string text) => Update(id, x => x with { Text = text, Dirty = text != x.OriginalText });
    public bool CloseTab(Guid id) { var i = tabs.FindIndex(x => x.Id == id); if (i < 0) return false; tabs.RemoveAt(i); if (ActiveTabId == id) ActiveTabId = tabs.Count == 0 ? null : tabs[Math.Min(i, tabs.Count - 1)].Id; return true; }
    public EditorTab? GetTabState(Guid id) => tabs.FirstOrDefault(x => x.Id == id);
    public EditorTab ApplyTabToTarget(Guid id, Action<string> commit) { var t = GetTabState(id) ?? throw new KeyNotFoundException(); commit(t.Text); var returned = t with { OriginalText = t.Text, Dirty = false }; tabs[tabs.IndexOf(t)] = returned; return returned; }
    private EditorTab Update(Guid id, Func<EditorTab, EditorTab> update) { var i = tabs.FindIndex(x => x.Id == id); if (i < 0) throw new KeyNotFoundException(); return tabs[i] = update(tabs[i]); }
}

public readonly record struct ColumnSelectionRange(int StartLine, int EndLine, int StartColumn, int EndColumn)
{
    public ColumnSelectionRange Normalize() => new(Math.Min(StartLine, EndLine), Math.Max(StartLine, EndLine), Math.Min(StartColumn, EndColumn), Math.Max(StartColumn, EndColumn));
    public int LineCount => Math.Abs(EndLine - StartLine) + 1;
    public int Width => Math.Abs(EndColumn - StartColumn);
}
public sealed record SelectionRange(int Start, int Length);
public static class TextEditing
{
    public static string ShiftLines(string text, int startLine, int endLine, bool outdent, int indentWidth = 4)
    {
        var lines = text.Split('\n'); var a = Math.Clamp(Math.Min(startLine, endLine), 0, lines.Length - 1); var b = Math.Clamp(Math.Max(startLine, endLine), 0, lines.Length - 1);
        for (var i = a; i <= b; i++) lines[i] = outdent ? (lines[i].StartsWith('\t') ? lines[i][1..] : lines[i].TrimStart().Length < lines[i].Length ? lines[i][Math.Min(indentWidth, lines[i].TakeWhile(char.IsWhiteSpace).Count())..] : lines[i]) : new string(' ', indentWidth) + lines[i];
        return string.Join('\n', lines);
    }
    public static string ReorderAndAlign(string text, ColumnSelectionRange selection, IReadOnlyList<int> order)
    {
        var lines = text.Split('\n'); var r = selection.Normalize(); if (r.EndLine >= lines.Length || order.Count != r.LineCount || order.Any(x => x < 0 || x >= r.LineCount) || order.Distinct().Count() != order.Count) throw new ArgumentOutOfRangeException(nameof(selection));
        var chunks = Enumerable.Range(r.StartLine, r.LineCount).Select(i => { var s = lines[i]; var start = Math.Min(r.StartColumn, s.Length); var end = Math.Min(r.EndColumn, s.Length); var value = start < end ? s[start..end] : ""; lines[i] = (s[..start].TrimEnd() + (end < s.Length ? s[end..] : "")).TrimEnd(); return value; }).ToArray();
        var width = chunks.Max(x => x.Length);
        for (var i = 0; i < order.Count; i++) { var line = r.StartLine + i; lines[line] = lines[line].PadRight(r.StartColumn) + chunks[order[i]].PadRight(width); }
        return string.Join('\n', lines);
    }
}

public sealed record ZoomState(double Scale, bool HorizontalScroll, bool VerticalScroll, string OverflowX, string OverflowY);
public sealed class ZoomController
{
    public double Scale { get; private set; } = 1;
    public double ZoomIn() => SetZoom(Scale + .1); public double ZoomOut() => SetZoom(Scale - .1); public double ResetZoom() => SetZoom(1);
    public double SetZoom(double scale) => Scale = Math.Clamp(scale, .5, 2.5);
    public ZoomState Calculate(double contentWidth, double contentHeight, double viewportWidth, double viewportHeight) { var x = contentWidth * Scale > viewportWidth; var y = contentHeight * Scale > viewportHeight; return new(Scale, x, y, x ? "auto" : "hidden", y ? "auto" : "hidden"); }
}

public sealed class CheckoutLease<TKey, TItem> : IDisposable where TKey : notnull
{
    private TItem workingCopy;
    private readonly Action<Guid> onRelease;
    public Guid LeaseId { get; }
    public TKey Key { get; }
    public TKey EntityId => Key;
    public string Borrower { get; }
    public TItem WorkingCopy => IsReleased ? throw new ObjectDisposedException(nameof(CheckoutLease<TKey,TItem>)) : workingCopy;
    public string Version { get; }
    public string? CheckoutVersionToken => string.IsNullOrEmpty(Version) ? null : Version;
    public bool IsReleased { get; private set; }
    public CheckoutLease(Guid leaseId,TKey key,TItem workingCopy,string version,Action<Guid>? onRelease=null,string borrower="unspecified")
    { LeaseId=leaseId;Key=key;this.workingCopy=workingCopy;Version=version;this.onRelease=onRelease??(_=>{});Borrower=borrower; }
    public void Dispose(){if(IsReleased)return;IsReleased=true;workingCopy=default!;onRelease(LeaseId);}
}
public sealed record YamlRecordRead(string? Yaml, string? VersionToken);
public sealed record YamlRecordWrite(bool Success, bool ConflictDetected, string? NewVersionToken);
public sealed record ReturnResult(bool Success, bool ConflictDetected, string? NewVersionToken);
public interface IYamlRecordProvider
{
    string ProviderName { get; }
    ValueTask<bool> IsReadyAsync(CancellationToken ct = default);
    ValueTask<YamlRecordRead> ReadAsync(string relativePath, CancellationToken ct = default);
    ValueTask<YamlRecordWrite> WriteAsync(string relativePath, string yaml, string? expectedVersionToken, CancellationToken ct = default);
    ValueTask DeleteAsync(string relativePath, string? expectedVersionToken = null, CancellationToken ct = default);
    ValueTask<IReadOnlyList<string>> ListAsync(string folderPrefix, CancellationToken ct = default);
}
public sealed record YamlRecordPage<T>(
    IReadOnlyList<T> Items,
    int? Total,
    bool HasMore,
    IReadOnlyDictionary<string, string?> Versions);

/// <summary>Optional provider capability for bounded canonical shelf reads.</summary>
public sealed record YamlRecordBatchWrite(string RelativePath, string Yaml, string? ExpectedVersionToken);
public sealed record YamlRecordBatchDelete(string RelativePath, string? ExpectedVersionToken);
public sealed record YamlRecordBatchResult(string RelativePath, bool Success, bool ConflictDetected, string? VersionToken = null, string? Error = null);

/// <summary>Provider capability for one-interop-call multi-record writes and deletes.</summary>
public interface IYamlRecordBatchProvider : IYamlRecordProvider
{
    ValueTask<IReadOnlyList<YamlRecordBatchResult>> WriteBatchAsync(IReadOnlyList<YamlRecordBatchWrite> requests, CancellationToken ct = default);
    ValueTask<IReadOnlyList<YamlRecordBatchResult>> DeleteBatchAsync(IReadOnlyList<YamlRecordBatchDelete> requests, CancellationToken ct = default);
}

public interface IPagedYamlRecordProvider : IYamlRecordProvider
{
    ValueTask<YamlRecordPage<T>> ReadCollectionPageAsync<T>(
        string fileName, int offset, int limit, string? minimumModifiedUtc = null,
        CancellationToken ct = default);
}

public interface ICanonicalHome<TKey, TItem> where TKey : notnull
{
    ValueTask<TItem?> LocateAsync(TKey key, CancellationToken ct = default);
    ValueTask<CheckoutLease<TKey,TItem>> CheckoutAsync(TKey key, CancellationToken ct = default);
    ValueTask<CheckoutLease<TKey,TItem>> CheckoutAsync(TKey key, string borrowerComponent, CancellationToken ct = default);
    ValueTask<ReturnResult> ReturnAsync(CheckoutLease<TKey,TItem> lease, TItem updated, CancellationToken ct = default);
    ValueTask ReleaseWithoutChangesAsync(CheckoutLease<TKey,TItem> lease);
}

/// <summary>Explicit delete capability exposed by the owner of one canonical shelf.</summary>
public interface ICanonicalDeletableHome<TKey, TItem> where TKey : notnull
{
    ValueTask DeleteAsync(TKey key, string? expectedVersionToken, CancellationToken ct = default);
}

/// <summary>Explicit create capability exposed by the owner of one canonical shelf.</summary>
public interface ICanonicalCreatableHome<TKey, TItem> where TKey : notnull
{
    ValueTask<ReturnResult> CreateAsync(TItem item, CancellationToken ct = default);
}

/// <summary>Read-only paged catalog contract published by the owner of one canonical shelf.</summary>
public interface ICanonicalShelfCatalog<TItem>
{
    ValueTask<YamlRecordPage<TItem>> ReadPageAsync(int offset = 0, int limit = 30, CancellationToken ct = default);
}
public sealed class CanonicalYamlHome<TKey,TItem>(IYamlRecordProvider storage,IYamlRecordSerializer serializer,Func<TKey,string> pathForKey,Func<TItem,TKey> keyForItem) : ICanonicalHome<TKey,TItem> where TKey:notnull
{
    private readonly ConcurrentDictionary<Guid,CheckoutLease<TKey,TItem>> leases=new();
    public async ValueTask<TItem?> LocateAsync(TKey key,CancellationToken ct=default)
    {
        var read=await storage.ReadAsync(pathForKey(key),ct);
        return read.Yaml is null?default:serializer.Deserialize<TItem>(read.Yaml);
    }
    public async ValueTask<CheckoutLease<TKey,TItem>> CheckoutAsync(TKey key,CancellationToken ct=default)
        => await CheckoutAsync(key,"unspecified",ct);
    public async ValueTask<CheckoutLease<TKey,TItem>> CheckoutAsync(TKey key,string borrowerComponent,CancellationToken ct=default)
    {
        var read=await storage.ReadAsync(pathForKey(key),ct);if(read.Yaml is null)throw new KeyNotFoundException($"Canonical record '{key}' was not found.");
        var value=serializer.Deserialize<TItem>(read.Yaml)??throw new InvalidDataException($"Canonical record '{key}' contains invalid YAML.");
        var lease=new CheckoutLease<TKey,TItem>(Guid.NewGuid(),key,value,read.VersionToken??string.Empty,id=>leases.TryRemove(id,out _),borrowerComponent);leases[lease.LeaseId]=lease;return lease;
    }
    public async ValueTask<ReturnResult> ReturnAsync(CheckoutLease<TKey,TItem> lease,TItem updated,CancellationToken ct=default)
    {
        if(!((ICollection<KeyValuePair<Guid,CheckoutLease<TKey,TItem>>>)leases).Remove(new(lease.LeaseId,lease)))
            throw new InvalidOperationException("Lease is not active or is owned by another canonical home.");
        try
        {
            if(!EqualityComparer<TKey>.Default.Equals(keyForItem(updated),lease.Key))
                throw new InvalidOperationException("A returned canonical entity cannot change its key.");

            var result=await storage.WriteAsync(pathForKey(lease.Key),serializer.Serialize(updated),lease.Version,ct);
            return new ReturnResult(result.Success,result.ConflictDetected,result.NewVersionToken);
        }
        finally
        {
            // A return attempt ends the checkout even when validation, provider I/O,
            // or cancellation fails. The caller must obtain a fresh version before retrying.
            lease.Dispose();
            leases.TryRemove(lease.LeaseId,out _);
        }
    }
    public ValueTask ReleaseWithoutChangesAsync(CheckoutLease<TKey,TItem> lease)
    {
        if(!((ICollection<KeyValuePair<Guid,CheckoutLease<TKey,TItem>>>)leases).Remove(new(lease.LeaseId,lease)))
            throw new InvalidOperationException("Lease is not active or is owned by another canonical home.");
        lease.Dispose();
        return ValueTask.CompletedTask;
    }
}
public sealed class InMemoryCanonicalHome<TKey,TItem> : ICanonicalHome<TKey,TItem> where TKey : notnull
{
    private sealed record Entry(TItem Value, string Version); private readonly ConcurrentDictionary<TKey,Entry> entries = new(); private readonly ConcurrentDictionary<Guid,CheckoutLease<TKey,TItem>> leases = new(); private readonly Func<TItem,TItem> copy; private readonly Func<TItem,TKey>? keyForItem;
    public InMemoryCanonicalHome(Func<TItem,TItem>? copy = null, Func<TItem,TKey>? keyForItem = null)
    {
        this.copy=copy??(value=>System.Text.Json.JsonSerializer.Deserialize<TItem>(System.Text.Json.JsonSerializer.Serialize(value))!);
        this.keyForItem=keyForItem;
    }
    public void Seed(TKey key, TItem value) => entries[key] = new(copy(value), Guid.NewGuid().ToString("N"));
    public ValueTask<TItem?> LocateAsync(TKey key,CancellationToken ct=default)=>ValueTask.FromResult(entries.TryGetValue(key,out var e)?copy(e.Value):default);
    public ValueTask<CheckoutLease<TKey,TItem>> CheckoutAsync(TKey key, CancellationToken ct = default) => CheckoutAsync(key,"unspecified",ct);
    public ValueTask<CheckoutLease<TKey,TItem>> CheckoutAsync(TKey key,string borrowerComponent,CancellationToken ct = default) { if (!entries.TryGetValue(key,out var e)) throw new KeyNotFoundException(); var l = new CheckoutLease<TKey,TItem>(Guid.NewGuid(),key,copy(e.Value),e.Version,borrower:borrowerComponent); leases[l.LeaseId] = l; return ValueTask.FromResult(l); }
    public ValueTask<ReturnResult> ReturnAsync(CheckoutLease<TKey,TItem> lease,TItem updated,CancellationToken ct = default)
    {
        if (!((ICollection<KeyValuePair<Guid,CheckoutLease<TKey,TItem>>>)leases).Remove(new(lease.LeaseId,lease)))
            throw new InvalidOperationException("Lease is not active or is owned by another canonical home.");
        try
        {
            if (keyForItem is not null && !EqualityComparer<TKey>.Default.Equals(keyForItem(updated), lease.Key))
                throw new InvalidOperationException("A returned canonical entity cannot change its key.");

            if (!entries.TryGetValue(lease.Key, out var current) || current.Version != lease.Version)
                return ValueTask.FromResult(new ReturnResult(false, true, current?.Version));

            var version = Guid.NewGuid().ToString("N");
            entries[lease.Key] = new(copy(updated), version);
            return ValueTask.FromResult(new ReturnResult(true, false, version));
        }
        finally
        {
            // Match the persistent provider: failed validation or copying must not
            // leave an editable lease alive after a return attempt.
            lease.Dispose();
        }
    }
    public ValueTask ReleaseWithoutChangesAsync(CheckoutLease<TKey,TItem> lease)
    {
        if(!((ICollection<KeyValuePair<Guid,CheckoutLease<TKey,TItem>>>)leases).Remove(new(lease.LeaseId,lease)))
            throw new InvalidOperationException("Lease is not active or is owned by another canonical home.");
        lease.Dispose();
        return ValueTask.CompletedTask;
    }
}
public sealed class CanonicalConflictException(object? key) : Exception($"Canonical record '{key}' changed after checkout.");

public enum ExceptionSeverity { Info, Warning, Error, Critical }
public sealed record ExceptionRecord(string Code,string Family,string EntityKey,string Message,ExceptionSeverity Severity,double? Actual = null,double? Threshold = null);
public sealed record ExceptionRule(string Code,string Family,string EntityKey,string Metric,double Actual,string Operator,double Threshold,double? Previous = null,ExceptionSeverity Severity = ExceptionSeverity.Warning);
public sealed record MetricObservation(string EntityKey,string Dimension,string Metric,double Value,double? Previous = null,double? Stock = null,double? Orders = null,double? Activity = null,double? ContributionPercent = null,double? ForwardCover = null,int? Rank = null,int? PreviousRank = null,int PeriodsAgo = 0);
public sealed record ExceptionQuery(string Family,string Metric,string Operator,double Threshold,bool ThresholdIsPercent = false,int LookbackPeriods = 1,string RankingMode = "",int TopBottomCount = 10,double? ReferenceValue = null,string ComparisonMode = "Reference");
public sealed record ExceptionAlertRule(string Name,string Family,string MinimumSeverity,bool Enabled = true);
public sealed record ExceptionReportOptions(string? Family = null,string? EntityKey = null,string? Severity = null,string? GroupBy = null,string SortBy = "Severity",bool Descending = true);
public sealed record ExceptionReport(IReadOnlyList<ExceptionRecord> Items,IReadOnlyDictionary<string,int> Groups,IReadOnlyDictionary<string,int> SeverityCounts);
public sealed record ExceptionExportPayload(string Format,string FileName,string Content,string ContentType);
public sealed class ExceptionEngine
{
    public IReadOnlyList<ExceptionRecord> Evaluate(IEnumerable<ExceptionRule> rules) => rules.Where(Triggered).Select(x => new ExceptionRecord(x.Code,x.Family,x.EntityKey,$"{x.Metric} {x.Operator} {x.Threshold}; observed {x.Actual}",x.Severity,x.Actual,x.Threshold)).ToArray();
    private static bool Triggered(ExceptionRule x) => x.Operator switch { ">" => x.Actual > x.Threshold, "<" => x.Actual < x.Threshold, "=" or "==" => x.Actual == x.Threshold, ">=" => x.Actual >= x.Threshold, "<=" => x.Actual <= x.Threshold, "rise" => x.Previous is not null && x.Actual > x.Previous, "fall" => x.Previous is not null && x.Actual < x.Previous, _ => false };

    public IReadOnlyList<ExceptionRecord> EvaluateObservations(IEnumerable<MetricObservation> source, ExceptionQuery query)
    {
        var items=source.Where(x=>x.PeriodsAgo>=0&&x.PeriodsAgo<Math.Max(1,query.LookbackPeriods)).ToArray(); var family=query.Family; var results=new List<ExceptionRecord>();
        if(family.Contains("Rank",StringComparison.OrdinalIgnoreCase)||query.RankingMode is "Top" or "Bottom")
        {
            var ranked=items.Where(x=>x.Metric.Equals(query.Metric,StringComparison.OrdinalIgnoreCase)).OrderBy(x=>query.RankingMode=="Bottom"?x.Value:-x.Value).Take(Math.Max(1,query.TopBottomCount));
            return ranked.Select((x,i)=>new ExceptionRecord(query.RankingMode=="Bottom"?"BWE0002":"BWE0001",family,x.EntityKey,$"{query.RankingMode} {query.TopBottomCount} rank {i+1}: {query.Metric}={x.Value}",ExceptionSeverity.Info,x.Value,query.Threshold)).ToArray();
        }
        foreach(var x in items)
        {
            if(!string.IsNullOrWhiteSpace(query.Metric)&&!x.Metric.Equals(query.Metric,StringComparison.OrdinalIgnoreCase))continue;
            var threshold=query.ThresholdIsPercent?(query.ReferenceValue??0)*query.Threshold/100d:query.Threshold; var actual=x.Value; string code="GLE0001"; var description=$"{query.Metric} {query.Operator} {threshold}"; var isMatch=false; var severity=ExceptionSeverity.Warning;
            if(family.Contains("Stock",StringComparison.OrdinalIgnoreCase)||family.Contains("Activity",StringComparison.OrdinalIgnoreCase))
            {
                if(x.Stock is 0){code="SCE0001";description="zero on-hand stock";isMatch=true;severity=ExceptionSeverity.Critical;}
                else if(x.Orders is 0 && x.Stock is >0){code="SCE0002";description="zero orders despite positive stock";isMatch=true;}
                else if(x.Activity is 0 && x.Stock is >0){code="SCE0003";description="zero activity with positive stock";isMatch=true;}
                else if(x.ForwardCover is double cover && cover < query.Threshold){code="SCE0006";actual=cover;description="forward cover is below threshold";isMatch=true;}
                else if(x.ContributionPercent is double contribution && contribution > query.Threshold){code="SCE0005";actual=contribution;description="contribution percentage exceeds threshold";isMatch=true;}
            }
            else if(family.Contains("Comparison",StringComparison.OrdinalIgnoreCase))
            {
                code="CE0001"; var peers=items.Where(y=>y.Metric.Equals(x.Metric,StringComparison.OrdinalIgnoreCase)).Select(y=>y.Value).Order().ToArray();
                var reference=query.ComparisonMode.ToLowerInvariant() switch {"average"=>peers.Length==0?query.Threshold:peers.Average(),"median"=>peers.Length==0?query.Threshold:peers[peers.Length/2],"best"=>peers.Length==0?query.Threshold:peers.Max(),"worst"=>peers.Length==0?query.Threshold:peers.Min(),_=>query.ReferenceValue??query.Threshold};
                isMatch=Compare(actual,query.Operator,reference);description=$"{query.Metric} {query.Operator} {query.ComparisonMode} reference {reference}";
            }
            var reportedThreshold=threshold;
            if(query.Operator.Equals("rise",StringComparison.OrdinalIgnoreCase)&&x.Rank is int rank&&x.PreviousRank is int oldRank)
            {
                code="GLE0005";actual=oldRank-rank;reportedThreshold=query.Threshold;
                isMatch=actual>=reportedThreshold;description=$"rank rose by {actual} places";
            }
            else if(query.Operator.Equals("fall",StringComparison.OrdinalIgnoreCase)&&x.Rank is int newRank&&x.PreviousRank is int previousRank)
            {
                code="GLE0006";actual=newRank-previousRank;reportedThreshold=query.Threshold;
                isMatch=actual>=reportedThreshold;description=$"rank fell by {actual} places";
            }
            else if(query.Operator.Equals("rise",StringComparison.OrdinalIgnoreCase)&&x.Previous is double previousValue)
            {
                code="GLE0005";actual-=previousValue;
                reportedThreshold=query.ThresholdIsPercent?previousValue*query.Threshold/100d:query.Threshold;
                isMatch=actual>=reportedThreshold;description=$"value rose by {actual}";
            }
            else if(query.Operator.Equals("fall",StringComparison.OrdinalIgnoreCase)&&x.Previous is double previousValueForFall)
            {
                code="GLE0006";actual=previousValueForFall-actual;
                reportedThreshold=query.ThresholdIsPercent?previousValueForFall*query.Threshold/100d:query.Threshold;
                isMatch=actual>=reportedThreshold;description=$"value fell by {actual}";
            }
            else if(!(family.Contains("Comparison",StringComparison.OrdinalIgnoreCase)||family.Contains("Stock",StringComparison.OrdinalIgnoreCase)||family.Contains("Activity",StringComparison.OrdinalIgnoreCase))) isMatch=Compare(actual,query.Operator,threshold);
            if(isMatch)results.Add(new ExceptionRecord(code,family,x.EntityKey,$"{description}; observed {actual} ({query.LookbackPeriods} period(s))",severity,actual,reportedThreshold));
        }
        return results;
    }

    public static string ClassifyTaskFailure(string? title,string? message)
    {
        var text=$"{title} {message}".ToLowerInvariant();
        if(text.Contains("ocr")||text.Contains("ingest")||text.Contains("upload"))return "Ingestion";
        if(text.Contains("parse")||text.Contains("yaml")||text.Contains("json"))return "Parsing";
        if(text.Contains("valid")||text.Contains("required field"))return "Validation";
        if(text.Contains("lease")||text.Contains("checkout"))return "Lease lifecycle";
        if(text.Contains("provider")||text.Contains("google drive")||text.Contains("local folder"))return "Provider";
        if(text.Contains("conflict")||text.Contains("changed in another tab"))return "Conflict";
        if(text.Contains("persist")||text.Contains("save"))return "Persistence";
        if(text.Contains("storage")||text.Contains("permission")||text.Contains("quota"))return "Storage";
        return "Task / Processing";
    }

    public IReadOnlyList<ExceptionRecord> MatchAlerts(IEnumerable<ExceptionRecord> records,IEnumerable<ExceptionAlertRule> alertRules)
    {
        var enabled=alertRules.Where(x=>x.Enabled).ToArray();
        return records.Where(record=>enabled.Any(rule=>(string.IsNullOrWhiteSpace(rule.Family)||rule.Family.Equals(record.Family,StringComparison.OrdinalIgnoreCase))&&Enum.TryParse<ExceptionSeverity>(rule.MinimumSeverity,true,out var minimum)&&record.Severity>=minimum)).ToArray();
    }

    public ExceptionReport BuildReport(IEnumerable<ExceptionRecord> source,ExceptionReportOptions options)
    {
        var filtered=source.Where(x=>(string.IsNullOrWhiteSpace(options.Family)||x.Family==options.Family)&&(string.IsNullOrWhiteSpace(options.EntityKey)||x.EntityKey.Contains(options.EntityKey,StringComparison.OrdinalIgnoreCase))&&(string.IsNullOrWhiteSpace(options.Severity)||x.Severity.ToString().Equals(options.Severity,StringComparison.OrdinalIgnoreCase)));
        var list=(options.SortBy switch{"Entity"=>options.Descending?filtered.OrderByDescending(x=>x.EntityKey,StringComparer.OrdinalIgnoreCase):filtered.OrderBy(x=>x.EntityKey,StringComparer.OrdinalIgnoreCase),"Code"=>options.Descending?filtered.OrderByDescending(x=>x.Code,StringComparer.OrdinalIgnoreCase):filtered.OrderBy(x=>x.Code,StringComparer.OrdinalIgnoreCase),"Family"=>options.Descending?filtered.OrderByDescending(x=>x.Family,StringComparer.OrdinalIgnoreCase):filtered.OrderBy(x=>x.Family,StringComparer.OrdinalIgnoreCase),_=>options.Descending?filtered.OrderByDescending(x=>x.Severity):filtered.OrderBy(x=>x.Severity)}).ToArray();
        var groups=list.GroupBy(x=>options.GroupBy switch{"Family"=>x.Family,"Severity"=>x.Severity.ToString(),"Code"=>x.Code,_=>"All"}).ToDictionary(x=>x.Key,x=>x.Count());
        var severities=list.GroupBy(x=>x.Severity.ToString()).ToDictionary(x=>x.Key,x=>x.Count()); return new(list,groups,severities);
    }
    public ExceptionExportPayload Export(IEnumerable<ExceptionRecord> records,string format)
    {
        var rows=records.ToArray(); var json=System.Text.Json.JsonSerializer.Serialize(rows,new System.Text.Json.JsonSerializerOptions{WriteIndented=true});
        if(format.Equals("json",StringComparison.OrdinalIgnoreCase))return new("json","exceptions.json",json,"application/json");
        if(format.Equals("csv",StringComparison.OrdinalIgnoreCase)){var csv="Code,Family,EntityKey,Message,Severity,Actual,Threshold\n"+string.Join("\n",rows.Select(x=>$"{Csv(x.Code)},{Csv(x.Family)},{Csv(x.EntityKey)},{Csv(x.Message)},{x.Severity},{x.Actual},{x.Threshold}"));return new("csv","exceptions.csv",csv,"text/csv");}
        var text=string.Join(Environment.NewLine,rows.Select(x=>$"{x.Code} [{x.Severity}] {x.EntityKey}: {x.Message}"));return new("text","exceptions.txt",text,"text/plain");
    }
    private static bool Compare(double a,string op,double b)=>op switch{">"=>a>b,"<"=>a<b,"=" or "=="=>a==b,">="=>a>=b,"<="=>a<=b,_=>false};
    private static string Csv(string value)=>$"\"{value.Replace("\"","\"\"")}\"";
}

public sealed record CareerDocument(string Key,string Title,string Category,string Text,string? OriginalFileName,string? FileContentBase64,string? MimeType,DateTimeOffset LastModifiedUtc,string? VersionToken) : ICanonicalEntity<string>
{
    public CareerDocument(string key,string title,string category,string text,string? originalFileName=null,string? fileContentBase64=null,string? mimeType=null)
        :this(key,title,category,text,originalFileName,fileContentBase64,mimeType,DateTimeOffset.UtcNow,null){}
    public string Id=>Key;
    public string ModuleName=>"Career";
    public string EntityFolder=>"Documents";
    // Immutable physical attachment reference; legacy Base64 records remain readable.
    public string? AttachmentPath { get; init; }
    // Parameterless constructor supports serialization libraries that require one.
    public CareerDocument() : this(string.Empty,string.Empty,string.Empty,string.Empty,null,null,null,DateTimeOffset.UtcNow,null) { }
}
public static class CareerDocumentCatalog
{
    public static readonly string[] Categories = ["Resume","Bonafide Certificate","Transfer Certificate (TC)","Marks / Memorandum Certificate","Convocation Certificate","Semester-wise Marksheet Certificate","Experience Document","Offer Letter","Appointment Letter","Appraisal Letter","Awards & Achievements","Relieving Letter","Conduct Certificate","Certification Achievements","Photograph","Aadhaar Card","PAN","Driving Licence","RC Book","Gas Connection","PRAN Account","General Insurance","Car Insurance","Bike Insurance"];
    public static IReadOnlyList<CareerDocument> EmptyData() => Categories.Select((x,i) => new CareerDocument($"career/{i+1:00}",x,x,string.Empty)).ToArray();
}
