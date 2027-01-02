using OpenExamSuite.Shared;

namespace OpenExamSuite.Creator.Engine.Services;

/// <summary>Calculates and validates the exam blueprint stored in the canonical OEF file.</summary>
public sealed class ExamBlueprintService
{
    public const string QuestionCountMode = "QuestionCount";
    public const string WeightMode = "Weight";

    public IReadOnlyList<SectionBlueprintAllocation> GetAllocations(Exam exam)
    {
        ArgumentNullException.ThrowIfNull(exam);
        var sections = exam.Sections;
        if (string.Equals(exam.Properties.BlueprintAllocationMode, WeightMode, StringComparison.OrdinalIgnoreCase))
            return AllocateByWeight(sections, exam.Properties.BlueprintQuestionCount);

        var hasSectionTargets = sections.Any(section => section.BlueprintQuestionCount > 0);
        return sections.Select(section =>
        {
            var available = section.Questions.Count(question => question.IsActive
                && string.Equals(question.Pool, QuestionBankService.RealExamPool, StringComparison.OrdinalIgnoreCase));
            var target = hasSectionTargets ? Math.Max(0, section.BlueprintQuestionCount) : available;
            return new SectionBlueprintAllocation(section.Id, section.Title, target, available);
        }).ToArray();
    }

    public IReadOnlyList<QuestionBankIssue> Validate(Exam exam)
    {
        ArgumentNullException.ThrowIfNull(exam);
        var issues = new List<QuestionBankIssue>();
        var sections = exam.Sections;
        var mode = exam.Properties.BlueprintAllocationMode ?? QuestionCountMode;

        if (string.Equals(mode, QuestionCountMode, StringComparison.OrdinalIgnoreCase))
        {
            if (sections.Any(section => section.BlueprintQuestionCount < 0))
                issues.Add(new QuestionBankIssue(string.Empty, "InvalidBlueprintCount", "Section blueprint question counts cannot be negative."));

            foreach (var allocation in GetAllocations(exam))
            {
                if (allocation.TargetQuestionCount > allocation.AvailableRealExamQuestions)
                    issues.Add(new QuestionBankIssue(allocation.SectionId, "InsufficientSectionQuestions",
                        $"Section '{allocation.SectionTitle}' requires {allocation.TargetQuestionCount} real-exam questions but has only {allocation.AvailableRealExamQuestions} active."));
            }
        }
        else if (string.Equals(mode, WeightMode, StringComparison.OrdinalIgnoreCase))
        {
            var totalWeight = sections.Sum(section => section.BlueprintWeightPercent);
            if (exam.Properties.BlueprintQuestionCount <= 0)
                issues.Add(new QuestionBankIssue(string.Empty, "MissingBlueprintTotal", "Set the total number of questions for a weighted blueprint."));
            if (sections.Any(section => !double.IsFinite(section.BlueprintWeightPercent)
                || section.BlueprintWeightPercent < 0 || section.BlueprintWeightPercent > 100))
                issues.Add(new QuestionBankIssue(string.Empty, "InvalidBlueprintWeight", "Section blueprint weights must be finite values between 0% and 100%."));
            if (!double.IsFinite(totalWeight) || Math.Abs(totalWeight - 100d) > 0.01d)
                issues.Add(new QuestionBankIssue(string.Empty, "InvalidBlueprintWeightTotal", $"Section weights must total 100%. Current total: {totalWeight:0.##}%."));

            foreach (var allocation in GetAllocations(exam))
            {
                if (allocation.TargetQuestionCount > allocation.AvailableRealExamQuestions)
                    issues.Add(new QuestionBankIssue(allocation.SectionId, "InsufficientSectionQuestions",
                        $"Section '{allocation.SectionTitle}' is allocated {allocation.TargetQuestionCount} real-exam questions but has only {allocation.AvailableRealExamQuestions} active."));
            }
        }
        else
        {
            issues.Add(new QuestionBankIssue(string.Empty, "InvalidBlueprintMode", "Choose question counts or weighted allocation for the exam blueprint."));
        }

        var sectionAllocations = GetAllocations(exam);
        foreach (var section in sections)
        {
            var difficultyWeights = new[]
            {
                section.FoundationalDifficultyPercent,
                section.IntermediateDifficultyPercent,
                section.AdvancedDifficultyPercent
            };
            var hasDifficultyMix = difficultyWeights.Any(weight => !double.IsFinite(weight) || Math.Abs(weight) > 0.0001);
            if (!hasDifficultyMix)
                continue;

            if (difficultyWeights.Any(weight => !double.IsFinite(weight) || weight < 0 || weight > 100))
            {
                issues.Add(new QuestionBankIssue(section.Id, "InvalidDifficultyWeight", $"Section '{section.Title}' difficulty percentages must be finite values between 0% and 100%."));
                continue;
            }

            var difficultyTotal = difficultyWeights.Sum();
            if (Math.Abs(difficultyTotal - 100d) > 0.01d)
            {
                issues.Add(new QuestionBankIssue(section.Id, "InvalidDifficultyWeightTotal", $"Section '{section.Title}' difficulty percentages must total 100%. Current total: {difficultyTotal:0.##}%."));
                continue;
            }

            var target = sectionAllocations.FirstOrDefault(allocation => allocation.SectionId == section.Id)?.TargetQuestionCount ?? 0;
            var difficultyTargets = AllocateDifficultyCounts(target, difficultyWeights);
            var difficulties = new[] { "Foundational", "Intermediate", "Advanced" };
            for (var i = 0; i < difficulties.Length; i++)
            {
                var available = section.Questions.Count(question => question.IsActive
                    && string.Equals(question.Pool, QuestionBankService.RealExamPool, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(question.Difficulty, difficulties[i], StringComparison.OrdinalIgnoreCase));
                if (difficultyTargets[i] > available)
                    issues.Add(new QuestionBankIssue(section.Id, "InsufficientDifficultyQuestions",
                        $"Section '{section.Title}' requires {difficultyTargets[i]} {difficulties[i].ToLowerInvariant()} real-exam questions but has only {available} active."));
            }
        }

        return issues;
    }

    private static int[] AllocateDifficultyCounts(int total, IReadOnlyList<double> weights)
    {
        var exact = weights.Select(weight => total * weight / 100d).ToArray();
        var counts = exact.Select(value => (int)Math.Floor(value)).ToArray();
        var remaining = Math.Max(0, total - counts.Sum());
        foreach (var index in Enumerable.Range(0, exact.Length)
            .OrderByDescending(index => exact[index] - Math.Floor(exact[index]))
            .ThenBy(index => index)
            .Take(remaining))
            counts[index]++;
        return counts;
    }

    private static IReadOnlyList<SectionBlueprintAllocation> AllocateByWeight(
        IReadOnlyList<Section> sections, int totalQuestions)
    {
        if (sections.Count == 0 || totalQuestions <= 0)
            return sections.Select(section => new SectionBlueprintAllocation(section.Id, section.Title, 0,
                section.Questions.Count(question => question.IsActive
                    && string.Equals(question.Pool, QuestionBankService.RealExamPool, StringComparison.OrdinalIgnoreCase)))).ToArray();

        var raw = sections.Select((section, index) => new
        {
            Section = section,
            Index = index,
            Exact = totalQuestions * (double.IsFinite(section.BlueprintWeightPercent)
                ? Math.Clamp(section.BlueprintWeightPercent, 0, 100) : 0) / 100d
        }).ToArray();
        var allocations = raw.Select(item => (int)Math.Floor(item.Exact)).ToArray();
        var remaining = Math.Max(0, totalQuestions - allocations.Sum());
        foreach (var item in raw.OrderByDescending(item => item.Exact - Math.Floor(item.Exact)).ThenBy(item => item.Index).Take(remaining))
            allocations[item.Index]++;

        return raw.Select((item, index) => new SectionBlueprintAllocation(
            item.Section.Id, item.Section.Title, allocations[index],
            item.Section.Questions.Count(question => question.IsActive
                && string.Equals(question.Pool, QuestionBankService.RealExamPool, StringComparison.OrdinalIgnoreCase))))
            .ToArray();
    }
}

public sealed record SectionBlueprintAllocation(
    string SectionId,
    string SectionTitle,
    int TargetQuestionCount,
    int AvailableRealExamQuestions);
