# Professional Hub — Consolidated Completion Backlog

Updated: 2026-12-05  
Working branch: `completion/professionalhub-final`  
Scope: final consolidated list from the earlier missing-items review and the latest assigned context.

## Implemented in the current branch (verification status is stated separately)

- [x] Canonical YAML record model, storage abstraction, YAML serializer separation, stable record paths, optimistic version checks, and the Career Workspace canonical-home integration.
- [x] Audit the existing browser `canonicalCollections` registry: core feature arrays and monthly Finance/Medical records already persist as individual YAML records with version checks, even where the UI still calls collection-shaped `SessionYamlStore` APIs. Documented in `architecture-and-browser-storage-review.md`.
- [x] Local Folder and Google Drive storage adapters remain available.
- [x] Canonical collection page API with newest-first ordering; IndexedDB uses a `prefixModified` index; Local Folder uses a cached filename/modified-time listing and reads only selected YAML files; Google Drive uses Drive page tokens.
- [x] Progressive page-size setting and page loading in Task Center and the named viewer areas already changed in this branch (Dashboard records, Applied Jobs, Exception Reports task failures, Reminder History, and Vault audit).
- [x] Career Workspace document-key listing with selected-document content reads; browser state startup was changed to avoid loading all state files.
- [x] Initial exception rule builder and CSV/JSON/print output; Task Center failed/interrupted operations are displayed separately.
- [x] Import review drag/drop foundation and unified Task Center handoff changes; OCR preview uses a preview correlation ID to avoid intentionally creating a second Task Center task.
- [x] Existing theme selection is preserved. The separate full-application-background switch is present in Data Source Settings; the theme CSS applies palette tokens to application surfaces. Additional app-shell, navigation, Radzen overlay, dialog, form, spreadsheet, and card surface coverage was added.
- [x] Product heading caption refined to **“ORGANIZE YOUR FOLDERS · MAKE YOUR DATA WORK”**.
- [x] Google Drive child-page cache invalidation helper corrected and centralized; canonical page tokens are invalidated when records are written.

## Still outstanding — implementation required

### 1. Application-wide Canonical Record Architecture
- [ ] Complete the inventory of every feature page and service that uses `SessionYamlStore`, distinguishing registered per-record canonical collections from plain YAML documents and unregistered collections.
- [ ] Move remaining feature workflows to explicit per-record checkout/return semantics using `CanonicalCollectionStore` or `ICanonicalHome` as appropriate. Use `CanonicalComponentBase` or an equivalent scoped workflow where leases must be tracked and released; do not add redundant lease layers over existing version-checked canonical writes.
- [ ] Cover list, detail, editor, grid, autosave, bulk update, delete, and navigation/disposal paths. Do not leave collection-level read/modify/write flows that can overwrite unrelated concurrent edits.
- [ ] Preserve the current YAML files and user data. No Web API persistence, no destructive migration, no compatibility rewrite, and no sample data.
- [ ] Review login/logout, account switching, storage provider switching, Google Drive reauthorization, tab/window concurrency, and session teardown as one lifecycle.

### 2. Real paging and viewer behavior
- [ ] Audit every remaining viewer/list/grid path for eager full-collection reads. Convert read-only paths to page-at-a-time access; separately design safe editing/autosave paths.
- [x] Keep the IndexedDB page index and add a lightweight `ph-canonical-meta:` sidecar for localStorage fallback writes. Existing localStorage records without a sidecar are read once to derive metadata and receive a sidecar only; their YAML payloads are not rewritten.
- [ ] File System Access API does not provide server-side directory paging: retain the cached lightweight filename/modified-time index and fetch only the selected page's YAML. Test very large directories and cache invalidation.
- [x] Dashboard labels page-derived pass rate and average as recent metrics, and labels application counts as latest-record counts; total counts use the canonical page totals.
- [x] Applied Jobs includes an explicit Search all saved applications action that pages through the full history; quick filters are clearly labeled as applying to loaded records.
- [ ] Review Excel row caps, DOC/XLS legacy preview fidelity, DOCX/XLSX previews, print output, and download/export behavior.

### 3. Import, OCR, and Task Center
- [ ] Run the exact screenshot/input that produced **“18 to review”** through the actual UI in Strict and Medium modes. Verify that only genuinely missing/invalid values are flagged; never invent missing values.
- [ ] Browser-test repeated drag/drop (first, second, tenth and later drops), cancel, invalid target, occupied cell, duplicate drop, simulated model-update failure, save, and Task Center restore. Confirm source removal happens only after the spreadsheet model accepts the value.
- [ ] Verify OCR preview, edited OCR text, file upload, free-text input, multi-file selection, and prescription-medicines flow all create one reviewable Task Center task with source metadata retained.
- [ ] Verify that ignored/deleted source values remain excluded after restore and that the explicitly excluded Family Members, Health Records, and Record History screens are unchanged.
- [ ] Verify all save-readiness rules, required fields, invalid values, and failure recovery against the actual spreadsheet component and persistence model.

### 4. Exception reporting
- [ ] Complete the query builder and report experience for ingestion, parsing, validation, lease lifecycle, storage, provider, conflict, and persistence exceptions—not only Task Center failures and saved-record metric rules.
- [x] Add filter/group/sort, severity, lookback, comparisons, ranking, alerting, persisted rules, report preview, and filtered export coverage.
- [x] Add focused tests for report severity/entity filters, grouping, sorting, and alert family/minimum-severity matching.
- [x] Test task failure classification across ingestion, parsing, validation, lease lifecycle, provider, conflict, persistence, storage, and general processing families.
- [x] Populate previous-period Finance and prior-measurement Medical values so rise/fall exception operators evaluate actual changes rather than always returning no match; add calculation tests.
- [ ] Add tests for each exception family, operators, boundary conditions, and export format. Keep runtime task failures distinguishable from domain/data exceptions.

### 5. Editor and workspace
- [ ] Reproduce the reported mouse/caret movement issue. Inspect pointer handlers, scroll containers, pointer capture, zoom, editor focus, and browser behavior before attributing it to Visual Studio 2026.
- [ ] Verify Career Workspace visually in a real browser at desktop and narrow widths: loading, paging, empty/error states, preview, print, and navigation.
- [ ] Confirm Monaco/editor behavior is preserved while theme surface colors are applied around it.

### 6. Theme and product identity
- [x] Keep the current theme picker and selected palette behavior unchanged.
- [x] Keep the separate page-background/workbench switch and expand surface-token coverage without replacing the existing theme system.
- [x] Add the product promise caption to the application heading: **“ORGANIZE YOUR FOLDERS · MAKE YOUR DATA WORK”**.
- [ ] Perform browser visual checks across light, dark, high-contrast, and editor-inspired palettes, with the workbench switch both on and off. Check body, header, navigation, menus, panels, cards, dialogs, inputs, controls, tables, spreadsheet and responsive layout.

## Build and verification gates

- [ ] Run the full .NET build using the repository's supported SDK/toolchain and record the exact command and result. Do not add project configuration changes solely to suppress unrelated environment diagnostics.
- [ ] Review the existing NuGet vulnerability advisories, including `System.Security.Cryptography.Pkcs 8.0.1`; determine safe compatible updates and test them rather than blindly upgrading transitive packages.
- [ ] Run automated C# tests, JavaScript syntax/behavior tests, and browser integration tests for Local Folder and Google Drive.
- [ ] Record which checks were actually run. Do not claim browser verification, full build success, or completed application-wide CRA without evidence.
- [ ] Deliver a changed/new-file-only ZIP with repository-relative paths and a complete file list after the implementation pass is stable.


### Confirmed legacy collection-store call sites from branch source audit

The following call sites were inspected on `assistant/professionalhub-import-fix-01`. This is a concrete migration inventory, not a claim that the list is exhaustive:

| Feature/page | Existing collection or settings access observed | Migration concern |
| --- | --- | --- |
| `Directory.razor` and dependent pages | Migrated to `Directory/People/{id}.yaml`; finance, medical, vault, and stock readers/synchronizers use the same canonical collection | Inspected pages no longer read or write the legacy `people-directory.yaml` collection directly. The existing collection data remains untouched by the migration check. |
| `QuickCapture.razor` | Migrated to `Notes/Captures/{id}.yaml` | The existing `quick-capture.yaml` collection API is checked once through the additive migration marker; existing canonical records are not overwritten; edits and row deletion are per-record and version checked. |
| `Reminders.razor` | Migrated to `Reminders/Sticky/{id}.yaml`; finance-generated reminder synchronization uses the same per-record store | The existing `sticky-reminders.yaml` collection API is checked once through the additive migration marker; existing canonical records are not overwritten. Changed notes are saved individually with optimistic versions. |
| `MedicalRecords.razor` | Prescriptions migrated to `Health/Prescriptions/{id}.yaml`; medical visits remain on the existing monthly canonical collection API; People synchronization uses `Directory/People` | Prescription edits/imports are per-record; medical visit monthly storage remains handled by the existing canonical collection adapter. |
| `Vault.razor` | Migrated to `Vault/Entries/{id}.yaml` and `Vault/ReminderState/{encoded-key}.yaml`; People reads use `Directory/People` | Vault record and reminder-state writes are per-record and version checked; Stock reads the same Vault entries. Audit remains on the existing canonical collection/page viewer path. |
| `Stock.razor` | Migrated to `Stock/Items/{id}.yaml`; reads canonical People, Vault, and Prescription collections | Insights reads the same Stock collection; edits and deletes are per-record with optimistic versions. |
| `IncomeExpenses.razor` | Reads storage configuration and people directory; uses monthly finance records through the personal-records service | Preserve month partitioning and shared directory consistency. |
| `Insights.razor` | Reads finance, stock, medical, and resume-analysis collections | Read-side summaries must page or aggregate without silently treating one page as the whole dataset. |
| `Dashboard.razor` | Uses canonical paged reads for attempts, certificates, and analyses | Validate page-scoped summary semantics and owner filtering. |
| `Configuration.razor` / `Communications.razor` | Reads/writes spreadsheet templates, template mappers, and communication settings | Settings documents are distinct from user record collections; retain atomic document updates and avoid unnecessary record-model conversion. |

**Migration order:** Quick Capture, Sticky Reminders, People Directory, Stock items, Vault entries and reminder states, and Prescription medicines are migrated. Medical visits and Finance transactions already use the browser's canonical monthly collection API. Continue with the remaining feature families, lease lifecycle integration, and read-side Insights/Dashboard reconciliation. Do not delete or rewrite legacy YAML collections during migration. Use create-if-absent canonical copies, stable IDs, versioned checkout/return, and explicit conflict handling; retain the original collection until a separately verified compatibility/retirement decision.

## Non-negotiable constraints

- Static Blazor WebAssembly / GitHub Pages remains the deployment target.
- **No Web API based persistence.**
- Keep Local Folder and Google Drive support.
- No sample data, no OS-specific behavior, no destructive data migration, and no deletion of user data as a side effect.
- Do not merge to `main`, deploy, or trigger GitHub Pages deployment as part of this branch work.


## Files-only branch review — 2026-12-06

Reviewed `assistant/professionalhub-fixes-files-only` against both `main` and the current final branch. Its apparent 295 deletions are treated as packaging/branch-scope artifacts, not requested project deletions. Do not merge the branch wholesale.

- [x] `Applications.razor`: full-history search is already present in the final branch; the files-only copy is byte-for-byte identical.
- [x] `ExceptionReports.razor`: saved report-rule presets (save/load/reuse through `user-preferences.yaml`) are already present in the final branch. The files-only copy is an older, smaller implementation and must not replace the final-branch version.
- [x] `MainLayout.razor`: identical to the final branch; no additional startup change to import.
- [x] `CareerWorkspace.razor`: identical to the final branch. The files-only proposal removes CSV upload/preview support and is not to be imported.
- [x] `CareerWorkspace.razor.css`: identical to the final branch; no additional styling change to import.
- [x] `SpreadsheetImportStudio.razor`: the final branch retains the larger import-fix implementation (77,849 bytes) versus the files-only version (66,626 bytes). Keep the final-branch implementation; do not replace it with the older file.
- [x] No files-only branch changes need to be merged into the final branch after this comparison. The relevant useful functionality is already present in the final branch.

**Verification still required:** test full-history application search against a large saved history; save/reload/reuse exception-rule presets across a refresh and confirm they persist in the selected Data Source; run spreadsheet import regression tests, including pasted Item/Amount text, drag/drop, OCR handoff, and CSV/Excel paths. These are verification tasks, not reasons to replace the current files.


## Execution log — 2026-12-06

- [x] Started implementation on `completion/professionalhub-final`.
- [x] Optimized IndexedDB canonical-file enumeration in `wwwroot/js/session-folder.js`: `listCanonicalYaml` now uses an IndexedDB primary-key cursor rather than `getAll()`, so listing a collection no longer materializes every YAML payload merely to obtain file paths. Selected YAML records are still read separately by the paging/read paths.
- [ ] Run JavaScript syntax checks and targeted browser tests for IndexedDB key enumeration, account-prefix isolation, folder-prefix filtering, localStorage fallback, and Local Folder/Google Drive behavior.
- [ ] Continue the remaining audit and implementation items below. This change is implemented in source but is not yet marked verified.
