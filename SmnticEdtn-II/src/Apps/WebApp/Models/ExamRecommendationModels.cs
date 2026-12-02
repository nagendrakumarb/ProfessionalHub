namespace ProfessionalHub.Models;

public sealed class ExamSkillCatalog
{
    public List<ExamSkillEntry> Exams { get; set; } = [];
}

public sealed class ExamSkillEntry
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public List<string> Skills { get; set; } = [];
    public List<string> CertificationAliases { get; set; } = [];
}

public sealed record ExamRecommendation(
    string ExamCode,
    string ExamTitle,
    IReadOnlyList<string> MatchedSkills,
    bool IsAlreadyEarned);
