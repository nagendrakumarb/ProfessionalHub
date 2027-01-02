using System.Collections.ObjectModel;

namespace ProfessionalHub.Services;

/// <summary>
/// The authoritative mapping between a module collection and its feature
/// switch. CRUD operations resolve the same module-owned collection definition.
/// </summary>
public static class ModuleCollectionRegistry
{
    private static readonly IReadOnlyDictionary<(string Module, string Entity), string> FeatureFiles =
        new ReadOnlyDictionary<(string Module, string Entity), string>(
            new Dictionary<(string Module, string Entity), string>
            {
                [("Settings", "FeatureConfiguration")] = "storage-config.yaml",
                [("Settings", "AIConnections")] = "agent-settings.yaml",
                [("Settings", "Preferences")] = "user-preferences.yaml",
                [("Activity", "Events")] = "site-activity.yaml",
                [("Career", "Profile")] = "candidate-profile.yaml",
                [("Career", "Documents")] = "career-documents.yaml",
                [("Vault", "Media")] = "vault-media.yaml",
                [("TaskCenter", "Tasks")] = "background-tasks.yaml",
                [("Reminders", "Missed")] = "missed-reminder-history.yaml",
                [("Settings", "StorageProvider")] = "storage-provider.yaml",
                [("Settings", "JobProviders")] = "provider-configuration.yaml",
                [("Career", "JobSearchSettings")] = "job-search-settings.yaml",
                [("Career", "JobCacheSettings")] = "job-cache-settings.yaml",
                [("Career", "JobSearchCache")] = "job-search-cache.yaml",
                [("Career", "ResumePreferences")] = "resume-preferences.yaml",
                [("Communications", "PublishingConfiguration")] = "publishing-configuration.yaml",
                [("Settings", "Weather")] = "weather-preferences.yaml",
                [("Settings", "BrowserPreferences")] = "browser-preferences.yaml",
                [("Notifications", "Deduplication")] = "notification-deduplication.yaml",
                [("Import", "Templates")] = "spreadsheet-import-templates.yaml",
                [("Import", "Mappers")] = "spreadsheet-template-mappers.yaml",
                [("Communications", "Settings")] = "communication-settings.yaml",
                [("Reminders", "Sticky")] = "sticky-reminders.yaml",
                [("Directory", "People")] = "people-directory.yaml",
                [("Stock", "Items")] = "household-stock.yaml",
                [("Vault", "Audit")] = "vault-audit.yaml",
                [("Vault", "Entries")] = "personal-vault.yaml",
                [("Vault", "ReminderState")] = "vault-reminder-state.yaml",
                [("Health", "Prescriptions")] = "prescriptions.yaml",
                [("Notes", "Captures")] = "quick-capture.yaml",
                [("Finance", "Configuration")] = "financial-year.yaml",
                [("Finance", "Transactions")] = "finance-records.yaml",
                [("Health", "MedicalRecords")] = "medical-records.yaml",
                [("Finance", "Contributors")] = "finance-contributors.yaml",
                [("Finance", "Settlements")] = "payment-settlements.yaml",
                [("Health", "FamilyMembers")] = "medical-family-members.yaml",
                [("Exams", "Library")] = "exam-library.yaml",
                [("Exams", "Attempts")] = "exam-attempts.yaml",
                [("Exams", "Certificates")] = "exam-certificates.yaml",
                [("Exams", "Scheduled")] = "scheduled-exams.yaml",
                [("Career", "ResumeAnalysis")] = "resume-analysis.yaml",
                [("Career", "Applications")] = "applied-jobs.yaml"
            });

    public static string GetRequiredFeatureFile(string module, string entity)
    {
        if (FeatureFiles.TryGetValue((module, entity), out var file))
            return file;
        throw new ArgumentException($"Unknown module collection '{module}/{entity}'.");
    }

    public static IReadOnlyDictionary<(string Module, string Entity), string> All => FeatureFiles;
}
