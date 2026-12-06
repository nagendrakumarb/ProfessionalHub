# ProfessionalHub — Canonical Return Architecture

Updated: 2026-12-06  
Working branch: `completion/professionalhub-final`  
Deployment target: static Blazor WebAssembly on GitHub Pages.

## Remaining work — priority order

### P0 — Verify YAML authority and IndexedDB boundary (in progress)
- Trace every canonical YAML read, write, delete, and collection-page operation through the browser provider.
- Audit finding: `professionalhub-canonical-vault` IndexedDB currently stores full canonical YAML record strings and is used as the primary fallback when no folder is mapped; localStorage is a further fallback. This is not merely a cache/index. The separate `professionalhub-folder-access` database stores browser folder/Drive mapping handles.
- First guard committed: canonical storage now reports ready only when a selected provider handle exists and its permission is granted. This aligns feature operations with the Storage Settings screen, which already requires an explicit data source.
- Preserve sign-in and data-source continuity while removing the record fallback: `professionalhub-folder-access` IndexedDB must continue to remember the selected Local Folder handle or Google Drive folder ID per verified account; `localStorage` remembered verified identity must remain so users are not forced to sign in again on every refresh/new tab; Google Drive's short-lived OAuth access token remains tab-scoped in `sessionStorage`. Do not clear these stores as part of this work.
- Local Folder permission prompts must occur only when the browser requires renewed access to the already-selected handle; never reopen the folder picker automatically. Google Drive reconnect should reuse the saved folder mapping and request a quiet token refresh on explicit reconnect rather than making the user choose a new folder.
- The old `professionalhub-canonical-vault` database and its localStorage record keys are left untouched but are no longer read or written; do not silently delete or copy their contents.
- Remaining in this task: remove or quarantine the dormant IndexedDB/localStorage canonical-record fallback paths, retain only the folder-mapping database, and add regression coverage so canonical record operations cannot silently write to browser databases. Verify Local Folder and Google Drive paths remain unchanged.
- Confirm whether IndexedDB stores canonical YAML payloads as the active persistence provider, only retains folder handles, or serves as a cache/index; document the actual behavior rather than assuming.
- Enforce one clear source of truth: selected Local Folder or Google Drive stores canonical `.yaml` files; IndexedDB may retain browser folder handles and explicitly disposable metadata/cache only. It must not silently become an independent canonical record store if YAML files are the required authority.
- Verify behavior when no folder/Drive provider is selected, including the user-visible storage choice and data-loss implications.
- Add focused tests and update the architecture documentation. Do not add code that copies, imports, or reformats old records.

## Architecture rules

- Canonical Return Architecture is the native storage architecture for feature records.
- No old-data copying, importing, conversion, or automatic reconstruction is performed.
- Canonical entity paths use `{Module}/{Entity}/{Id}.yaml`; entity IDs are safely encoded as one path segment.
- Each registered entity shelf has its own scoped `CanonicalShelfHome<T>` physical custodian.
- Existing records follow Locate → Checkout → Use → Return. Checkout supplies an isolated working copy and observed version token; Return performs the version-checked write and releases the lease.
- Cancel/Dispose releases a lease without writing. Create and Delete are owned by the same shelf.
- Cross-module consumers use the owning module's explicit home contract or read-only paged catalog.
- Feature UI renders its shell first and requests bounded pages. Supporting records may load after first render; explicit list pages expose load-more controls.
- Monthly Finance and Medical queries use a month-to-ID index so a month view reads only that month's records.
- Report/export workflows read through bounded page batches.
- Local Folder YAML, Google Drive, IndexedDB, and localStorage fallback remain browser-side storage providers. No Web API persistence is introduced.

## Shelves using dedicated canonical homes

- Career documents and resume analysis.
- Directory people.
- Stock items.
- Vault entries and vault reminder state.
- Health prescriptions, medical records, and family members.
- Finance transactions, contributors, and settlements.
- Sticky reminders and quick captures.
- Exam library entries, attempts, certificates, and scheduled exams.

## Performance and lifecycle

- Known-record lookup reads one deterministic canonical path; it does not list or scan the shelf.
- Collection reads are page-bounded. The UI does not need to deserialize every record before rendering the first view.
- Finance and Medical month views use indexed IDs and direct record reads.
- Google Drive updates retain cached file IDs to update the existing file.
- Checkout leases are returned immediately after synchronous edit workflows; the Reminders component tracks longer-lived edits and releases outstanding leases on cancel or disposal.
- A page shell can render immediately, but disk and Google Drive I/O cannot honestly be guaranteed below one millisecond. The architecture targets immediate shell rendering, O(1) known-record lookup, and bounded data reads.

## Automated verification

- Canonical workspace tests cover deterministic paths, escaped composite IDs, YAML envelope/date round trips, optimistic version conflicts, bounded page retrieval, and one-read direct lookup independent of shelf size.
- The lookup microbenchmark reports average in-memory lookup time over 1,000 reads with 500 records in the test shelf.
- The final-branch CI workflow runs the .NET test suite and JavaScript syntax validation.
- Browser integration and provider-specific performance measurements must be collected in a real browser with Local Folder and Google Drive accounts; they are not represented as completed by source-level tests alone.

## Repository constraints

- Work only on `completion/professionalhub-final`.
- Keep `main` untouched and do not merge or deploy from this branch.
- Do not add sample user data or any code that copies or converts old data.
- Deliver replacement/new files only for local testing after the final implementation and verification pass is complete.

## Verification record — 2026-12-06

- Branch head includes the IndexedDB canonical shelf paging boundary correction (commit `2cbca977c45a640f875fa5f8d2795317ddffaa0c`).
- GitHub Actions run `47627415688` completed successfully: canonical-return verification job passed; publish job was correctly skipped because this is not `main`.
- Verified in the workflow: .NET 11 test project `ProfessionalHub.Import.Tests.csproj` and JavaScript syntax check for `session-folder.js`.
- Source review confirms dedicated scoped canonical shelf homes, bounded list pages, version-checked checkout/return, disposal release, and indexed monthly finance/medical reads are present in the reviewed feature paths.
- Not claimed complete: real-browser end-to-end checks against Local Folder and Google Drive permissions, file version conflicts, concurrent tabs, and provider latency. These require browser sessions and user-authorized storage providers; source-level CI does not prove them.
- No data conversion or old-record copying was added by this work. 
