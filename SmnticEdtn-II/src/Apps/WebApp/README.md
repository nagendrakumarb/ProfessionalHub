# Professional Hub WebAssembly application

This directory contains the browser application hosted at [professionalhub.co.in](https://professionalhub.co.in). For the complete product scope and user-facing feature overview, see the [repository README](../../../README.md).

## Runtime model

- Blazor WebAssembly Progressive Web App, published as static files to GitHub Pages.
- No application backend or hosted AI model is required by the site itself.
- Resume parsing and analysis run in the browser. The optional learning assistant connects to a model configured by the user.
- Personal settings and records use the user's selected Data Source; browser permissions and external providers determine platform-specific capabilities.

## Key areas

- `Pages/Home.razor` — ATS compatibility, resume/job matching, recommendations, and resume improvement.
- `Pages/Exams/ExamSimulator.razor` — candidate profile, exam library, attempts, results, and certificates.
- `Pages/Configuration.razor` and `Pages/StorageSettings.razor` — job provider and personal Data Source settings.
- `Pages/Applications.razor`, `Pages/Dashboard.razor`, and `Pages/Insights.razor` — applications, progress, and reports.
- `Pages/IncomeExpenses.razor` and `Pages/MedicalRecords.razor` — monthly personal records.
- `Services` — browser-side feature services and adapters.

## Agent and RAG learning

The reusable agent runtime and Razor chat interface live under `src/Dependencies/OmniFlow`. The assistant currently provides a configured-model chat experience; it does not execute product actions or access user records. See `docs/ProfessionalHub-Agentic-Training-Map.md` for the hands-on learning sequence and the agent specifications for implementation status.
