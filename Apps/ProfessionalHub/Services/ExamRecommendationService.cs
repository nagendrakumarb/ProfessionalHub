using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.Configuration;
using ProfessionalHub.Models;

namespace ProfessionalHub.Services;

/// <summary>Maps resume/job skill terms to administrator-curated exam competencies.</summary>
public sealed class ExamRecommendationService(HttpClient http)
{
    public async Task<IReadOnlyList<ExamRecommendation>> RecommendAsync(
        IEnumerable<string> resumeSkills,
        IEnumerable<string> jobGapSkills,
        string resumeText,
        IEnumerable<StoredCertificate> certificates,
        IEnumerable<string>? previouslyAttemptedExamCodes = null,
        CancellationToken cancellationToken = default)
    {
        var catalog = await http.GetFromJsonAsync<ExamSkillCatalog>(
            "data/exam-skill-map.json", cancellationToken) ?? new ExamSkillCatalog();

        var candidateTerms = resumeSkills.Concat(jobGapSkills)
            .Where(term => !string.IsNullOrWhiteSpace(term))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var earnedCodes = certificates.Select(c => c.ExamCode)
            .Concat(previouslyAttemptedExamCodes ?? [])
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return catalog.Exams.Select(exam =>
            {
                var matched = candidateTerms.Where(term =>
                    exam.Skills.Any(skill => ContainsTerm(term, skill) || ContainsTerm(skill, term)))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                var listed = exam.CertificationAliases.Any(alias => IsCertificationListed(resumeText, alias));
                var earned = earnedCodes.Contains(exam.Code) || listed;
                return (exam, matched, earned);
            })
            .Where(item => item.matched.Length > 0 && !item.earned)
            .OrderByDescending(item => item.matched.Length)
            .Select(item => new ExamRecommendation(
                item.exam.Code,
                item.exam.Title,
                item.matched,
                item.earned))
            .ToArray();
    }

    private static bool IsCertificationListed(string resumeText, string alias)
    {
        if (string.IsNullOrWhiteSpace(resumeText) || string.IsNullOrWhiteSpace(alias)) return false;
        var lines = resumeText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var inCertificationSection = false;
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (Regex.IsMatch(trimmed, @"^(certifications?|licenses?)\s*:?(\s|$)", RegexOptions.IgnoreCase))
            {
                inCertificationSection = true;
                continue;
            }
            if (inCertificationSection && Regex.IsMatch(trimmed, @"^[A-Z][A-Za-z /&-]{2,35}:?$"))
                inCertificationSection = false;
            if (inCertificationSection && ContainsTerm(trimmed, alias)) return true;
        }
        return false;
    }

    private static bool ContainsTerm(string text, string term) =>
        Regex.IsMatch(text, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(term.Trim())}(?![\p{{L}}\p{{N}}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}

public sealed record ExamEligibilityResult(
    bool IsEligible,
    string Message,
    int PracticeAttempts,
    double PracticePassRate,
    DateTimeOffset? RetryAfterUtc,
    bool PassedThisVersion);

public sealed class ExamEligibilityService(IConfiguration configuration)
{
    public ExamEligibilityResult Evaluate(
        string examCode,
        int version,
        IReadOnlyCollection<StoredAttempt> attempts,
        DateTimeOffset now,
        int? requiredPracticeAttemptsOverride = null,
        double? requiredPassRateOverride = null,
        int? cooldownHoursOverride = null,
        bool allowPassedRetake = false,
        int maximumFailedRetakes = 2)
    {
        var requiredPracticeAttempts = Math.Max(0, requiredPracticeAttemptsOverride ?? configuration.GetValue("ExamEligibility:RequiredPracticeAttempts", 2));
        var requiredPassRate = Math.Clamp(requiredPassRateOverride ?? configuration.GetValue("ExamEligibility:MinimumPracticePassRatePercent", 70d), 0, 100);
        var cooldownHours = Math.Max(0, cooldownHoursOverride ?? configuration.GetValue("ExamEligibility:FailureCooldownHours", 24));

        var matching = attempts.Where(attempt =>
            string.Equals(attempt.ExamCode, examCode, StringComparison.OrdinalIgnoreCase) &&
            attempt.ExamVersion == version &&
            attempt.AttemptMode is "Practice" or "Exam")
            .OrderBy(attempt => ParseDate(attempt.CompletedUtc))
            .ToArray();

        var passed = matching.Any(attempt => attempt.AttemptMode == "Exam" && attempt.Passed);
        if (passed && !allowPassedRetake)
            return new(false, "You have already passed this exam version. A newer published version is required for another real attempt.", 0, 0, null, true);

        var failedAttempts = matching.Count(attempt => attempt.AttemptMode == "Exam" && !attempt.Passed);
        if (failedAttempts > Math.Max(0, maximumFailedRetakes))
            return new(false, "You have reached the maximum number of failed-exam retakes allowed for this exam version.", 0, 0, null, false);
        var lastFailure = matching.LastOrDefault(attempt => attempt.AttemptMode == "Exam" && !attempt.Passed);
        DateTimeOffset? retryAfter = lastFailure is null
            ? null
            : ParseDate(lastFailure.CompletedUtc).AddHours(cooldownHours);

        var practiceAttempts = matching.Where(attempt => attempt.AttemptMode == "Practice" &&
            (lastFailure is null || ParseDate(attempt.CompletedUtc) > ParseDate(lastFailure.CompletedUtc))).ToArray();
        var passRate = practiceAttempts.Length == 0 ? 0 : practiceAttempts.Count(attempt => attempt.Passed) * 100d / practiceAttempts.Length;

        if (retryAfter is { } retry && retry > now)
            return new(false, $"You can retry this exam after {retry.ToLocalTime():g}. Practice results after your last attempt will be required.", practiceAttempts.Length, passRate, retry, false);
        if (practiceAttempts.Length < requiredPracticeAttempts)
            return new(false, $"Complete {requiredPracticeAttempts - practiceAttempts.Length} more practice attempt(s) for version {version} before taking the real exam.", practiceAttempts.Length, passRate, retryAfter, false);
        if (passRate < requiredPassRate)
            return new(false, $"Your practice pass rate is {passRate:0.#}%. At least {requiredPassRate:0.#}% is required before the real exam.", practiceAttempts.Length, passRate, retryAfter, false);

        return new(true, "Practice requirement met. You may start the real exam.", practiceAttempts.Length, passRate, retryAfter, false);
    }

    private static DateTimeOffset ParseDate(string value) =>
        DateTimeOffset.TryParse(value, out var parsed) ? parsed : DateTimeOffset.MinValue;
}
