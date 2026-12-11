# Architecture and Browser Storage Review

Date: 2026-12-06  
Working branch: `completion/professionalhub-final`

## Canonical Return Architecture

ProfessionalHub feature records use the Canonical Return Architecture as their native data model. The design is not a layer beside the feature architecture: each registered feature shelf has one dedicated `CanonicalShelfHome<T>` owner.

The owner exposes direct Locate, isolated Checkout, version-checked Return, ReleaseWithoutChanges, Create, Delete, and a read-only paged catalog. Feature pages and services use the shelf's contract. Cross-module readers consume the owning module's catalog rather than reading another module's storage directly.

Canonical entity paths use `{Module}/{Entity}/{Id}.yaml`. Entity IDs are escaped as one path segment, including composite keys. Each YAML entity file contains canonical identity and version metadata alongside its record.

No old-data copying, importing, conversion, automatic reconstruction, or sample-data seeding is performed.

## Registered entity shelves

Dedicated shelf owners are registered for:

- Career documents and resume analysis.
- Directory people.
- Stock items.
- Vault entries and vault reminder state.
- Health prescriptions, medical records, and family members.
- Finance transactions, contributors, and settlements.
- Sticky reminders and quick captures.
- Exam library entries, attempts, certificates, and scheduled exams.

Finance and Medical month views use a month-to-ID index. Month reads resolve only the IDs for the requested month and read those records directly. Month saves update or delete only affected records.

The job application ledger uses per-record reads and writes; list and export paths page through the collection. Report and export consumers use bounded catalog pages.

## Storage providers

The browser-side storage provider supports:

- Local Folder YAML through the File System Access API.
- Google Drive through OAuth and Drive file operations.
- IndexedDB as the browser-local fallback.
- localStorage as the last-resort fallback.

Google Drive updates use cached file IDs to update existing files. IndexedDB uses transaction-based compare-and-swap writes. Local Folder and Google Drive coordinate same-origin write/delete sequences with Web Locks where available. These controls do not provide cross-device distributed locking.

GitHub Pages remains a static Blazor WebAssembly deployment. No Web API persistence is introduced.

## Performance behavior

- Initial feature shells render without waiting for complete collection reads.
- Feature lists request bounded pages; supporting data can continue loading after first render.
- Known-record lookup reads one deterministic path and does not enumerate a collection.
- Finance and Medical month views use indexed IDs rather than scanning all records.
- Reports and explicit exports can read complete collections through bounded page batches.

A page shell can render immediately. Physical storage access still depends on the selected provider, device, browser permissions, and network latency; sub-millisecond disk or Google Drive I/O is not a realistic guarantee.

The architecture test suite checks deterministic paths, escaped IDs, YAML envelope/date round trips, optimistic conflicts, bounded page reads, and one-read direct lookup as shelf size grows. The test workflow also runs JavaScript syntax validation. Browser-level timings must be measured in a real browser and are not inferred from source-level tests.

## Browser-local state and access metadata

Some browser storage is intentionally not a canonical feature record:

- OAuth nonce and short-lived sign-in material remain in session storage.
- File System Access handles remain in IndexedDB because they are browser permission handles, not user records.
- Notification permission and device-level delivery suppression may remain browser-local.
- Forecast and connectivity caches are disposable; durable preferences belong in user configuration.
- Vault proof bytes currently use the browser's vault-media storage area and need provider-specific review if cross-device file storage is required.
- Task execution progress is browser-worker state; durable task outcomes should be represented by canonical task records.

These values must not be silently copied into another provider or deleted as a side effect of the CRA implementation.

## Deployment and repository constraints

- Static Blazor WebAssembly / GitHub Pages remains the deployment target.
- No Web API based persistence.
- Keep Local Folder and Google Drive support.
- Work only on `completion/professionalhub-final`; keep `main` untouched.
- Do not add sample data or code that copies or converts old data.
