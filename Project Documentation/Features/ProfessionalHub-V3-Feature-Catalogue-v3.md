# ProfessionalHub V3 — Complete Feature Catalogue

**Document type:** Product feature specification and implementation reference  
**Version:** 3.0  
**Review date:** 12 December 2026  
**Implementation baseline:** `completion/professionalhub-final`  
**Deployment model:** Static Blazor WebAssembly Progressive Web App on GitHub Pages  
**Companion documents:** [Canonical Collection Implementation](../Architecture/canonical-collection-implementation.md) · [Architecture and Browser Storage Review](../Architecture/architecture-and-browser-storage-review.md)

---

## Document purpose and status language

This catalogue describes the user-facing capabilities, workflows, data ownership, integrations, operating boundaries, and implementation status of ProfessionalHub V3. It expands the short feature summary into a product reference suitable for implementation review, acceptance testing, maintenance, and future development.

The catalogue is based on the current final working branch source inventory and the architecture/backlog documentation available during this review. A capability marked **Implemented — source reviewed** has a corresponding implementation in the reviewed branch. It does not automatically mean that every browser, provider, external account, or end-to-end scenario has passed user acceptance testing.

Status meanings:

- **Implemented — source reviewed:** the corresponding UI/service/source implementation is present.
- **Implemented with runtime boundary:** the implementation exists, but behavior depends on browser permissions, external providers, or real-world configuration.
- **Partial / prototype:** some foundation or configuration exists, but the complete user-facing workflow is not implemented.
- **Not enabled:** intentionally not active in the current deployment.
- **Manual verification required:** source-level checks are insufficient; a real browser, account, or device test is required.

Do not interpret a planned capability or a technical foundation as a completed user-facing feature.

## 1. Product overview

ProfessionalHub is a browser-based personal productivity workspace that brings career development, job applications, examination preparation, personal records, household finance, health information, reminders, document processing, and reporting into one application.

The product has two principal applications:

1. **ProfessionalHub WebApp** — a static Blazor WebAssembly application for day-to-day use. It is hosted as a static site and does not depend on a ProfessionalHub-hosted Web API for durable record storage.
2. **ProfessionalHub Creator** — a Windows desktop application built with Avalonia. It is used to author examination content, validate and preview it, publish exam files, and manage website configuration signing.

Shared libraries provide canonical record ownership and storage, domain functionality, AI runtime components, examination authoring/simulation, and related services.

### Product principles

- One recognizable workspace with specialist screens for workflows that need their own rules.
- User-owned records stored in an explicitly selected data source.
- Clear separation between Google identity sign-in and data-source authorization.
- Direct record lookup and bounded list loading rather than loading entire collections before a screen can render.
- Review before committing extracted, imported, or AI-suggested content.
- Explicit limitations for browser notifications, external integrations, and offline/background behavior.
- No automatic transfer or conversion of records when a user changes data sources.
- No sample personal records seeded into a user's data source.

## 2. Sign-in, identity, and session

**Status: Implemented with runtime boundary**

### 2.1 Google sign-in

- Users can start sign-in through the Google identity flow.
- The callback route completes the browser sign-in process.
- The application maintains browser authentication state for protected application pages.
- A remembered, non-sensitive return-sign-in preference can support a later visit when Google and browser policy permit it.
- Sign-out clears the application's remembered return-sign-in preference.

### 2.2 Identity and storage are separate

Signing in identifies the user. It does not, by itself, select or authorize a storage provider.

- Google identity sign-in and Google Drive data access are separate permissions.
- A Local Folder requires browser File System Access permission.
- Google Drive access requires the relevant OAuth authorization and a usable access token.
- A saved provider selection is not proof that its permission is still valid.
- When access expires, the application should ask the user to reconnect the selected source rather than silently selecting a different source.

### 2.3 Session boundaries

- Short-lived authentication values and OAuth nonce/state are browser-session data.
- Google Drive access tokens are short-lived browser-session values.
- Durable feature records belong to the selected data source.
- Browser permission handles and notification permission are browser-scoped.
- Signing out of the application is not a request to delete user records from the selected data source.

### 2.4 Runtime verification

Verify first sign-in, callback, refresh, same-browser return, sign-out, permission expiry, and reconnection in supported browsers. Automatic return sign-in depends on Google account state, prior consent, and browser policy; it is not guaranteed.

## 3. Dashboard and Personal Workspace

**Status: Implemented — source reviewed; runtime verification required**

### 3.1 Dashboard

The dashboard is the top-level entry point for the application. It provides navigation to the available work areas and summarizes selected information where the relevant feature is enabled and its data source is ready.

Dashboard panels must not become a reason to load every record in every feature. They should use bounded summaries or module-provided read-only catalog access.

### 3.2 Personal Workspace

The Personal Workspace provides a consolidated overview across personal work areas. Its purpose is to help users find recent activity, search across workspace areas, identify items needing attention, and navigate to the owning specialist feature.

It is a navigation and overview surface, not a replacement data owner. Specialist modules continue to enforce their own validation, history, permissions, and business rules.

### 3.3 Cross-workspace behavior

- Search and recent activity provide routes to the relevant record or feature where supported.
- Needs-attention cues should link to the owning feature for review.
- Cross-feature readers use published contracts or read-only catalogs.
- A consolidated screen must not directly update another module's stored records.

## 4. Resume analysis and career tools

**Status: Implemented — source reviewed; document-quality verification remains user-reviewed**

### 4.1 ATS compatibility analysis

- Accepts supported resume documents, including PDF and DOCX in the ATS workflow.
- Extracts readable resume content for analysis.
- Evaluates practical ATS factors such as contact information, standard section structure, document length, skills, and measurable achievements.
- Presents an overall score with findings and improvement guidance.
- Provides a printable analysis result.

The score is an application assessment, not a guarantee that an employer's ATS will rank or accept the resume.

### 4.2 Job description matching

- Accepts a job URL or pasted job description, together with resume content.
- Compares job requirements and resume evidence.
- Identifies matching terms, relevant skills, and apparent gaps.
- Presents results for the user to review.

The quality of a match depends on the text available from the supplied job description and resume. A URL may be inaccessible or incomplete because of external site restrictions.

### 4.3 Resume improvement

- Presents evidence-based suggestions derived from the resume and job context.
- Lets the user review and select proposed changes.
- Does not silently rewrite or submit a resume without user review.
- Supports rechecking after the user applies selected changes.

Suggestions should remain grounded in the user's actual experience. The application must not invent qualifications, employers, dates, or achievements.

### 4.4 Resume heading styles

- Applies supported heading styles to a saved DOCX resume.
- Preserves an archived previous copy before a replacement is made.
- The resulting document remains subject to user review in a compatible document editor.

### 4.5 Exam recommendations from career evidence

- Uses resume/job-match skills to suggest relevant examinations.
- Recommendations are separate from ATS and job-match scoring.
- Passed-exam filtering is available where the signed-in candidate context supports it.
- Recommendations do not change exam results or candidate records.

## 5. Job search and applications

**Status: Implemented with external-provider boundary**

### 5.1 Search configuration

Users can configure job-search preferences including:

- Target role groups and job titles.
- Preferred locations.
- Selected job sources.
- Optional provider credentials for sources that require them.
- Personal search choices stored with the selected data source where applicable.

Built-in public sources do not necessarily require a personal key. Credential-based providers depend on the user's own account, key, quotas, and provider availability.

### 5.2 Search and review

- Search selected sources for matching opportunities.
- Filter fetched results locally.
- Inspect job details and source information.
- Handle provider failures and unavailable sources without treating them as successful searches.
- Results depend on source freshness, query limits, network access, and provider terms.

### 5.3 Application tracking

- Save selected jobs as applications.
- Track the application status.
- Associate a tailored resume or related career document.
- Revisit saved applications through the applications workspace.

Saving a job is not the same as submitting an application to an employer. External application submission remains on the employer's site unless a specific supported integration says otherwise.

## 6. Career Workspace and document management

**Status: Implemented — source reviewed**

### 6.1 Folder and category organization

- Organizes career and identity documents into configured categories and folder groups.
- Supports subfolder organization within the configured workspace.
- Supports search and filtering.
- Supports reordering within a group.
- Presents a unified document workspace without removing specialist career workflows.

### 6.2 Document operations

For supported document types, the workspace provides the applicable operations:

- Add/upload a document.
- Open a document in the in-app viewer when requested.
- Preview the attachment.
- Edit searchable or extracted text where supported.
- Save the edited content.
- Print the document.
- Replace a document while retaining version history.
- Inspect prior saved versions.

The viewer loads document content on demand rather than requiring every attachment to be loaded with the initial workspace list.

### 6.3 Version handling

- A newly saved document begins its version sequence.
- Subsequent accepted saves create a new version rather than silently overwriting the historical snapshot.
- Historical versions can be opened for inspection or restored through the document version workflow.
- The current document remains the active editable version.
- A concurrent update must not silently overwrite a newer saved version.

### 6.4 Resume generator

The resume generator includes supported presentation styles:

- Executive / Classic.
- Modern Two-Column.
- Technical / Compact.

The user can choose sections and photo usage, edit resume text, preview the result, print, and save the generated document. The generated output must be checked by the user for accuracy and layout before it is submitted externally.

## 7. Open Exam Suite — candidate experience

**Status: Implemented — source reviewed; external scheduling/payment dependencies apply where configured**

### 7.1 Candidate profile and exam library

- Candidate profile and eligibility context.
- Published exam library.
- Search and filtering.
- Grid and list presentation modes.
- Exam details and applicable rules.

### 7.2 Exam attempts

- Practice and real examination attempts, subject to the exam's configuration and candidate rules.
- Attempt history.
- Results and review information available for the exam type.
- Candidate progress is distinct from the Creator's authoring workspace.

### 7.3 Certificates and achievements

- Certificate generation for qualifying results.
- Shareable achievement pages where enabled.
- Print and save certificate output.
- Achievement pages represent the result data published by the exam system; they are not an independent accreditation authority.

### 7.4 Examination scheduling

- Schedule a real examination where the exam configuration supports scheduling.
- Reschedule or cancel an existing scheduled examination where allowed.
- Configure reminder intervals.
- Review active and closed scheduled examinations.
- Inspect version history for scheduled examination records where exposed.

Scheduling rules, availability, and any external booking or payment dependency are determined by the configured exam workflow.

## 8. ProfessionalHub Creator — examination authoring

**Status: Implemented — source reviewed**

Creator is a Windows Avalonia desktop application, separate from the static WebApp.

### 8.1 Workspace and file operations

- Create a new examination definition.
- Open an existing examination file.
- Save and Save As.
- Import/export JSON.
- Import/export XML.
- Export PDF.
- Edit exam-level properties.

### 8.2 Sections and questions

- Create and edit exam sections.
- Create and edit questions.
- Edit question content and supported answer/correction settings.
- Navigate the exam structure through the authoring outline.
- Preview questions and exam presentation.
- Validate exam definitions and review validation findings.
- Undo and redo supported editing actions.

### 8.3 Presentation and authoring support

- Select supported Creator themes.
- Use authoring dialogs for unsaved changes and other operations.
- Access application information and changelog views.
- Use localized/shared message and toast services where wired into the workflow.

### 8.4 Publishing

- Configure GitHub repository owner, repository, branch, and destination path.
- Publish examination files to the configured GitHub repository.
- Publishing settings are stored on the Windows machine.
- The GitHub publishing token is protected using Windows DPAPI for the current Windows user.
- Publishing is an explicit Creator operation; it is not a background synchronization of the entire repository.

The target branch and path are configurable. The current product workflow must not imply that publishing an exam authorizes changes to unrelated branches or files.

## 9. Creator — website configuration signing

**Status: Implemented — source reviewed**

### 9.1 Owner signing key

- Create or rotate the owner signing key.
- The private key is protected using Windows DPAPI with the current-user scope.
- The private key is kept in the Creator user's local application-data directory.
- Export the public key for the website's verification configuration.

### 9.2 Sign website configuration

- Select a readable `appsettings.json`.
- Select an output path for the signed configuration envelope.
- Sign the original configuration bytes.
- Produce a signed envelope containing the payload and signature.

### 9.3 Security boundary

A digital signature proves origin and integrity when verified against the trusted public key. It does **not** encrypt the configuration. Values in the payload remain readable to anyone who can access the published file. Do not place passwords, private API keys, OAuth client secrets, or other confidential values in a static website configuration file.

The private signing key must never be included in the WebApp, website output, or GitHub publication.

## 10. Personal Workspace Directory

**Status: Implemented — source reviewed**

### 10.1 People and organizations

- Maintain people and organization records.
- Import supported spreadsheet data.
- Display contact photos in the gallery.
- Search and browse directory entries.

### 10.2 Cross-feature links

Directory entries can be associated with relevant finance, health, and vault information through supported links. The Directory remains the owner of its own contact records; linked feature records remain owned by their respective modules.

### 10.3 Photo boundary

Contact/profile photos are image assets, not general document imports. Their accepted formats and storage behavior are specific to the photo workflow.

## 11. Income and Expenditure

**Status: Implemented — source reviewed; financial allocation requires user review**

### 11.1 Financial records

- Record monthly income.
- Record cash transactions.
- Track household expenses.
- Track vehicle expenses.
- Review imported bank/payment records.
- Use spreadsheet-style entry for supported transaction workflows.
- Use saved import templates and mappings where configured.
- Export monthly data to CSV.

### 11.2 Bill OCR and reconciliation

- Upload supported bill documents or images through the finance workflow.
- Extract merchant and date information.
- Extract line items, taxes, and discounts where readable.
- Present extracted values for review.
- Reconcile the calculated/printed total before saving.
- Flag differences for user correction rather than silently accepting an incorrect total.

OCR is an extraction aid. The user remains responsible for confirming merchant, date, amounts, tax, discount, and line-item accuracy.

### 11.3 Contributors and allocation

- Create contributors.
- Archive contributors without treating archive as deletion of historical financial activity.
- Assign transactions or bill lines to contributors.
- Support individual and grouped allocation workflows, including selection and drag-and-drop where provided.
- Review balances and outstanding amounts.

### 11.4 Splits and settlements

- Split a transaction across contributors or categories as supported by the record workflow.
- Record who paid the amount upfront.
- Track due dates and balances.
- Record settlement/payment activity.
- Review settlement history and version history.
- Configure the financial-year start month.

A multi-record save may consist of multiple individual canonical writes. Unless a transaction boundary is explicitly implemented, a provider failure part-way through may leave earlier writes saved. Reload and review the current records before retrying.

## 12. Personal Health Journal

**Status: Implemented — source reviewed; personal record-keeping only**

### 12.1 Family profiles

- Maintain family member profiles.
- Associate supported health records with the relevant person.
- Browse and manage family records through the health workspace.

### 12.2 Prescription medicines

- Maintain prescription medicine information.
- Associate a medicine with a person.
- Use the supported spreadsheet editing workflow.
- Preserve date-cell selection and person selection behavior in the medicine workbook.
- Review saved medicine records and their versions.
- Share supported information using available email/WhatsApp hand-off links.

### 12.3 Medical records and measurements

- Maintain clinical groups and medical records.
- Record care visits.
- Record lab measurements, values, units, reference ranges, and notes.
- Import supported template-based files.
- Preview parsed records before saving.
- Assign imported records to family members.
- Browse history by month.
- Export supported records.
- Inspect and restore versions where the record type exposes version history.

### 12.4 Safety boundary

The Health Journal is for personal organization and tracking. It does not diagnose conditions, prescribe treatment, validate a clinician's advice, or replace professional medical care. Users must verify imported values, units, reference ranges, dates, and person assignment.

## 13. Household Stock

**Status: Implemented — source reviewed**

- Maintain household stock items.
- Record quantity, unit, and category.
- Track usage rate and supplier lead time where provided.
- Identify low-stock and projected replenishment needs.
- Restock an item.
- Snooze or dismiss an alert.
- Import supported stock records.
- Review version history where available.

Stock alerts are estimates based on saved quantities and usage assumptions. They are not live supplier inventory or purchase orders.

## 14. Personal Vault

**Status: Implemented — source reviewed; browser/session security boundary applies**

### 14.1 Record categories

The Vault supports personal records across categories including:

- Identity.
- Career.
- Finance.
- Household.
- Vehicle.
- Appliance.
- Access information.

### 14.2 Unlock and record handling

- Unlock the Vault using the configured passphrase workflow.
- The current implementation's unlock state is limited to the current browser tab/session context.
- Maintain vault entries and supported reminder state.
- Attach proof files and open previews where supported.
- Inspect maturity, expiry, and renewal milestones.
- Review the Vault audit trail.
- Verify the integrity hash chain.

### 14.3 Security boundary

The Vault is a personal record workspace, not a claim of a hardware-backed password manager or a certified secrets-management service. Users should understand the current browser and storage-provider security boundaries before storing highly sensitive credentials. Proof media has a dedicated storage area and should not be assumed to synchronize identically to canonical YAML records across every provider.

## 15. Quick Capture

**Status: Implemented — source reviewed**

- Create short-lived reference notes.
- Use spreadsheet-style entry where available.
- Filter and sort captures.
- Apply supported text formatting.
- Undo and redo supported edits.
- Auto-save supported changes.
- Import supported content.
- Inspect record version history where exposed.

Quick Capture is intended for transient notes and references, not as a substitute for specialist Finance, Health, Career, or Vault records.

## 16. Reminders, reminder history, and scheduling

**Status: Implemented with browser notification boundary**

### 16.1 Reminder records

- Create color-coded reminder notes.
- Use supported formatting and list tools.
- Associate date/time information.
- Configure one-time or repeating schedules.
- Review missed reminder history.

### 16.2 Notifications

- Browser notification permission is optional and controlled by the browser/user.
- Scheduled reminder records can persist even when notification permission is off.
- In-app reminders and browser notifications are distinct delivery mechanisms.
- Device-level notification suppression and permission are browser-local.

### 16.3 Background limitation

Browser-only alerts are not guaranteed when the application is closed, the browser is not running, the device is asleep, or the browser restricts background execution. Do not describe these reminders as a guaranteed server-side alarm service.

## 17. Communications and payments

**Status: Implemented with external-account boundary**

### 17.1 Gmail composition

- Prepare a Gmail message after the user grants the required Google permission.
- The user remains in control of reviewing and sending the message.
- Mail composition permission is separate from Google Drive data-source permission.

### 17.2 LinkedIn post preparation

- Configure LinkedIn-related settings.
- Prepare post content for review and copying.
- Preparing or copying a post is not the same as publishing it to LinkedIn.
- Do not claim a post was published unless a supported publish operation actually completes.

### 17.3 Payment workflow

- Maintain manual payment details.
- Configure pending payment setup where supported.
- Resume pending items.
- Submit transaction/payment details through the supported workflow.
- Review payment history.
- Inspect settlement version history.

Payment records and settlement records are not a payment processor or a bank ledger. External settlement confirmation must be verified against the relevant provider or recipient.

## 18. Spreadsheet imports and document processing

**Status: Implemented — source reviewed; supported formats vary by feature**

### 18.1 Shared import workflow

- Select the destination/feature.
- Select a supported file or input method.
- Validate the file signature/type.
- Read supported spreadsheet or document content.
- Match columns against a saved template or mapper where configured.
- Review parsed rows and validation findings.
- Correct or reject unsuitable content before saving.

### 18.2 Saved templates and mappers

- Maintain reusable spreadsheet template definitions.
- Maintain template mapper definitions.
- Configure header matching and field mapping.
- Reuse saved mappings in supported feature import workflows.
- Review the destination data before committing imported rows.

### 18.3 Supported formats

Across the application, supported formats include PDF, DOC/DOCX, XLS/XLSX, CSV, TXT, and common image formats. The accepted formats are feature-specific; the presence of a format in one workflow does not mean every feature accepts it.

### 18.4 Document-purpose validation

Shared content-purpose assessment checks whether the submitted content is suitable for the selected destination.

- Clearly mismatched content is rejected with an explanation.
- Ambiguous content can require explicit user confirmation.
- General-purpose destinations such as Quick Capture and general Vault proof attachments remain flexible.
- Health/medical and finance/income destinations apply stricter purpose checks.
- Cancelling a review must not silently discard the original file or the user's extracted content.
- Image-only profile-photo pickers are separate from document-import workflows.

Purpose assessment is a safeguard, not a perfect semantic classifier. Users must review the destination and extracted data.

## 19. OCR — browser-side extraction

**Status: Implemented — source reviewed; quality depends on input**

- Rust/WebAssembly OCR is used for supported image/PDF extraction paths.
- OCR runs in the browser-side processing architecture.
- The application does not require a Python OCR service.
- The OCR path does not require Ollama.
- Extracted text can be reviewed and edited before it is submitted to the relevant processing/import workflow.
- OCR output is not automatically treated as verified business data.

Poor image quality, skew, low contrast, unusual fonts, tables, handwriting, and multi-page layouts can reduce extraction accuracy. Users must verify the result.

## 20. Task Center

**Status: Implemented — source reviewed**

Task Center is the shared view for submitted background document/import processing tasks.

### 20.1 Task lifecycle

Task statuses include:

- Queued.
- Pending.
- Running.
- Completed.
- Failed.
- Interrupted.

### 20.2 Progress and review

- View task type, title, file name, status, message, and timestamps.
- View progress for running tasks where reported.
- Review the result of a completed task when a result is available.
- Reopen the source feature for failed or interrupted work.
- Refresh the task list.
- Load more history using bounded paging.
- Clear completed, failed, and interrupted history while retaining queued, pending, and running work.

### 20.3 Source-file retention boundary

Task history does not retain a copy of the original uploaded file. For failed or interrupted processing, the user returns to the source feature and selects the original file again to restart the work.

Task Center progress is operational state. It is not the authoritative owner of the business record that an import or processing task may eventually create.

## 21. Exception Reports

**Status: Implemented — source reviewed; analysis does not mutate source records**

Exception Reports provide a report builder for identifying saved records or operations that need attention.

### 21.1 Record areas

The reviewed report builder exposes analysis areas including:

- Household Stock.
- Income & Expenditure.
- Medical Records.
- Resume Analyses.
- Application Operations.

### 21.2 Check families

Supported report-builder checks include:

- Values above/below a threshold.
- Low stock, availability, or activity.
- Comparison against a reference or statistical value.
- Highest/lowest ranking.
- Failed or interrupted task/processing operations.

### 21.3 Report controls

- Choose a record area.
- Choose a check family.
- Select the metric where applicable.
- Configure the comparison condition and threshold.
- Configure reference/average/median/best/worst comparison where applicable.
- Configure top/bottom ranking and result count.
- Set the lookback period where supported.
- Run the report.
- Filter report findings by status.
- Save report definitions and configure severity alert rules where supported.
- Export results to CSV or JSON.
- Print the report.
- Refresh results.
- Navigate to Task Center for processing-task details.

### 21.4 Data safety

Exception Reports read saved records and produce findings. They do not modify the source Finance, Health, Stock, or Resume records. A finding is an item for user review, not an automatic correction.

## 22. Insights and reports

**Status: Implemented — source reviewed; browser-generated reports**

### 22.1 Report domains

The Insights dashboard supports available report domains such as:

- Finance.
- Household Stock.
- Medical records.
- Resume analysis.

The available domains depend on feature enablement and data-source readiness.

### 22.2 Report focus

Examples of report focus include:

- Finance net by category.
- Monthly income versus expenditure.
- Top expense categories.
- Contributor balances due.
- Current stock and low-stock gap.
- Stock by category.
- Medical measurements.
- Medical visits and records by month.
- Recent ATS score trends.

### 22.3 Presentation

Supported visual/report styles include summary cards, KPI/scorecard/gauge presentations, tables/matrices, bar and column charts, line and area charts, composition charts, and analytical/narrative report views where implemented.

- Refresh report data.
- Change report domain and focus.
- Change visualization style.
- Print or use the browser's Save as PDF workflow.
- Ask questions about the current report where the report Q&A view is available.

### 22.4 Product boundary

The dashboard offers Power BI-style presentation. It is not a connection to the Microsoft Power BI service and does not imply a Power BI tenant, workspace, dataset, or license.

## 23. Settings and configuration

**Status: Implemented — source reviewed**

Settings and Configuration are separate user-facing areas with distinct responsibilities.

### 23.1 General settings

- Configure general preferences.
- Configure financial-year start month.
- Configure viewer initial page size where available.
- Configure appearance.
- Select a coordinated theme.
- Adjust accent, foreground, and background colours independently where supported.

### 23.2 Data & Features

- Choose enabled data categories/features.
- Review the selected data source and connectivity state.
- Manage Google Drive/data-source access.
- Control which personal feature areas are enabled.
- Review provider status and reconnect when permission is no longer valid.

### 23.3 Job providers and personal search configuration

- Configure built-in and credential-based job providers.
- Store provider credentials/settings through the supported configuration store.
- Configure role groups and locations.
- Configure personal search preferences.

### 23.4 Import configuration

- Create and maintain spreadsheet templates.
- Create and maintain template mappers.
- Review the saved definitions used by shared import workflows.

### 23.5 AI and communication configuration

- Configure supported AI connection settings.
- Configure LinkedIn communication/publishing preferences.
- Configure Gmail/Google permissions through the relevant Google authorization flow.

### 23.6 Help and feedback

- Contextual help is provided at screen, section, group, or field level where wired.
- Shared toast notifications provide operation feedback.
- Global progress UI indicates longer operations.
- Notifications should not be confused with permanent page-level error text.

## 24. Appearance, navigation, and shared interaction

**Status: Implemented — source reviewed**

- Grouped navigation for the major application areas.
- Dashboard as the top-level landing screen.
- Return navigation/breadcrumb paths from specialist screens where appropriate.
- Contextual help without requiring a question-mark icon beside every field.
- Shared toast notification service.
- Global progress feedback for longer-running operations.
- Coordinated theme presets.
- Independent accent, foreground, and background colour settings.
- Responsive layouts for supported desktop/tablet/mobile viewports.

The selected theme and colours are presentation preferences. They must not change business rules, data ownership, or the underlying saved record values.

## 25. Advertising and Google AdSense

**Status: Partial / prototype; live advertising is not enabled**

### 25.1 Current published assets

- The website contains the configured AdSense publisher verification meta tag.
- The website contains an `ads.txt` publisher declaration.
- The global AdSense loader is intentionally absent from the WebApp shell.
- No visible live advertisements are enabled in the current application.

### 25.2 Advertising project

The `ProfessionalHub.Advertising` dependency contains an isolated advertising configuration/loader prototype. The Creator publishing settings model includes advertising-related configuration fields such as provider, publisher ID, site approval, verification mode, and placement slots.

### 25.3 Outstanding user-facing work

The complete Creator → Web Settings → Advertising workflow and approved public-page placements must not be described as complete until the UI, configuration validation, publish behavior, and runtime behavior are implemented and verified.

### 25.4 Policy and privacy boundaries

- Do not load ads on sign-in, account, private dashboard, finance, health, personal records, or other private application screens.
- Any future placements must be limited to eligible public editorial content.
- Publisher meta tag and `ads.txt` do not prove Google approval.
- Live ads require verified site ownership, account approval, valid publisher/slot configuration, and applicable privacy/consent behavior.
- Advertising must remain optional and isolated so disabling it does not affect core application features.
- Do not place secrets or private user information in static client configuration.

## 26. Canonical data architecture and record ownership

**Status: Implemented — source reviewed; browser/provider acceptance remains**

The Canonical Return Architecture is the native record lifecycle and ownership model for ProfessionalHub feature data.

### 26.1 Canonical record format

- Feature records are serialized as YAML.
- Logical paths use `{Module}/{Entity}/{Id}.yaml`.
- Entity IDs are escaped as one path segment.
- A canonical envelope records module, entity folder, stable entity ID, and last-modified UTC metadata.
- Storage providers return version tokens for optimistic concurrency.

### 26.2 One owner per entity shelf

Each registered entity shelf has one owning `CanonicalShelfHome<T>` or a specialized owner such as `CareerDocumentHome`.

The owner is responsible for the applicable operations:

1. **Locate** — direct lookup by stable entity ID.
2. **Checkout** — obtain an isolated working copy, observed version token, and lease.
3. **Use** — edit the isolated working copy.
4. **Return** — validate lease ownership and entity identity, then save with the observed version token.
5. **Release without changes** — cancel an edit without writing.
6. **Create/Delete** — perform mutations through the owning shelf and expected version rules.
7. **Catalog** — provide bounded read-only pages to list and cross-feature views.

A conflict is reported instead of silently overwriting a newer record. Component disposal releases outstanding edit leases where the canonical component lifecycle is used.

### 26.3 Registered shelves

The reviewed architecture registers canonical shelves for:

- Settings — feature configuration and enabled data categories.
- Import — spreadsheet templates and mappers.
- Communications — communication settings.
- Reminders — reminder schedules and records.
- Directory — people and address-book records.
- Stock — household stock items.
- Vault — vault entries, reminder state, and audit entries.
- Health — prescription medicines, medical records, and family members.
- Notes — quick captures.
- Finance — financial-year options, transactions, contributors, and payment settlements.
- Exams — exam library entries, attempts, certificates, and scheduled examinations.
- Career — resume-analysis history, applied-job records, and career documents.

Not every shelf exposes every create/delete/catalog contract. The owning shelf's registered interfaces are authoritative.

### 26.4 Storage providers

- **Local Folder YAML:** browser File System Access API; requires browser support and user-granted folder permission.
- **Google Drive:** browser OAuth and Drive file operations; cached file IDs target existing files for updates.
- **IndexedDB:** browser-local fallback provider where configured.
- **localStorage:** last-resort browser-local fallback where configured.

Provider selection is explicit. Providers are not automatically synchronized. Selecting a different provider does not copy or move existing records.

### 26.5 Bounded reads and indexes

- Initial lists request bounded pages.
- Growing lists generally show newest records first and provide load-more behavior.
- Known-record lookup reads the deterministic record path rather than enumerating a collection.
- Finance and Health month views use month-to-ID indexes.
- Career document contents load when a viewer is opened.
- Reports and explicit exports process data in bounded page batches.
- Cross-module readers use read-only catalogs or explicit owning-module contracts.

### 26.6 Browser-local and non-canonical state

OAuth nonce/state, short-lived tokens, browser permission handles, notification permissions, device-level notification suppression, disposable caches, and active worker progress are not automatically equivalent to durable canonical business records.

Vault proof media uses a dedicated media area. Do not assume identical cross-provider or cross-device behavior for media and canonical YAML records.

### 26.7 Concurrency and partial operations

Version tokens protect record updates from stale writes. Browser same-origin coordination may use browser locking mechanisms. This is not a distributed lock across devices or independent browsers.

Multi-record workflows can perform multiple individual writes. Unless a transaction is explicitly implemented, a failure midway through a multi-record operation may leave earlier writes committed. Reload and inspect the owning feature before retrying.

## 27. AI and learning assistance

**Status: Implemented with configured-runtime boundary; action execution is not implied**

- Optional AI connection settings can be configured.
- Supported local Ollama or supported cloud connections may be used by the configured AI/learning components.
- AI assistance is intended for learning and explanation.
- AI is not a general executor of ProfessionalHub business actions.
- Private feature records are not automatically ingested into a persistent RAG index.
- Uploaded references and model responses must not be represented as verified source-grounded answers unless retrieval and citations were actually performed.

AI availability depends on the configured endpoint, model, network, browser policy, and any local runtime. A configured endpoint is not proof that the runtime is currently reachable.

## 28. Deployment, compatibility, and operational boundaries

**Status: Implemented — source reviewed; deployment/runtime verification required**

### 28.1 Web deployment

- Static Blazor WebAssembly Progressive Web App.
- Hosted through GitHub Pages.
- No hosted ProfessionalHub Web API persistence backend is required for the current record architecture.
- Published assets and routes must remain compatible with static hosting.

### 28.2 External services

Google sign-in, Google Drive, Gmail, job providers, and configured AI endpoints are external services. Their availability, authorization, quotas, and policies are outside the application's direct control.

### 28.3 Browser capabilities

File System Access, notifications, local storage, background execution, and authentication behavior vary by browser and platform. Unsupported capabilities require a clear fallback or user-facing limitation.

### 28.4 Background execution

Browser-side processing and notifications are not guaranteed to continue after the browser or application is closed. Do not describe the static site as a continuously running server-side scheduler.

### 28.5 Performance expectations

The architecture targets immediate page-shell rendering, direct known-record lookup, bounded collection reads, and deferred loading of large document content. Sub-millisecond physical storage or network I/O is not guaranteed.

## 29. Verification and acceptance checklist

The following checks distinguish source-level implementation from runtime acceptance.

| Area | Source-level evidence | Required runtime / acceptance check |
|---|---|---|
| Google sign-in | Sign-in and callback routes; browser auth provider | First sign-in, refresh, return, sign-out, expiry |
| Local Folder | Browser storage adapter and permission handling | Grant, refresh, reopen, revoke/reselect permission |
| Google Drive | OAuth and Drive provider implementation | Connect, create/update/read, token expiry, reconnect |
| Canonical CRUD | Shelf ownership, version tokens, lease lifecycle | Create/update/delete conflicts and concurrent tabs |
| Paging | Bounded catalog/page operations | Large datasets, newest-first ordering, load more |
| Career documents | Viewer and version workflow | Upload, replace, save, reopen historical version |
| Finance OCR | OCR/review and finance workflows | Validate merchant, date, line items, taxes, totals |
| Health import | Template-based import and person assignment | Verify values, units, dates, person association |
| Purpose validation | Shared destination assessment | Correct destination, mismatch rejection, ambiguous confirmation |
| Task Center | Task lifecycle, progress, result/history UI | Success, failure, interruption, retry from source |
| Exception Reports | Report builder and exports | Check findings against known test records; confirm no mutation |
| Insights | Browser-generated report views | Validate totals against source records |
| Reminders | Persistent schedules and optional browser alerts | Browser open/closed, permission denied/granted |
| Creator | Authoring, validation, signing, publishing source | Windows desktop workflow and GitHub target verification |
| AdSense | Meta tag, ads.txt, isolated prototype | Approval, consent, public placement, no private-screen requests |
| Responsive UI | Responsive component styles | Desktop, tablet, and phone viewport checks |

Automated CI builds, unit tests, and JavaScript syntax checks are useful evidence, but they do not replace the runtime checks above. Do not mark browser/provider acceptance as passed unless it has actually been exercised.

## 30. Explicit exclusions and non-claims

The current product must not be described as providing the following unless a later implementation and verification record changes the status:

- Guaranteed sub-millisecond disk or network I/O.
- Guaranteed reminder delivery while the browser is closed.
- A hosted ProfessionalHub Web API persistence service.
- Automatic synchronization or automatic data transfer between Local Folder, Google Drive, IndexedDB, and localStorage.
- Distributed cross-device locking.
- Automatic conversion or migration of old record layouts.
- Automatic ingestion of all private records into persistent AI/RAG.
- AI execution of arbitrary business actions.
- A Microsoft Power BI service connection.
- Automatic LinkedIn publishing merely because post preparation exists.
- Guaranteed job-provider availability or unrestricted quotas.
- Medical diagnosis or treatment advice.
- Bank/payment processing or independently confirmed settlements.
- Active AdSense ad serving or Google approval based solely on the publisher meta tag and `ads.txt`.
- Encryption of signed website configuration; signing proves integrity/origin, not confidentiality.
- Retention of original uploaded files in Task Center history.

## 31. Repository source map

Paths are relative to `SmnticEdtn-II` unless otherwise stated.

| Area | Source location |
|---|---|
| Web application | `src/Apps/WebApp` |
| Candidate exam simulator and certificate pages | `src/Apps/WebApp/Pages/Exams` |
| Task Center | `src/Apps/WebApp/Pages/TaskCenter.razor` |
| Exception Reports | `src/Apps/WebApp/Pages/ExceptionReports.razor` |
| Settings | `src/Apps/WebApp/Pages/Settings.razor` |
| Configuration | `src/Apps/WebApp/Pages/Configuration.razor` |
| Data-source settings | `src/Apps/WebApp/Pages/StorageSettings.razor` |
| Career workspace | `src/Apps/WebApp/Pages/CareerWorkspace.razor` |
| Finance | `src/Apps/WebApp/Pages/IncomeExpenses.razor` |
| Health | `src/Apps/WebApp/Pages/MedicalRecords.razor` |
| Insights | `src/Apps/WebApp/Pages/Insights.razor` |
| Creator | `src/Apps/Creator` |
| Creator configuration signing | `src/Apps/Creator/Services/ConfigurationSigningService.cs` and `Views/ConfigurationSigningView.axaml` |
| Creator GitHub publishing | `src/Apps/Creator/Services/GitHubPublisher.cs` |
| Canonical YAML infrastructure | `src/Dependencies/ProfessionalHub/CanonicalInfrastructure.Yaml` |
| Canonical workspace contracts | `src/Dependencies/ProfessionalHub/CanonicalWorkspace` |
| Advertising prototype | `src/Dependencies/ProfessionalHub/ProfessionalHub.Advertising` |
| AI components | `src/Dependencies/ProfessionalHub/ProfessionalHub.AI.*` and related worker projects |
| Exam authoring/simulation | `src/Dependencies/OpenExam` |
| Agent and retrieval components | `src/Dependencies/OmniFlow` |
| Tests | `src/Tests` |
| Architecture references | `docs/Architecture` |
| Feature backlog | `docs/Features/IMPLEMENTATION-BACKLOG.md` |

---

## Change control

This catalogue is a description of the implementation reviewed on the stated branch and date. When a feature changes, update the relevant section, status, acceptance checklist, and source map together. Record incomplete browser/provider verification explicitly rather than promoting source presence to full acceptance.

**Branch restriction for this documentation update:** changes are intended only for `completion/professionalhub-final`. No change, merge, or deployment to `main` is authorized by this document.
