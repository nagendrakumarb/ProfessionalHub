using System.Text.RegularExpressions;

namespace ProfessionalHub.Services;

/// <summary>
/// Browser-side privacy guard. It helps a signed-in user avoid analyzing another
/// person's resume, but it is not identity proof because the application is client-side.
/// </summary>
public sealed class ResumeOwnershipValidator
{
    private static readonly HashSet<string> Titles = new(StringComparer.OrdinalIgnoreCase)
        { "mr", "mrs", "ms", "miss", "dr", "prof" };
    private static readonly HashSet<string> Suffixes = new(StringComparer.OrdinalIgnoreCase)
        { "jr", "sr", "ii", "iii", "iv", "phd", "md" };

    public string? ExtractCandidateName(string resumeText)
    {
        if (string.IsNullOrWhiteSpace(resumeText)) return null;

        foreach (var line in resumeText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                     .Select(line => line.Trim())
                     .Take(12))
        {
            if (line.Length is < 3 or > 80 || line.Contains('@') ||
                Regex.IsMatch(line, @"https?://|www\.|\d{3,}", RegexOptions.IgnoreCase))
                continue;

            var tokens = NormalizeTokens(line);
            if (tokens.Count is >= 2 and <= 5 && tokens.All(token => token.All(char.IsLetter) || token.EndsWith('.', StringComparison.Ordinal)))
                return string.Join(' ', tokens);
        }

        return null;
    }

    public bool NamesMatch(string? profileName, string? resumeName)
    {
        var profile = NormalizeTokens(profileName ?? "");
        var resume = NormalizeTokens(resumeName ?? "");
        if (profile.Count < 2 || resume.Count < 2) return false;
        if (!string.Equals(profile[0], resume[0], StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(profile[^1], resume[^1], StringComparison.OrdinalIgnoreCase)) return false;

        var profileMiddle = profile.Skip(1).SkipLast(1).ToArray();
        var resumeMiddle = resume.Skip(1).SkipLast(1).ToArray();
        // Middle names are useful corroboration when present in both sources, but
        // resumes commonly omit them. First and last names remain the required key.
        if (profileMiddle.Length == 0 || resumeMiddle.Length == 0) return true;

        for (var i = 0; i < Math.Min(profileMiddle.Length, resumeMiddle.Length); i++)
        {
            var left = profileMiddle[i].TrimEnd('.');
            var right = resumeMiddle[i].TrimEnd('.');
            if (string.Equals(left, right, StringComparison.OrdinalIgnoreCase)) continue;
            if (left.Length == 1 && right.StartsWith(left, StringComparison.OrdinalIgnoreCase)) continue;
            if (right.Length == 1 && left.StartsWith(right, StringComparison.OrdinalIgnoreCase)) continue;
            return false;
        }

        return true;
    }

    private static List<string> NormalizeTokens(string value)
    {
        var tokens = Regex.Matches(value, @"[\p{L}]+(?:['-][\p{L}]+)?\.?")
            .Select(match => match.Value.TrimEnd('.'))
            .Where(token => token.Length > 0)
            .ToList();

        while (tokens.Count > 0 && Titles.Contains(tokens[0])) tokens.RemoveAt(0);
        while (tokens.Count > 0 && Suffixes.Contains(tokens[^1])) tokens.RemoveAt(tokens.Count - 1);
        return tokens;
    }
}
