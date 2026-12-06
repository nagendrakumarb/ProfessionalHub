# Canonical collection implementation

## Architecture

ProfessionalHub uses the Canonical Return Architecture as its native data architecture. This is fresh feature development: the application does not copy, import, convert, or recreate records from older storage layouts.

Each feature shelf has a dedicated `CanonicalShelfHome<T>` instance registered as its sole record-level storage owner. The owner exposes:

- `Locate` — deterministic direct lookup by canonical entity ID.
- `Checkout` — an isolated working copy with the observed version token.
- `Return` — optimistic version-checked write and automatic lease release.
- `ReleaseWithoutChanges` — cancel/dispose without writing.
- Create and delete operations owned by the same shelf.
- A read-only paged catalog contract for list views and report consumers.

Canonical entity paths follow `{Module}/{Entity}/{Id}.yaml`. Entity IDs are URL-escaped as one path segment, so composite keys remain deterministic without permitting path traversal.

## Registered feature shelves

The browser application registers dedicated homes for:

- Career documents and resume analysis.
- Directory people.
- Stock items.
- Vault entries and vault reminder state.
- Health prescriptions, medical records, and family members.
- Finance transactions, contributors, and settlements.
- Sticky reminders and quick captures.
- Exam library entries, attempts, certificates, and scheduled exams.

Feature pages and services use their shelf contracts for entity access. Cross-module consumers use the owning module's read-only paged catalog or its explicit home contract rather than accessing another module's storage directly.

## Bounded reads and performance

- Initial feature views request bounded pages rather than deserializing an entire shelf before rendering.
- Large supporting collections continue loading in bounded pages after the first render or through explicit load-more controls.
- Finance and medical month queries use a month-to-ID index and read only the records for the requested month.
- Report and export workflows can read all records through bounded page batches.
- IndexedDB, localStorage fallback, Local Folder, and Google Drive continue to use the browser storage provider. Google Drive writes retain cached file IDs so updates target the existing file.
- Direct lookup is a single canonical-path read; an architecture regression test verifies that lookup count does not increase with shelf size.

The page shell can render immediately; physical storage access still depends on the selected provider and device/network latency. No design can guarantee sub-millisecond disk or Google Drive I/O.

## Lease lifecycle

Existing-record edits use an isolated checkout copy. Successful saves return the lease; cancelled edits release it without a write; component disposal releases any outstanding lease. Version conflicts are surfaced instead of silently overwriting another tab's changes.

## Automated verification

The canonical workspace test suite verifies deterministic paths, envelope serialization, version conflict handling, direct lookup behavior, and bounded collection paging. The branch CI workflow runs the .NET tests and JavaScript syntax validation. Browser-level performance measurements remain provider- and device-dependent and should be collected in the deployed browser environment.
