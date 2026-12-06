using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using OmniFlow.MAF.Agents;
using OmniFlow.MAF.Agents.Extensions;
using OmniFlow.MAF.Agents.Razor.Extensions;
using ProfessionalHub;
using ProfessionalHub.Services;
using ProfessionalHub.CanonicalInfrastructure.Yaml;
using Radzen;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddRadzenComponents();


builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddAuthorizationCore();
builder.Services.AddScoped<BrowserAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<BrowserAuthenticationStateProvider>());
builder.Services.AddScoped<BrowserExamStore>();
builder.Services.AddScoped<GlobalProgressService>();
builder.Services.AddScoped<GlobalToastService>();
builder.Services.AddScoped<SessionYamlStore>();
builder.Services.AddScoped<CanonicalCollectionStore>();
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,StickyReminderSchedule>>(sp=>new CanonicalShelfHome<StickyReminderSchedule>(sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalStorageProvider>(),sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalYamlSerializer>(),sp.GetRequiredService<SessionYamlStore>(),"Reminders","Sticky","sticky-reminders.yaml",x=>x.Id));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,StickyReminderSchedule>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,StickyReminderSchedule>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,StickyReminderSchedule> ?? throw new InvalidOperationException("Canonical shelf home is not deletable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,StickyReminderSchedule>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,StickyReminderSchedule>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,StickyReminderSchedule> ?? throw new InvalidOperationException("Canonical shelf home is not creatable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<StickyReminderSchedule>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,StickyReminderSchedule>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<StickyReminderSchedule> ?? throw new InvalidOperationException("Canonical shelf home does not expose a catalog."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,DirectoryPerson>>(sp=>new CanonicalShelfHome<DirectoryPerson>(sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalStorageProvider>(),sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalYamlSerializer>(),sp.GetRequiredService<SessionYamlStore>(),"Directory","People","people-directory.yaml",x=>x.Id));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,DirectoryPerson>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,DirectoryPerson>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,DirectoryPerson> ?? throw new InvalidOperationException("Canonical shelf home is not deletable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,DirectoryPerson>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,DirectoryPerson>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,DirectoryPerson> ?? throw new InvalidOperationException("Canonical shelf home is not creatable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<DirectoryPerson>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,DirectoryPerson>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<DirectoryPerson> ?? throw new InvalidOperationException("Canonical shelf home does not expose a catalog."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,HouseholdStockItem>>(sp=>new CanonicalShelfHome<HouseholdStockItem>(sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalStorageProvider>(),sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalYamlSerializer>(),sp.GetRequiredService<SessionYamlStore>(),"Stock","Items","household-stock.yaml",x=>x.Id));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,HouseholdStockItem>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,HouseholdStockItem>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,HouseholdStockItem> ?? throw new InvalidOperationException("Canonical shelf home is not deletable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,HouseholdStockItem>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,HouseholdStockItem>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,HouseholdStockItem> ?? throw new InvalidOperationException("Canonical shelf home is not creatable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<HouseholdStockItem>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,HouseholdStockItem>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<HouseholdStockItem> ?? throw new InvalidOperationException("Canonical shelf home does not expose a catalog."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,VaultRecord>>(sp=>new CanonicalShelfHome<VaultRecord>(sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalStorageProvider>(),sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalYamlSerializer>(),sp.GetRequiredService<SessionYamlStore>(),"Vault","Entries","personal-vault.yaml",x=>x.Id));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,VaultRecord>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,VaultRecord>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,VaultRecord> ?? throw new InvalidOperationException("Canonical shelf home is not deletable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,VaultRecord>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,VaultRecord>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,VaultRecord> ?? throw new InvalidOperationException("Canonical shelf home is not creatable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<VaultRecord>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,VaultRecord>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<VaultRecord> ?? throw new InvalidOperationException("Canonical shelf home does not expose a catalog."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,VaultReminderState>>(sp=>new CanonicalShelfHome<VaultReminderState>(sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalStorageProvider>(),sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalYamlSerializer>(),sp.GetRequiredService<SessionYamlStore>(),"Vault","ReminderState","vault-reminder-state.yaml",x=>x.Key));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,VaultReminderState>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,VaultReminderState>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,VaultReminderState> ?? throw new InvalidOperationException("Canonical shelf home is not deletable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,VaultReminderState>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,VaultReminderState>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,VaultReminderState> ?? throw new InvalidOperationException("Canonical shelf home is not creatable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<VaultReminderState>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,VaultReminderState>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<VaultReminderState> ?? throw new InvalidOperationException("Canonical shelf home does not expose a catalog."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,PrescriptionMedication>>(sp=>new CanonicalShelfHome<PrescriptionMedication>(sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalStorageProvider>(),sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalYamlSerializer>(),sp.GetRequiredService<SessionYamlStore>(),"Health","Prescriptions","prescriptions.yaml",x=>x.Id));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,PrescriptionMedication>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,PrescriptionMedication>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,PrescriptionMedication> ?? throw new InvalidOperationException("Canonical shelf home is not deletable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,PrescriptionMedication>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,PrescriptionMedication>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,PrescriptionMedication> ?? throw new InvalidOperationException("Canonical shelf home is not creatable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<PrescriptionMedication>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,PrescriptionMedication>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<PrescriptionMedication> ?? throw new InvalidOperationException("Canonical shelf home does not expose a catalog."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,QuickCaptureItem>>(sp=>new CanonicalShelfHome<QuickCaptureItem>(sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalStorageProvider>(),sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalYamlSerializer>(),sp.GetRequiredService<SessionYamlStore>(),"Notes","Captures","quick-capture.yaml",x=>x.Id));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,FinanceRecord>>(sp=>new CanonicalShelfHome<FinanceRecord>(sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalStorageProvider>(),sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalYamlSerializer>(),sp.GetRequiredService<SessionYamlStore>(),"Finance","Transactions","finance-records.yaml",x=>x.Id));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,FinanceRecord>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,FinanceRecord>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,FinanceRecord> ?? throw new InvalidOperationException("Canonical shelf home is not deletable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,FinanceRecord>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,FinanceRecord>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,FinanceRecord> ?? throw new InvalidOperationException("Canonical shelf home is not creatable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<FinanceRecord>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,FinanceRecord>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<FinanceRecord> ?? throw new InvalidOperationException("Canonical shelf home does not expose a catalog."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,MedicalRecord>>(sp=>new CanonicalShelfHome<MedicalRecord>(sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalStorageProvider>(),sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalYamlSerializer>(),sp.GetRequiredService<SessionYamlStore>(),"Health","MedicalRecords","medical-records.yaml",x=>x.Id));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,MedicalRecord>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,MedicalRecord>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,MedicalRecord> ?? throw new InvalidOperationException("Canonical shelf home is not deletable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,MedicalRecord>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,MedicalRecord>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,MedicalRecord> ?? throw new InvalidOperationException("Canonical shelf home is not creatable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<MedicalRecord>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,MedicalRecord>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<MedicalRecord> ?? throw new InvalidOperationException("Canonical shelf home does not expose a catalog."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,FinanceContributor>>(sp=>new CanonicalShelfHome<FinanceContributor>(sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalStorageProvider>(),sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalYamlSerializer>(),sp.GetRequiredService<SessionYamlStore>(),"Finance","Contributors","finance-contributors.yaml",x=>x.Id));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,FinanceContributor>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,FinanceContributor>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,FinanceContributor> ?? throw new InvalidOperationException("Canonical shelf home is not deletable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,FinanceContributor>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,FinanceContributor>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,FinanceContributor> ?? throw new InvalidOperationException("Canonical shelf home is not creatable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<FinanceContributor>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,FinanceContributor>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<FinanceContributor> ?? throw new InvalidOperationException("Canonical shelf home does not expose a catalog."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,PaymentSettlement>>(sp=>new CanonicalShelfHome<PaymentSettlement>(sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalStorageProvider>(),sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalYamlSerializer>(),sp.GetRequiredService<SessionYamlStore>(),"Finance","Settlements","payment-settlements.yaml",x=>x.Id));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,PaymentSettlement>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,PaymentSettlement>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,PaymentSettlement> ?? throw new InvalidOperationException("Canonical shelf home is not deletable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,PaymentSettlement>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,PaymentSettlement>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,PaymentSettlement> ?? throw new InvalidOperationException("Canonical shelf home is not creatable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<PaymentSettlement>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,PaymentSettlement>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<PaymentSettlement> ?? throw new InvalidOperationException("Canonical shelf home does not expose a catalog."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,MedicalFamilyMember>>(sp=>new CanonicalShelfHome<MedicalFamilyMember>(sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalStorageProvider>(),sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalYamlSerializer>(),sp.GetRequiredService<SessionYamlStore>(),"Health","FamilyMembers","medical-family-members.yaml",x=>x.Id));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,MedicalFamilyMember>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,MedicalFamilyMember>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,MedicalFamilyMember> ?? throw new InvalidOperationException("Canonical shelf home is not deletable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,MedicalFamilyMember>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,MedicalFamilyMember>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,MedicalFamilyMember> ?? throw new InvalidOperationException("Canonical shelf home is not creatable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<MedicalFamilyMember>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,MedicalFamilyMember>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<MedicalFamilyMember> ?? throw new InvalidOperationException("Canonical shelf home does not expose a catalog."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,QuickCaptureItem>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,QuickCaptureItem>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalDeletableHome<string,QuickCaptureItem> ?? throw new InvalidOperationException("Canonical shelf home is not deletable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,QuickCaptureItem>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,QuickCaptureItem>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalCreatableHome<string,QuickCaptureItem> ?? throw new InvalidOperationException("Canonical shelf home is not creatable."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<QuickCaptureItem>>(sp=>sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,QuickCaptureItem>>() as ProfessionalHub.CanonicalWorkspace.ICanonicalShelfCatalog<QuickCaptureItem> ?? throw new InvalidOperationException("Canonical shelf home does not expose a catalog."));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.IngestionService>();
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ExceptionEngine>();
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalStorageProvider, BrowserCanonicalStorageProvider>();
builder.Services.AddSingleton<ProfessionalHub.CanonicalWorkspace.ICanonicalYamlSerializer, YamlDotNetCanonicalSerializer>();
builder.Services.AddScoped<CareerDocumentHome>();
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.ICanonicalHome<string,ProfessionalHub.CanonicalWorkspace.CareerDocument>>(sp=>sp.GetRequiredService<CareerDocumentHome>());
builder.Services.AddScoped<ICareerDocumentCatalog>(sp=>sp.GetRequiredService<CareerDocumentHome>());
foreach(var extension in new[]{".pdf",".doc",".docx",".xls",".xlsx",".csv",".txt",".png",".jpg",".jpeg",".webp",".bmp",".gif"})
    builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.IFileContentExtractor>(sp=>new ProfessionalHubFileExtractor(extension,sp.GetRequiredService<ResumeParserService>(),sp.GetRequiredService<IJSRuntime>(),sp.GetRequiredService<ProfessionalHub.CanonicalWorkspace.IngestionService>()));
builder.Services.AddScoped<ProfessionalHub.CanonicalWorkspace.MultiFormatIngestionRouter>(sp=>new(sp.GetServices<ProfessionalHub.CanonicalWorkspace.IFileContentExtractor>()));
builder.Services.AddScoped<ResumeArchiveStore>();
builder.Services.AddScoped<ResumeHeadingStyleService>();
builder.Services.AddScoped<PersonalRecordsService>();
builder.Services.AddScoped<FinanceBalanceReminderService>();
builder.Services.AddScoped<ResumeParserService>();
builder.Services.AddScoped<ResumeOwnershipValidator>();
builder.Services.AddScoped<ExamRecommendationService>();
builder.Services.AddScoped<ExamEligibilityService>();
builder.Services.AddScoped<LocalActivityStore>();
builder.Services.AddScoped<SimilarityService>();
builder.Services.AddScoped<AtsCompatibilityService>();
builder.Services.AddScoped<JobDescriptionService>();
builder.Services.AddScoped<JobSearchService>();
builder.Services.AddScoped<JobApplicationStore>();
builder.Services.AddScoped<SecureConfigStore>();
builder.Services.AddScoped<UserSettingsBackupService>();
builder.Services.AddSingleton<JobSessionState>();
builder.Services.AddScoped<ResumeImprovementService>();
builder.Services.AddScoped<AnalysisHistoryService>();
builder.Services.AddScoped<ResumeIntegrityService>();
builder.Services.AddOmniFlowAgentChat();
builder.Services.AddScoped<OmniFlow.MAF.Agents.Razor.Contracts.IAgentAttachmentProcessor, ProfessionalHubAgentAttachmentProcessor>();
builder.Services.AddScoped<OmniFlow.MAF.Agents.Razor.Contracts.IAgentConnectionSettingsProvider, AgentConnectionSettingsStore>();
builder.Services.AddScoped<AgentConnectionSettingsStore>();

// Register your grammar and spell correction service here
builder.Services.AddScoped<ResumeCorrectionService>();
// Add before builder.Build()
builder.Services.AddOmniFlowMAFAgents(builder.Configuration);

builder.Services.AddSingleton<IAgentRuntime>(sp =>
{
    var factory = sp.GetRequiredService<IAgentFactory>();
    var options = sp.GetRequiredService<IOptions<AgentOptions>>().Value;

    // Keep this RAG runtime without tools for now.
    return factory.CreateRuntime(
        name: "ProfessionalHub.Rag",
        instructions: options.SystemPrompt);
});

await builder.Build().RunAsync();
