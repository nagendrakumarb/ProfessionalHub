using OpenExamSuite.Shared.Enums;
using OpenExamSuite.Shared.Utilities;
using OpenExamSuite.Storage.Enums;
using OpenExamSuite.Storage.Interfaces;

namespace OpenExamSuite.Creator.Services;

/// <summary>
/// Checks the Creator exam library against provider IDs stored in each canonical exam file.
/// OEF remains the source of truth; this service does not maintain a parallel dependency index.
/// </summary>
public sealed class ProviderDependencyService(IExamLibraryService library, Reader reader)
{
    public ProviderDependencyReport Inspect(string providerId)
    {
        if (string.IsNullOrWhiteSpace(providerId))
            return new ProviderDependencyReport([], [], false);

        var dependents = new List<string>();
        var unreadable = new List<string>();

        foreach (var catalog in new[] { ExamCatalog.Creator, ExamCatalog.Simulator })
        foreach (var entry in library.GetExams(catalog))
        {
            if (string.IsNullOrWhiteSpace(entry.FilePath))
                continue;

            try
            {
                if (!File.Exists(entry.FilePath))
                {
                    unreadable.Add(entry.Name);
                    continue;
                }

                var extension = Path.GetExtension(entry.FilePath);
                var result = extension.Equals(".json", StringComparison.OrdinalIgnoreCase)
                    ? reader.FromJsonFile(entry.FilePath)
                    : extension.Equals(".xml", StringComparison.OrdinalIgnoreCase)
                        ? reader.FromXmlFile(entry.FilePath)
                        : reader.FromOefFile(entry.FilePath);

                if (!result.Success || result.Exam is null)
                {
                    unreadable.Add(entry.Name);
                    continue;
                }

                if (string.Equals(result.Exam.Properties.ProviderId, providerId, StringComparison.Ordinal))
                    dependents.Add(string.IsNullOrWhiteSpace(result.Exam.Properties.Title) ? entry.Name : result.Exam.Properties.Title);
            }
            catch
            {
                unreadable.Add(entry.Name);
            }
        }

        return new ProviderDependencyReport(
            dependents.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList(),
            unreadable.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList(),
            true);
    }
}

public sealed record ProviderDependencyReport(
    IReadOnlyList<string> DependentExams,
    IReadOnlyList<string> UnreadableExams,
    bool ScanCompleted)
{
    public bool HasDependencies => DependentExams.Count > 0;
    public bool CanSafelyChangeProvider => ScanCompleted && UnreadableExams.Count == 0 && !HasDependencies;
}
