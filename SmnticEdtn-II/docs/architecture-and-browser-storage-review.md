# Architecture and Browser Storage Review

Date: 2026-11-30

## Canonical Return Architecture specification

The specification proposes one durable canonical home per entity, stable entity IDs and versions, explicit checkout/return leases, module contracts, and interchangeable local-folder/Google-Drive adapters. The app already has a selected YAML data source through `SessionYamlStore`, but many established Blazor pages load and save whole module collections directly. Converting every record to a per-entity lease now would touch most pages, existing YAML layouts, autosave and offline flows. That is not a clean, low-risk refactor. Keep the selected YAML source as the canonical home for feature records and adopt the spec incrementally when a feature is next changed: introduce module-level repositories behind existing page contracts, then migrate one entity family at a time with backward-compatible readers. Do not dual-write or rewrite existing files as part of this review.

## Browser storage inventory

### Authentication and access metadata

- `sessionStorage`: active Google identity, short-lived Google credential during sign-in, and OAuth nonce. These are sign-in/session values and should remain short-lived.
- `localStorage`: remembered identity and the automatic sign-in preference. These are persistent sign-in conveniences and should be cleared on sign-out.
- `localStorage`: a browser-local account list/verifier used by the optional local-only sign-in screen. This is authentication data, but it is separate from Google sign-in and does not provide server-backed identity.
- IndexedDB `professionalhub-folder-access`: a per-account File System Access handle/access mapping. This stores no feature records, but is necessary to reconnect the chosen folder after refresh. It is access metadata, not login state.

### User content and operational state currently in browser storage

- IndexedDB `professionalhub-vault-media`: encrypted personal-vault proof file bytes plus metadata. These do not sync across browsers and are not in the selected source.
- `localStorage` `ph.background-tasks.v1`: OCR task progress, interrupted-task history, and the latest extracted OCR results for reopen/review. OCR is browser-worker work and cannot resume after the tab closes; its final/interrupted status and result can be saved as task history.
- `localStorage` `ph.reminder-history.v1`: missed reminder occurrences; this is durable user history and should follow the selected YAML source.
- `localStorage` `ph.reminder-history.*`: memory-cue threshold/gap, cue last-shown timestamp, and history retention. These are user preferences/state and should be part of the selected configuration/data source.
- `localStorage` scheduler checkpoint (`ph.scheduler.lastRunUtc`): runtime reconciliation marker. It can be recomputed from scheduled entities and should not be a second source of truth.
- `localStorage` reminder/vault/stock alert deduplication keys (`ph.vault.alert:*`, `ph.stock.alert:*`): notification delivery markers. Keep transient per-browser only if duplicate suppression is intentionally device-scoped; otherwise move to durable occurrence state with the reminder entity.
- `localStorage` weather region/location and forecast cache (`ph.weather.*`): region is a preference; forecast is disposable cache. Store the region in the user configuration and keep forecast in memory/cache only.
- `localStorage` connectivity policy/mode/network state (`ph.connectivity.*`): preference plus ephemeral network status. Persist only the policy; derive current connectivity from the browser.

## Migration recommendation

1. Keep Google sign-in session material in session storage and its explicit remember-me identity preference in local storage. Do not put feature data or OAuth tokens in the selected data source.
2. Move reminders, missed occurrences, task history, weather region, reminder-cue preferences, and alert occurrence state to the selected YAML source. Derive scheduler checkpoints and live connectivity rather than persisting them as independent records.
3. Move vault proof bytes to files in the selected local folder or Google Drive, with only a file reference and metadata in YAML. Provide an export/migration path before deleting existing IndexedDB records.
4. Retain the folder handle mapping in IndexedDB because browsers do not provide a durable filesystem handle through ordinary YAML. Explain that it is a browser access pointer and may require permission again.
5. Migrate one storage family at a time with dual-read/import, explicit success verification, and rollback; do not silently erase user data. Google Drive and local-folder capabilities differ, so binary migration requires provider-specific handling.

This audit is not a migration: changing persistence without an import/rollback path could lose local-only reminder history and vault attachments.

## KrunchBox report patterns adapted to this app

The legacy specification is a retail reporting suite. Store ranking, sales-versus-budget, sell-through, supply-chain, product/store Pareto, and sales winner/loser reports require store, product hierarchy, inventory movement, sales, and budget facts that Professional Hub does not collect. Those reports are not copied literally. The transferable patterns are top-N ranking, time trends, contribution/share, threshold exceptions, and comparison over time. Insights now exposes domain-specific report focus choices using data actually present:

- Income & expenditure: net by category, monthly income versus expenditure, top expense categories, and outstanding contributor balances.
- Household stock: current quantity/low-stock gap and quantities by category.
- Personal Health Journal: recorded measurements and monthly visit/record counts.
- Resume analysis: recent ATS scores.

These reports reuse the app's selected YAML data source and existing chart/table presentation. They do not synthesize retail concepts such as sales or stock turnover from unrelated personal data.



## Completion status and tracked follow-up

This review is a foundation assessment, not a claim that application-wide CRA migration is complete. Career Workspace is the current per-record canonical-home integration; most feature pages still use `SessionYamlStore` collection reads/writes and have not yet been migrated to per-record checkout/return leases. The complete remaining work, acceptance criteria, product caption task, theme switch, and verification requirements are tracked in [IMPLEMENTATION-BACKLOG.md](IMPLEMENTATION-BACKLOG.md).

The following items remain open:
- application-wide CRA entity-family migration and lease lifecycle verification;
- full architecture dependency governance and fitness-test coverage;
- exception query-builder/report coverage for ingestion, validation, lease, and storage failures;
- browser visual verification of Career Workspace and DOC/XLS/print fidelity;
- manual execution of the exact “18 to review” import case;
- reproduction and diagnosis of the editor cursor/scroll issue;
- VS Code-style theme switch while preserving the current theme system;
- application heading caption/brand line. Proposed direction: “Organize your data. Structure your workspace. Shape what matters.”

No Web API based persistence is permitted. The static Blazor WebAssembly deployment and Local Folder / Google Drive storage adapters remain constraints.

## Canonical collection migration progress

Career Workspace remains the typed `ICanonicalHome<string, CareerDocument>` integration. In addition, the WebApp now has a reusable `CanonicalCollectionStore` for feature families that are being migrated from a single collection YAML file to one stable YAML file per record. Quick Capture, Sticky Reminders (including finance-generated reminders), People Directory, Stock items, Vault entries, Vault reminder states, and Prescription medicines now use this per-record store with additive first-use import markers and optimistic storage version tokens. Directory, finance, medical, vault, stock, and Insights consumers use the shared canonical namespaces. The store's envelope and paths match the browser's existing canonical collection reader, so it does not create a parallel namespace. The legacy collection data is left untouched.

File System Access API canonical write/delete sequences are coordinated across same-origin tabs with Web Locks where supported. IndexedDB retains transaction-based compare-and-swap writes. These controls reduce same-origin races; they do not provide cross-device distributed locking.

This is not yet an application-wide migration. Medical visit records and Finance transactions continue to use the existing monthly canonical collection APIs; remaining work is to review all other feature families, complete lease lifecycle integrations where required, and verify cross-module consistency. See [canonical collection migration](canonical-collection-migration.md) and [implementation backlog](IMPLEMENTATION-BACKLOG.md).

The IndexedDB fallback page index continues to use the `prefixModified` index. The last-resort localStorage mode now uses lightweight `ph-canonical-meta:` sidecars for new writes and lazily backfills metadata for older entries without rewriting their YAML payloads.

## Existing canonical collection coverage

The browser storage adapter's `canonicalCollections` registry already maps the core feature arrays (People, Vault entries/audit/media, Quick Capture, prescriptions, sticky reminders, scheduled exams, household stock, exam library/attempts/certificates, applied jobs, finance transactions/contributors/settlements, medical records/family members, import templates/mappers, resume analyses, background tasks, and missed-reminder history) to stable per-record YAML paths. `writeCanonicalCollection` reconciles collection-shaped UI payloads into individual record writes with version checks; it does not replace one monolithic YAML file. Monthly Finance and Medical records use that same per-record adapter through their month APIs.

The new `CanonicalCollectionStore` moves the migrated feature pages to explicit per-record load/save/delete calls and returns page-scoped version tokens. Remaining CRA work is therefore focused on auditing every registered/unregistered feature path, moving component workflows to explicit checkout/return lease management where required, and verifying account/provider/tab lifecycle behavior—not assuming that every existing `SessionYamlStore.WriteAsync` call performs a whole-file overwrite.
