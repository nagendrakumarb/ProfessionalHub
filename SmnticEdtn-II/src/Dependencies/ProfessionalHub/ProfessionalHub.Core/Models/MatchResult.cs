using System.Globalization;
using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Models;

public sealed record MatchResult(double Score, IReadOnlyList<string> MatchedTerms, IReadOnlyList<string> MissingTerms, string Summary);

public sealed record AnalysisRecord(DateTimeOffset CreatedAt, double Score, IReadOnlyList<string> MatchedTerms, IReadOnlyList<string> MissingTerms) : ICanonicalEntity<string>
{
    public string Id => CreatedAt.ToString("O", CultureInfo.InvariantCulture);
    public string ModuleName => "Career";
    public string EntityFolder => "ResumeAnalysis";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }
}
