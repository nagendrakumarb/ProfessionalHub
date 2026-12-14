using Microsoft.Extensions.Configuration;
using ProfessionalHub.Services;
using Xunit;

namespace ProfessionalHub.Import.Tests;

public sealed class ExamEligibilityServiceTests
{
    private readonly ExamEligibilityService service = new(new ConfigurationBuilder().Build());
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Evaluate_RequiresConfiguredPracticeCountAndPassRate()
    {
        var attempts = new[]
        {
            Attempt("practice-1", "Practice", true, Now.AddHours(-4)),
            Attempt("practice-2", "Practice", false, Now.AddHours(-2))
        };

        var result = service.Evaluate("AZ-900", 2, attempts, Now,
            requiredPracticeAttemptsOverride: 2,
            requiredPassRateOverride: 70,
            cooldownHoursOverride: 0);

        Assert.False(result.IsEligible);
        Assert.Equal(2, result.PracticeAttempts);
        Assert.Equal(50, result.PracticePassRate);
    }

    [Fact]
    public void Evaluate_AllowsCandidateAtExactPracticePassRateThreshold()
    {
        var attempts = new[]
        {
            Attempt("practice-1", "Practice", true, Now.AddHours(-4)),
            Attempt("practice-2", "Practice", true, Now.AddHours(-2)),
            Attempt("practice-3", "Practice", false, Now.AddHours(-1))
        };

        var result = service.Evaluate("AZ-900", 2, attempts, Now,
            requiredPracticeAttemptsOverride: 3,
            requiredPassRateOverride: 66.6666667,
            cooldownHoursOverride: 0);

        Assert.True(result.IsEligible);
        Assert.Equal(3, result.PracticeAttempts);
    }

    [Fact]
    public void Evaluate_OnlyCountsAttemptsForMatchingExamVersion()
    {
        var attempts = new[]
        {
            Attempt("old-1", "Practice", true, Now.AddHours(-4), version: 1),
            Attempt("old-2", "Practice", true, Now.AddHours(-2), version: 1)
        };

        var result = service.Evaluate("AZ-900", 2, attempts, Now,
            requiredPracticeAttemptsOverride: 2,
            requiredPassRateOverride: 0,
            cooldownHoursOverride: 0);

        Assert.False(result.IsEligible);
        Assert.Equal(0, result.PracticeAttempts);
    }

    [Fact]
    public void Evaluate_RequiresPracticeAfterMostRecentFailedRealAttempt()
    {
        var failure = Attempt("exam-1", "Exam", false, Now.AddHours(-3));
        var oldPractice = Attempt("practice-old", "Practice", true, Now.AddHours(-4));
        var newPractice = Attempt("practice-new", "Practice", true, Now.AddHours(-1));

        var result = service.Evaluate("AZ-900", 2, [oldPractice, failure, newPractice], Now,
            requiredPracticeAttemptsOverride: 1,
            requiredPassRateOverride: 100,
            cooldownHoursOverride: 0);

        Assert.True(result.IsEligible);
        Assert.Equal(1, result.PracticeAttempts);
        Assert.Equal(100, result.PracticePassRate);
    }

    [Fact]
    public void Evaluate_EnforcesFailureCooldown()
    {
        var attempts = new[] { Attempt("exam-1", "Exam", false, Now.AddMinutes(-30)) };

        var result = service.Evaluate("AZ-900", 2, attempts, Now,
            requiredPracticeAttemptsOverride: 0,
            requiredPassRateOverride: 0,
            cooldownHoursOverride: 2);

        Assert.False(result.IsEligible);
        Assert.Equal(Now.AddHours(1.5), result.RetryAfterUtc);
    }

    [Fact]
    public void Evaluate_BlocksPassedVersionUnlessRetakeIsEnabled()
    {
        var attempts = new[] { Attempt("exam-1", "Exam", true, Now.AddDays(-1)) };

        var blocked = service.Evaluate("AZ-900", 2, attempts, Now,
            requiredPracticeAttemptsOverride: 0,
            requiredPassRateOverride: 0,
            cooldownHoursOverride: 0);

        var allowed = service.Evaluate("AZ-900", 2, attempts, Now,
            requiredPracticeAttemptsOverride: 0,
            requiredPassRateOverride: 0,
            cooldownHoursOverride: 0,
            allowPassedRetake: true);

        Assert.False(blocked.IsEligible);
        Assert.True(blocked.PassedThisVersion);
        Assert.True(allowed.IsEligible);
    }

    [Fact]
    public void Evaluate_BlocksWhenFailedAttemptLimitIsExceeded()
    {
        var attempts = new[]
        {
            Attempt("exam-1", "Exam", false, Now.AddDays(-3)),
            Attempt("exam-2", "Exam", false, Now.AddDays(-2)),
            Attempt("exam-3", "Exam", false, Now.AddDays(-1))
        };

        var result = service.Evaluate("AZ-900", 2, attempts, Now,
            requiredPracticeAttemptsOverride: 0,
            requiredPassRateOverride: 0,
            cooldownHoursOverride: 0,
            maximumFailedRetakes: 2);

        Assert.False(result.IsEligible);
        Assert.Contains("maximum number", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static StoredAttempt Attempt(
        string id, string mode, bool passed, DateTimeOffset completed, int version = 2) => new()
    {
        Id = id,
        OwnerId = "candidate-1",
        ExamId = "exam-1",
        ExamCode = "AZ-900",
        ExamVersion = version,
        AttemptMode = mode,
        Passed = passed,
        CompletedUtc = completed.ToString("O")
    };
}
