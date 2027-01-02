using System.Globalization;

namespace ProfessionalHub.Models;

public sealed record MatchResult(double Score, IReadOnlyList<string> MatchedTerms, IReadOnlyList<string> MissingTerms, string Summary);

public sealed record AnalysisRecord(DateTimeOffset CreatedAt, double Score, IReadOnlyList<string> MatchedTerms, IReadOnlyList<string> MissingTerms)
{
    public string Id => CreatedAt.ToString("O", CultureInfo.InvariantCulture);
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
}
