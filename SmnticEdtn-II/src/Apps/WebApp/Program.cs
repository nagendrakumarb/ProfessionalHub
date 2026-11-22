using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.AspNetCore.Components.Authorization;
using ProfessionalHub;
using ProfessionalHub.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddAuthorizationCore();
builder.Services.AddScoped<BrowserAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<BrowserAuthenticationStateProvider>());
builder.Services.AddScoped<BrowserExamStore>();
builder.Services.AddScoped<ResumeParserService>();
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

// Register your grammar and spell correction service here
builder.Services.AddScoped<ResumeCorrectionService>();

await builder.Build().RunAsync();
