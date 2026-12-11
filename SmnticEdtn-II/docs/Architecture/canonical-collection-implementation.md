# Canonical collection implementation

## Purpose and design

ProfessionalHub uses the Canonical Return Architecture (CRA) as the native record model for its browser application. CRA is the record ownership and lifecycle contract used by feature modules; it is not an extra persistence layer placed beside feature-specific storage.

The implementation is designed for fresh canonical feature development. It does not silently copy, convert, reconstruct, seed, or migrate records from earlier storage layouts. Selecting a different Data Source does not automatically transfer data between providers.

## Canonical entity format and paths

- Canonical entity files use YAML serialization and carry canonical metadata with the feature record.
- The logical path convention is `{Module}/{Entity}/{Id}.yaml`.
- The entity ID is escaped as one path segment so composite IDs remain deterministic and cannot introduce path traversal.
- Canonical metadata records the module, entity folder, entity ID, and last-modified UTC value.
- Storage providers return version tokens used for optimistic concurrency checks.

## Shelf ownership contract

Each registered entity shelf has one dedicated `CanonicalShelfHome<T>` owner (or the specialized `CareerDocumentHome`). The owner is the authoritative record-level entry point and provides the applicable contracts:

- **Locate** — direct lookup by canonical entity ID.
- **Checkout** — return an isolated working record copy together with the observed storage version token and a lease.
- **Return** — validate identity, write with the expected version token, report success/conflict, and release the lease.
- **ReleaseWithoutChanges** — cancel the edit and release the lease without writing.
- **Create** — create a new canonical entity through its owning shelf.
- **Delete** — delete by stable ID using the expected version token where the shelf exposes deletion.
- **Read-only catalog** — expose paged collection reads to list views, dashboards, reports, and cross-module consumers.

The lease belongs to its issuing shelf. A released, unknown, or foreign lease cannot be returned. Entity identity cannot be changed during checkout. A conflict is reported instead of silently overwriting a newer version.

Feature components derive from or use the canonical component lifecycle support where applicable. Outstanding leases are released on cancellation/disposal. Cross-module consumers do not write another module's entities directly.

## Registered canonical shelves

The WebApp registrations include the following canonical feature data:

| Module | Entity shelf / purpose |
|---|---|
| Settings | Feature configuration and enabled data categories |
| Import | Spreadsheet import templates and template mappers |
| Communications | Communication settings |
| Reminders | Sticky reminder schedules and reminder records |
| Directory | People and address-book records |
| Stock | Household stock items |
| Vault | Vault entries, reminder state, and audit entries |
| Health | Prescription medicines, medical records, and family members |
| Notes | Quick-capture records |
| Finance | Financial-year options, transactions, contributors, and payment settlements |
| Exams | Exam library entries, attempts, certificates, and scheduled examinations |
| Career | Resume-analysis history, applied-job records, and career documents |

The exact contract interfaces registered for an entity depend on its operations. A shelf can expose create, delete, and catalog contracts independently; do not assume every shelf exposes every mutation interface.

## Storage provider boundary

The WebApp uses `BrowserCanonicalStorageProvider` as the browser-side bridge to the canonical storage JavaScript adapter. The adapter routes canonical YAML reads/writes/list/page operations to the currently selected provider.

Supported provider paths are:

1. **Local Folder YAML** through the File System Access API, when the browser supports it and the user has granted/reselected access.
2. **Google Drive** through the signed-in OAuth connection and Drive file operations.
3. **IndexedDB** for browser-local fallback storage.
4. **localStorage** as the last-resort browser-local fallback.

Provider selection is explicit. Providers are not automatically synchronized with one another. A source change does not automatically move or copy the user's records. Google Drive writes retain cached file IDs to update existing files rather than creating a new file for every edit.

## Bounded reads and query behavior

- Feature lists and dashboard panels request bounded pages instead of deserializing every entity before first render.
- Lists generally present newest records first and expose load-more behavior for older pages.
- Supporting collections can continue loading after the initial view or when the user explicitly requests more.
- Finance and Health month views use month-to-ID indexes and read the records for the selected month instead of scanning the entire shelf.
- Direct lookup reads one deterministic canonical path; it does not enumerate a collection.
- Cross-feature views consume read-only catalog pages or explicit owning-module contracts.
- Reports and explicit exports can process all records through bounded page batches.

The application can render a page shell before all physical storage work completes. Local disk and Google Drive operations still depend on browser permissions, device performance, and network latency. Sub-millisecond physical storage I/O is not promised.

## Inputs, operations, and outputs

| Operation | Input | Output / guarantee |
|---|---|---|
| Locate | Stable canonical entity ID | Record or not-found result; direct path read |
| Checkout | Entity ID and optional borrower identity | Isolated record copy, observed version token, scoped lease |
| Return | Active lease and updated record | Version-checked write result; conflict is explicit; lease released |
| Release without changes | Active lease | Lease released without a write |
| Create | New entity with stable ID | Canonical entity written by its owner |
| Delete | Stable ID and expected version token | Version-aware deletion where supported |
| Catalog page | Offset/limit and optional filter boundary | Bounded page, total/continuation metadata as supplied |
| Month query | Year/month and month index | Only IDs/records associated with that month |
| Report/export | Selected domain and query | Bounded page batches; output is report/export data |

## Browser-local state that is not a canonical feature record

Some values are intentionally browser-scoped because they represent browser permissions, ephemeral work, or disposable cache state rather than durable business entities:

- OAuth nonce and short-lived sign-in material are session state.
- File System Access handles are held in IndexedDB because they are browser permission handles.
- Notification permission and device-level delivery suppression are browser-local.
- Forecast and connectivity caches are disposable.
- Task execution progress is worker/browser runtime state; durable task outcomes and history are stored separately where the feature persists them.
- Vault proof bytes use the vault media storage area; cross-device media behavior remains provider-specific and should not be assumed to be identical to canonical YAML record synchronization.

Do not silently copy these browser-scoped values to another provider or delete them as a side effect of canonical record work.

## Verification

The ProfessionalHub canonical test suite covers deterministic paths, escaped IDs, YAML envelope and date round-trips, version conflict handling, checkout lease lifecycle, direct lookup behavior, and bounded collection paging. The CI workflow also performs application builds, automated tests, and JavaScript syntax validation.

Source-level tests do not prove real-browser timing, provider permissions, cross-device behavior, or a successful Google Drive session. Those require browser-level checks with the selected provider and test account.

## Deployment constraints

- The WebApp is a static Blazor WebAssembly application deployed through GitHub Pages.
- No hosted Web API persistence service is required.
- Keep Local Folder and Google Drive as explicit user-selected providers.
- Do not add sample-data seeding or automatic old-layout conversion.
- Do not claim provider synchronization, cross-device locking, or sub-millisecond storage latency unless separately implemented and verified.
