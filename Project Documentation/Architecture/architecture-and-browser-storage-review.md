# Architecture and Browser Storage Review

Review date: 2026-12-12  
Repository: `nagendrakumarb/ProfessionalHub`  
Published application: https://professionalhub.co.in  
Current integration target: `main`

## 1. Application topology

ProfessionalHub is split into a static browser application and a Windows desktop authoring tool:

- **WebApp** — Blazor WebAssembly, hosted as a static Progressive Web App on GitHub Pages.
- **Creator** — Windows desktop application built with Avalonia; used to author, validate, export, sign configuration, and publish exam content.
- **Dependencies** — canonical workspace and YAML infrastructure, ProfessionalHub domain and AI packages, OmniFlow agent/RAG components, and OpenExam authoring/simulation libraries.
- **Tests** — automated tests for canonical storage, import behavior, exam authoring/simulation, and agent/RAG components.

The WebApp does not rely on a hosted ProfessionalHub Web API for durable application records. Network integrations (Google sign-in/Drive, Gmail, job providers, and configured model endpoints) remain external browser connections.

## 2. Canonical Return Architecture

Feature records use canonical YAML entities and a single owner per entity shelf. The shelf owner is responsible for direct lookup, checkout leases, version-checked return, create/delete operations where exposed, and read-only paged catalog access.

Logical paths use `{Module}/{Entity}/{Id}.yaml`. Canonical metadata stores module, entity folder, stable entity ID, and last-modified UTC information. IDs are escaped as a single path segment.

The registered shelves cover Settings feature configuration; Import templates and mappers; Communications settings; Reminders; Directory people; Stock items; Vault entries, reminder state and audit; Health prescriptions, medical records and family members; Notes quick captures; Finance financial-year options, transactions, contributors and settlements; Exams library, attempts, certificates and schedules; Career resume analyses, applications and career documents.

### Record lifecycle

1. A list/catalog identifies a record and its stable ID.
2. The owning shelf performs direct Locate or Checkout.
3. Checkout supplies an isolated working copy and observed version token.
4. Save uses Return with the same entity identity and expected version token.
5. A version conflict is surfaced rather than silently overwriting another update.
6. Cancel/disposal releases the lease without writing.

Cross-module readers use the owning module's read-only catalog or explicit contract. They do not directly mutate another module's canonical records.

## 3. Browser storage providers

The browser adapter supports the following provider choices:

| Provider | Purpose | Important behavior |
|---|---|---|
| Local Folder | User-selected YAML folder via File System Access API | Browser permission is required; access may need to be reselected after a session ends |
| Google Drive | OAuth-authorized remote file storage | Access may need reconnection; cached file IDs target existing files for updates |
| IndexedDB | Browser-local fallback | Data remains within the browser profile/device unless separately exported or backed up |
| localStorage | Last-resort browser-local fallback | Limited browser storage; not a cloud synchronization service |

Google sign-in and Data Source connection are separate. Authentication identifies the user; choosing Local Folder or Google Drive grants a distinct storage permission. A provider change does not automatically copy or synchronize records from the previous provider.

IndexedDB uses transaction-based compare-and-swap writes. Local Folder and Google Drive coordinate same-origin write/delete sequences with Web Locks where supported. These mechanisms do not create a distributed lock across devices or independent browsers.

## 4. Bounded reads, indexing, and performance

- Initial views request bounded pages rather than loading entire shelves before rendering.
- Lists and history panels generally show newest records first and provide load-more behavior.
- Known-record lookup reads a deterministic path instead of enumerating the shelf.
- Finance and Health month views use month-to-ID indexes and load only records for the selected month.
- Career document content is loaded when a viewer is opened; the overview works from record metadata.
- Dashboard, task history, reminder history, and other growing lists use bounded/paged reads.
- Full report and export operations can traverse the collection in bounded page batches.

A fast page shell does not imply instant physical I/O. Local file access, IndexedDB, and Google Drive are subject to device/browser/network latency and permission checks. There is no sub-millisecond physical storage guarantee.

## 5. Imports and document processing

The shared spreadsheet import experience is used by the supported feature areas. It validates file type, reads supported formats, matches saved templates/mappers, and provides a review path before data is saved.

Supported formats across the application include PDF, DOC/DOCX, XLS/XLSX, CSV, TXT, and common image formats, subject to each feature's accepted types. Browser-side Rust/WebAssembly OCR workers support image/PDF extraction paths without requiring a Python OCR service or an Ollama installation.

Imported content is not treated as trusted final data. The user reviews extracted values and validation feedback before saving. Finance bill review includes line items and reconciliation against the printed total. Medical and other structured imports require compatible saved templates.

## 6. Task Center and Exception Reports

Task Center tracks queued, pending, running, completed, failed, or interrupted file-processing work, including progress and result review where available. It supports refresh, paged history, source-feature navigation, and history clearing while preserving active work.

Exception Reports are a separate analysis feature. They inspect records already stored in the selected Data Source, allow the user to choose record areas and checks, group/filter/sort findings, save report definitions and severity alert rules, and export CSV/JSON or print results. Running a report does not modify source records.

## 7. Session and browser-local state

Values that represent browser permission, ephemeral state, or cache are not automatically canonical feature records:

- OAuth nonce and short-lived authentication state remain session-scoped.
- File System Access handles are stored in IndexedDB as browser permission handles.
- Notification permission and device-level notification suppression are browser-local.
- Forecast/connectivity caches are disposable.
- Worker progress is runtime state; persisted task history/outcomes are handled separately.
- Vault proof media uses a dedicated media storage area. Do not assume that media has the same cross-provider behavior as canonical YAML entities.

These values must not be silently copied to another provider or removed during unrelated record operations.

## 8. User experience and application services

- Grouped primary navigation connects Dashboard, career, learning, and personal workspaces.
- Personal Workspace provides a unified overview and opens specialist modules without duplicating their record rules.
- Specialist screens provide a return path to the personal workspace or dashboard where appropriate.
- Contextual help is provided at screen, group, or field level without requiring a help icon beside every input.
- Shared toast notifications and global progress UI provide consistent feedback for application operations.
- Settings separate general preferences, Data & Features, configuration, connectivity, viewer loading, and appearance controls.
- Appearance supports a coordinated theme plus separately controlled accent, foreground, and background colours.

## 9. Creator and publishing

Creator is a Windows/Avalonia desktop application for exam authoring and publication. It supports exam file creation/open/save, JSON/XML import/export, PDF export, section and question editing, preview, validation, undo/redo, theme selection, and GitHub publishing.

The owner signing key is protected for the Windows account using DPAPI. The private key is not uploaded with the website. Creator can export the public key and sign a readable website `appsettings.json` to produce a signed configuration file. Signing provides authenticity/integrity; it does not encrypt the configuration values.

## 10. Advertising and AdSense boundary

The Advertising project is isolated from the core WebApp and remains an inactive prototype. Current published compliance elements are:

- AdSense publisher verification meta tag for `ca-pub-8487728962349258`.
- `/ads.txt` publisher declaration.
- No global AdSense loader in the WebApp shell.

No visible ad serving is enabled. The full Creator → Web Settings → Advertising control workflow is not yet a completed user-facing feature. Any future advertising must be opt-in and restricted to eligible public editorial pages; private application screens, dashboards, forms, and personal records must not load advertising scripts or slots. Meta-tag and `ads.txt` presence do not equal Google approval.

## 11. Verification and known boundaries

The repository CI checks build the Creator and WebApp projects, run automated tests, and validate JavaScript syntax. Canonical tests cover path construction, serialization, version conflicts, lease lifecycle, direct lookup, and bounded reads.

The following require runtime/browser verification rather than source inspection alone:

- Local Folder permission persistence and re-selection across supported browsers.
- Google Drive OAuth reconnection and file operations.
- Cross-device behavior and any provider-specific media storage.
- Browser notification behavior while open and after reopening.
- Actual performance under realistic collection sizes and network conditions.
- Live deployment content and AdSense crawler recognition.

No old-data migration/conversion, sample data seeding, Web API persistence host, distributed cross-device lock, or guarantee of background processing after the browser closes is part of the current deployment design.
