# Professional Hub

**Professional Hub** is a browser-based career, learning, and personal-record workspace. It combines resume and job-search tools, an examination suite, document management, household and health records, reminders, reporting, imports, and optional AI-assisted learning.

**Live application:** https://professionalhub.co.in

## Product areas and implemented capabilities

### 1. Resume analysis and career tools

- **ATS compatibility:** Upload a PDF or Word resume and review readability, contact information, standard sections, resume length, skills, and evidence such as measurable achievements. View the score, findings, and printable report.
- **Job match:** Import a job posting by URL or paste its description, compare it with the resume, and review matched terms and gaps.
- **Resume improvement:** Review suggested corrections and improvements with supporting evidence before applying selected changes and rechecking the result.
- **Resume heading styles:** Apply supported heading styles to a saved DOCX resume while retaining an archived copy of the previous version.
- **Exam recommendations:** Discover relevant examinations from resume or job-match skills. Recommendations are informational and do not change ATS or job-match scores; signed-in users can filter out exams already passed.
- Scores and suggestions are decision-support information, not hiring guarantees. Users must verify every suggested statement before using it.

### 2. Job search and application tracking

- Search built-in public job sources and optional credential-based providers.
- Configure role groups, locations, provider selection, and provider credentials.
- Filter fetched results locally, inspect job details, and save selected jobs to the applied-job ledger.
- Track application status and associate tailored resumes with saved applications.
- Review application history from the Applied Jobs area and dashboard.
- Provider availability, search quotas, and results depend on each external provider and network access. Optional credentials are stored in the user's selected Data Source.

### 3. Career and document workspace

- Organize career and identity documents in configured categories and folder groups.
- Search and filter document types; reorder folders within their own group.
- Upload and manage supported PDF, image, Word, Excel, and CSV attachments.
- Open a record to preview its content, edit searchable/extracted text, save changes, print, and inspect version history.
- The viewer loads file content when opened rather than loading every document into the initial overview.
- Generate a resume from career records using Executive / Classic, Modern Two-Column, or Technical / Compact templates.
- Choose which profile, education, experience, awards, certifications, and photograph sections to include; edit the generated text, preview, print, and save it as a resume record.

### 4. Open Exam Suite

- Maintain a candidate profile and browse the published exam library.
- Search and filter exams; use grid or list presentation.
- Start eligible examinations or practice attempts, subject to profile and exam rules.
- Review attempts, results, and certificates; open shareable achievement pages and print/save certificates.
- Schedule real examinations, configure reminder intervals, reschedule, or cancel scheduled exams.
- The Windows Creator application authors and validates exam documents, previews questions, manages sections and exam properties, and publishes exam content to GitHub.

### 5. Personal Workspace and connected records

The Personal Workspace provides a unified overview and routes users to specialist screens. It includes cross-workspace search, recent activity, needs-attention cues, and links to the original feature screens. Specialist screens retain their own validation, data ownership, and version history.

#### People and addresses

- Maintain people and organization records.
- Import spreadsheet data, load more records, and manage a photo gallery.
- Link people to household finance, health, and personal-vault records.

#### Income and expenditure

- Maintain monthly income, cash entries, household expenses, vehicle expenses, and imported bank/payment records.
- Use spreadsheet entry, downloadable templates, supported import templates, and monthly CSV export.
- Review OCR-extracted bills line by line, including taxes and discounts; reconcile the item total with the printed total before saving.
- Create and archive contributors; assign one or multiple transactions or bill lines by drag-and-drop or selection.
- Split transactions across contributors, track who paid upfront, record due dates, and create settlement/payment records.
- Configure the financial-year start month and review month-based totals.

#### Personal Health Journal

- Maintain prescriptions, family-member profiles, clinical groups, care visits, lab measurements, values, units, reference ranges, and notes.
- Import supported PDF, Word, Excel, CSV, and text-based records through saved templates.
- Review parsed records before saving, assign records to family members, browse monthly history, export, and inspect version history.
- Health records support personal tracking and organization; they are not a diagnosis or a substitute for professional medical advice.

#### Household stock

- Track household supplies and medicine stock, quantities, units, categories, daily use rates, and supplier lead times.
- Calculate low-stock and projected lead-time alerts.
- Restock, snooze, or dismiss alerts; import stock data through the shared import workflow.

#### Personal vault

- Keep identity, career, finance, household, vehicle, appliance, and access records linked to the signed-in user or a directory person.
- Unlock protected details for the current tab with a passphrase that is held in memory rather than saved.
- Attach and preview proof files, manage maturity/expiry/renewal milestones, and review the audit trail.
- Verify the vault audit integrity hash chain.

#### Quick capture

- Store short-lived reference text such as courier waybills, booking codes, and notes.
- Use spreadsheet-style entry, filtering, sorting, formatting, undo/redo, auto-save, and import.
- Treat captured OTPs and similar values as sensitive and delete them when no longer required.

#### Reminders and scheduling

- Create color-coded notes, format note content, and schedule one-time or repeating reminders.
- Optional browser notifications depend on browser permission and the app being open; the static site cannot guarantee background delivery after the browser closes.
- Review missed occurrences in Reminder History when the app is reopened.
- Finance balance reminders and vault/stock milestones can surface related actions.

#### Communications and payments

- Compose Gmail messages after granting the required Google permission.
- Prepare LinkedIn posts and maintain LinkedIn publishing settings; composing/copying a post is distinct from publishing it.
- Record manual payment details, save pending payment setups, resume pending entries, and review payment history and settlement versions.

### 6. Imports, OCR, Task Center, and exception reports

- Shared spreadsheet import supports saved templates and mappers, file validation, header matching, and preview/review before committing records.
- Supported document types include PDF, DOC/DOCX, XLS/XLSX, CSV, TXT, and common image formats where the selected feature supports them.
- Browser-side Rust/WebAssembly OCR workers process supported image/PDF workflows without requiring a Python OCR service or Ollama.
- Long-running imports and processing operations can be followed in Task Center, with status, progress, result review, source-feature navigation, refresh, and history management.
- Exception Reports can inspect saved records for selected checks, filter/group/sort findings, save report definitions and severity alert rules, and export CSV/JSON or print.
- Task history and exception findings are distinct: Task Center records processing work; Exception Reports analyse stored data and operational failures.

### 7. Insights and reports

- Explore resume, finance, and health data from the selected Data Source.
- Choose report domain and chart representation, review summary/narrative information, ask a question about the displayed report, and print or save as PDF.
- Views are generated by Professional Hub in the browser; they are Power BI-style reports, not a connection to the Microsoft Power BI service.

### 8. Configuration, settings, and user experience

- Google sign-in identifies the user. Selecting a Data Source is a separate action and permission.
- Configure built-in and optional job providers, provider credentials, role groups, locations, import templates/mappers, AI connection, and LinkedIn settings.
- Settings include general preferences, data/feature controls, financial-year options, connectivity mode, viewer initial page size, and appearance.
- Choose a coordinated theme and separately adjust accent, foreground, and background colours.
- The application provides grouped navigation, contextual screen/group/field guidance, shared toast notifications, and global progress feedback.
- The header provides online/disconnected status and sign-out controls. Browser capabilities and connected-service permissions vary by browser and device.

### 9. Creator and publishing tools

The Windows Creator application is an Avalonia desktop application used to author and publish exam content. It supports new/open/save/save-as, JSON/XML import and export, PDF export, section/question editing, previews, validation, undo/redo, themes, and GitHub publishing.

Creator also includes owner configuration signing:
- The private signing key is protected for the current Windows account using Windows DPAPI and is not uploaded with the website.
- The public key can be exported for website-side signature verification.
- A readable `appsettings.json` can be signed to produce a signed configuration copy. Signing proves origin/integrity; it does not encrypt the readable configuration values.

## Data architecture and storage

Professional Hub is a static Blazor WebAssembly Progressive Web App hosted through GitHub Pages. It does not depend on a hosted Professional Hub Web API for application persistence.

### Canonical Return Architecture

Feature records are stored as canonical YAML entities. Each feature shelf has one storage owner responsible for direct lookup, checkout, version-checked return, create/delete operations, and a read-only paged catalog. Existing-record edits use isolated checkout leases; a successful return checks the version token and reports conflicts rather than silently overwriting concurrent changes.

Canonical paths follow the `{Module}/{Entity}/{Id}.yaml` convention. IDs are escaped as a single path segment. Feature pages use their owning shelf; cross-feature readers use the owner's read-only catalog or explicit contract.

### Browser storage providers

- **Local Folder:** YAML files in a user-selected folder through the browser File System Access API, where supported.
- **Google Drive:** OAuth-authorized file operations. Cached Drive file IDs allow updates to target existing files.
- **IndexedDB:** Browser-local fallback storage.
- **localStorage:** Last-resort browser-local fallback.

The selected Data Source is not an automatic synchronization bridge between providers. Changing the provider does not automatically copy or move records. Local Folder permissions may need to be reselected after a browser session ends; Google Drive access may need to be reconnected. Browser permission behavior differs by platform.

### Bounded reads and record ownership

- Lists and dashboards load bounded pages, generally newest first, and expose load-more behavior for older records.
- Finance and health month views use month-to-ID indexes to load records for the selected month.
- Direct known-record lookup reads its canonical path rather than enumerating the full shelf.
- Explicit reports and exports can read the full dataset in bounded page batches.
- Each feature owns its record rules; related modules consume read-only catalog data or call the owning feature contract.

## Advertising and AdSense status

AdSense setup is intentionally separate from the core application:
- The published HTML includes the AdSense publisher verification meta tag for publisher `ca-pub-8487728962349258`.
- The published `/ads.txt` file declares the publisher record.
- The global AdSense loader is not included in the application shell.
- The Advertising project contains an isolated inactive prototype/configuration asset. Visible ad placement and the complete Creator → Web Settings → Advertising control workflow are not active product features.
- Do not infer Google approval from the presence of the meta tag or `ads.txt`. Google review and approval are separate external steps.
- Any future placements must be limited to eligible public editorial content and must not load on private dashboards, forms, personal records, or other application screens.

## Project structure

- `SmnticEdtn-II/src/Apps/WebApp` — static Blazor WebAssembly application.
- `SmnticEdtn-II/src/Apps/Creator` — Windows/Avalonia exam-authoring and publishing application.
- `SmnticEdtn-II/src/Dependencies/ProfessionalHub` — canonical workspace, application domain, AI contracts/orchestration, portable runtime, advertising prototype, and related libraries.
- `SmnticEdtn-II/src/Dependencies/OmniFlow` — reusable agent runtime, retrieval/RAG building blocks, and Blazor chat components.
- `SmnticEdtn-II/src/Dependencies/OpenExam` — exam authoring, simulation, storage, and file-format libraries.
- `SmnticEdtn-II/src/Tests` — ProfessionalHub, OmniFlow, and OpenExam automated tests.
- `SmnticEdtn-II/docs` — architecture, feature, implementation, and verification documentation.

## Important limitations and user responsibilities

- Network-backed sign-in, Drive, Gmail, job providers, and model connections require their respective permissions and network access.
- Browser storage and File System Access API support vary by browser and operating system. Local Folder access is permission-based.
- Browser notifications and scheduled reminders are not guaranteed while the app is closed.
- The optional AI assistant depends on a configured local Ollama runtime or supported cloud connection. It is a learning assistant, not an executor of ProfessionalHub actions; it does not automatically read private application records or index uploads into a persistent RAG store.
- AdSense is not currently serving advertisements in the application.
- Users remain responsible for checking imported records, OCR output, financial allocations, resume suggestions, and health information before relying on them.
- No sub-millisecond physical storage or network I/O guarantee is made.
