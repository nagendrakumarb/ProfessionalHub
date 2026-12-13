# ProfessionalHub — Canonical Return Architecture

Updated: 2026-12-06  
Working branch: `completion/professionalhub-final`  
Deployment target: static Blazor WebAssembly on GitHub Pages.

## Remaining work — priority order

### P0 — YAML authority and IndexedDB boundary (assistant-side work complete; user UAT pending)

**Implementation status: complete on this branch.** The canonical record provider boundary is implemented and the latest branch CI passed.

- Canonical record reads, writes, deletes, and collection paging use the selected Local Folder or Google Drive YAML provider.
- Active canonical-record fallback paths in IndexedDB/localStorage have been removed from `session-folder.js`; the old record stores are left untouched and are not read or written by the active provider.
- `professionalhub-folder-access` remains to retain the selected Local Folder handle or Google Drive folder mapping per verified account.
- Remembered verified identity remains in localStorage. Google Drive's short-lived OAuth access token remains in sessionStorage.
- A saved data-source mapping is distinguished from current permission. When permission expires, the user is guided to reconnect the already-selected source rather than being treated as if no source had ever been selected.
- No code was added to copy, import, convert, reformat, or automatically delete old records.
- Follow-up source fixes removed stale canonical-database reset references and corrected the permission/readiness boundary.

**Assistant-side verification complete:**
- Reviewed the active provider and authentication persistence paths.
- Confirmed the obsolete canonical record fallback identifiers are absent from the reviewed active JS file.
- Confirmed the folder-access database, remembered identity preference, and tab-scoped Drive token handling remain.
- Latest GitHub Actions run `47630941494` for branch head `7daf12d093a67338692f6e15ce9b20ff1f769dbd` passed JavaScript syntax verification and the .NET 11 build/test job. Publish was skipped as expected on this working branch.

**User UAT remains intentionally pending (not assistant-side work):**
- Real-browser Local Folder refresh and permission renewal.
- Real-browser Google Drive refresh, token renewal, and reconnect using the saved folder mapping.
- New-tab/return sign-in behavior and account isolation.
- No-provider error handling, concurrent tabs, version conflicts, and provider latency.

These scenarios are recorded as manual acceptance tests. Mark them PASS only after the user exercises them in a browser; mark unavailable accounts/providers BLOCKED. No further source-level task is currently identified for this P0 item.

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


## Additional product requirements — prioritized

### P1 — Google AdSense monetization

This requirement is now explicitly tracked. It was not present in the previous prioritized backlog.

- Prepare the static GitHub Pages site for Google AdSense approval and integration.
- Add the publisher/client identifier and approved ad-slot configuration only after the site owner supplies the actual AdSense details.
- Add responsive ad placements that do not cover navigation, forms, spreadsheet controls, dialogs, or help.
- Keep ads out of sign-in, account, sensitive personal-data, finance, health, and private-record workflows.
- Add and validate the required `ads.txt` publisher declaration when AdSense provides the publisher ID.
- Provide the required privacy/cookie disclosures and consent behavior for the regions where they apply; do not assume consent is unnecessary.
- Verify page performance, layout stability, mobile behavior, and AdSense policy compliance before enabling live ads.
- Never put secrets or private account information in the static client bundle.
- Do not enable live ad requests or claim AdSense approval until the account, site ownership, publisher ID, and ad units are configured and verified.

### P1 — Canonical record version history rollout

- The version-history storage foundation is in place for registered canonical collections.
- The shared view/restore control is connected to Personal Vault, Household Stock, Directory people, Sticky Reminders, Quick Capture, Health family members, Health medical records, Health prescription medicines, Finance transactions, Finance payment settlements, and scheduled examinations.
- Restoring a Finance transaction refreshes the visible month. Restoring a payment settlement refreshes Payment history and the active payment form when applicable. Restoring a medical record reloads the visible month. Restoring a prescription refreshes its saved record and rebuilds the medicine workbook. Restoring a scheduled examination refreshes the signed-in user's schedule list. Quick Capture already exposes history for each loaded capture.
- Career Workspace has its own document-version panel. Opening a saved version loads its original attachment and extracted text into the active editor; saving creates a new numbered version rather than overwriting the historical snapshot. The save sequence now creates a version folder only after the canonical shelf accepts the update, preventing orphaned history folders when a concurrent edit causes a conflict. Automated verification is pending for this correction.
- Screen-by-screen WebApp page audit completed for Directory, Quick Capture, Reminders, Stock, Medical Records, Income & Expenses, Vault, Payments, and Exam Simulator. Each applicable shared history control supplies an owning-screen refresh callback; Finance and Health month views reload their active month, while record-specific editors refresh the restored item. Career Workspace uses its dedicated document-version panel and reloads the selected document when a historical version is opened. No additional editable canonical record page was identified in the reviewed WebApp page inventory without a history path. Exam attempts and certificates are retained results rather than editable records, so they do not need restore controls.
- Task Center history is intentionally excluded: its entries are short-lived browser-local processing status records that update frequently, not canonical user-authored records. Creating a saved version for every progress update would produce noisy history without meaningful restore value.
- Scheduled examination records are owned by Exam Simulator, where active and closed schedules now expose version history. The separate Scheduler page remains a Task Center progress view, not the owner of scheduled-exam records.
- Source audit: the shared restore control reads the current version token immediately before asking for confirmation, then passes that token into the restore write. The provider performs a version-checked write; a concurrent change is rejected instead of overwritten. A successful restore reloads the history list and invokes the owning screen's `OnRestored` callback.
- The canonical write path archives the current YAML before replacing it, so a restore itself also preserves the version being replaced. Local Folder writes are serialized across same-origin tabs with the browser lock API; Google Drive writes use the expected provider version.
- Automated tests currently cover canonical checkout/return conflicts and lease release, but do not directly exercise the browser JavaScript history/restore implementation. The latest GitHub Actions run for this audit completed successfully: JavaScript syntax verification, Creator desktop build, Professional Hub build, and all automated test projects passed. Add focused provider-level restore tests where feasible, then verify restore conflict handling, active-view refresh, version sequence, and retained history in real browsers for every applicable canonical record type.
- Run browser tests with both Local Folder and Google Drive; CI syntax/build checks alone do not prove provider behavior.

### P1 — CRUD and canonical data ownership audit

- Canonical shelf homes validate that a record's stable ID, module, and entity folder match the shelf that owns it. Create and update operations use create-only or checkout-version writes; checkout leases are released after return attempts and can be explicitly released without saving.
- Hardened both canonical delete entry points to require a non-empty expected version token. A caller without a current token now fails safely rather than performing an unconditional delete.
- Hardened the generic canonical collection store to validate an item's `ICanonicalEntity<string>` module, entity folder, and ID before saving, and to validate payload ownership after direct reads and full-shelf reads. This prevents a correctly addressed YAML envelope from carrying a record belonging to another shelf.
- Browser canonical delete re-reads the current record under the collection lock and compares the expected provider version before removing it. Collection-level delete supplies the token read for that record, so concurrent edits are rejected.
- Finance and Medical month saves update/create/delete individual canonical records through their owning homes; they do not replace an entire month file. These multi-record operations are not transactional: if a provider failure occurs midway, earlier individual writes may already have succeeded. Callers must reload before retrying rather than assuming an all-or-nothing rollback.
- Remaining acceptance work: add focused tests around the new ownership and delete-token guards; verify cross-module references and partial-save recovery in browser sessions; test Local Folder and Google Drive concurrent create/update/delete behavior. Do not mark the whole CRUD phase complete until these checks pass.

### P1 — Application-wide upload and import content validation

- Shared content-based purpose assessment is now implemented in `DocumentPurposeValidator`, separate from file signature validation and OCR readability checks.
- The shared `SpreadsheetImportStudio` applies the assessment to document uploads, image OCR text, pasted text, and saved-mapper imports. Clearly mismatched content is stopped; uncertain content requires an explicit user confirmation; general-purpose Vault and Quick Capture destinations continue to accept varied content.
- `StandardGridTemplateTools` now assesses the actual CSV/XLSX row content against its destination before changing the visible workbook. Clear mismatches are rejected and uncertain content requires confirmation; cancelling leaves the existing workbook unchanged.
- Direct Finance uploads and direct Medical Records uploads use the same assessment before loading extracted text or structured rows.
- Career Workspace attachments now check for clear medical/retail mismatches and require confirmation when career or education purpose is unclear. Strong career/education evidence is accepted.
- Vault proof uploads validate file signatures and apply purpose checks only to Health & Medical and Financial, Income & Tax records. General-purpose Vault proof attachments remain flexible; unclear purpose requires confirmation and clear mismatches are stopped.
- Household Stock and the other shared spreadsheet destinations receive the assessment through `SpreadsheetImportStudio`; no separate Stock upload control bypasses that shared path.
- Regression tests cover clinical reports, retail receipts, medical invoices, career documents, general Vault content, and ambiguous content requiring review.
- Direct upload audit: remaining file pickers are Directory contact photos and Exam Simulator profile photos, which are image-only profile assets rather than document or structured-record imports. No additional document-purpose bypass was found in the reviewed WebApp pages and shared template controls.
- Remaining: strengthen classification beyond keyword signals using issuer, item/service lines, date, invoice reference, totals and destination-specific fields; add low-quality and cross-purpose fixtures; run builds and browser regression tests.
- Never silently discard a file or extracted data. Rejected content remains available for the user to choose another destination or retry.
- Keep the GitHub Pages frontend static and browser-side; no mandatory hosted .NET service is introduced.

### P1 — Unified purpose-based workspace

- Provide one common workspace with descriptive purpose choices for people/contacts, household income and expenses, medical information, household stock, important documents, and quick notes/references.
- Change the fields, guidance, validation, and actions in place when the user selects a purpose.
- Preserve each category's own records, business rules, validation, security, and storage ownership; consolidate the user experience, not the underlying data models.
- Warn before switching when the current entry has unsaved changes.
- Reuse shared search, paging, import/export, history, and notifications where appropriate; retain specialist workflows where needed.
- Replace confusing duplicate-looking navigation entries only after the unified workspace covers their existing functionality.

## Verification record — 2026-12-08

- Added same-origin BroadcastChannel notifications for canonical record changes. Tabs using paged collection views now invalidate their Local Folder metadata cache and Google Drive page-token cache when another tab writes or deletes a record in the same collection.
- Broadcast messages contain only the changed canonical path; record contents and account data are not broadcast. The channel is optional and storage continues to work when the browser does not support it.
- Google Drive canonical collection pages now sort by filename, matching the stable filename ordering used by Local Folder paging. Updating an existing record no longer moves it between pages solely because its modified timestamp changed.
- Source-level implementation is committed; GitHub Actions verification is pending for the latest commit. Real-browser checks with two tabs and both storage providers remain required before marking cross-tab provider behavior fully accepted.

- Payment settlement history integration committed as `977d30272e667b1788bf19ebe6334759e1dd38f0`; restoring a settlement reloads the list and synchronizes the active payment form when applicable.

- Medical record history integration committed as `be98db24ca58d66aa90859f5110edfa12edd5211`; Quick Capture was confirmed already to expose history for each loaded capture.

- Health prescription history committed as `98cf834637a72be16a7e378d6e57710849c26d71`; restoring a prescription reloads the selected canonical record and rebuilds the medicine workbook.
- Scheduled examination history committed as `88408c1645bc3feb827d6874d5d4499cbfca7418`; restoring a schedule refreshes the current user's schedule list.

- Initial shared document-purpose validation committed across `DocumentPurposeValidator`, `SpreadsheetImportStudio`, direct Finance uploads, and direct Medical Records uploads; automated regression coverage added. Build and browser verification are pending.
## Time-boxed completion control — 2026-12-08

**Scope is frozen for the completion sprint.** The 22-item master roadmap remains the sole backlog. Do not add enhancement requests, duplicate checklist entries, or speculative work while this sprint is active. New findings are classified as (a) release blocker for an existing requirement, (b) required external acceptance, or (c) post-release enhancement. Only (a) is added to the active sprint.

### Current execution state

| Workstream | Source status | Verification / acceptance still required |
|---|---|---|
| Canonical YAML authority and storage boundary | Implemented | Local Folder and Google Drive real-browser UAT, permission renewal, account isolation, concurrent tabs |
| Canonical version history | Integrated across audited record owners | Focused browser restore/conflict tests for both providers |
| CRUD and ownership | Guards and versioned deletes implemented | Focused tests, cross-module reference checks, partial-save recovery, concurrent provider tests |
| Upload-purpose validation | Shared validator integrated in reviewed upload/import paths | Classifier fixtures and browser regression |
| Unified purpose-based workspace | Partially implemented: shared search, purpose selector, related-record views, embedded original specialist pages, and direct record-ID focus in Directory, Finance, Health, Stock, Vault, Quick Capture and Reminders | Build, embedded-page interaction, direct-focus, unsaved-change protection and specialist-flow parity tests |
| Navigation and five-step contextual help | Partial; screen back/dashboard and breadcrumbs exist | Audit every screen and complete contextual help |
| Career Workspace | Existing implementation | End-to-end document edit, preview, save, history and validation |
| Spreadsheet import/templates | Existing shared import studio | Template download/upload and destination-specific regression |
| OCR and bill processing | Existing workflow | Browser execution, task completion/result consistency, image edge cases |
| Task Center | Existing page and progress integration; result review and source-feature navigation are present | A true retry action is not implemented; verify source-feature restart flow and real background-task regression |
| Exception reports | Existing report builder and operations view | Verify end-to-end source data and recovery links |
| Theme and notifications | Shared bottom-centre toast host; browser notification namespace initialization fixed; transient action/import/error feedback routed centrally; App route errors and not-found notices use toasts | Build plus visual browser checks across screens; verify all notification types and ensure persistent status/field validation remains contextual |
| AdSense | Readiness/configuration work remains | Publisher ID, site ownership, approval and policy review are external dependencies |
| Creator and publishing | Existing Creator/publishing features | Signing, settings and published-site verification |
| Release validation | CI previously passed at 2e6f7a18; latest CSS commit awaits workflow | Latest branch-head CI, browser/storage regression, GitHub Pages publish check |

### Completion rules

- A source change is not marked verified until its relevant automated checks pass.
- A provider/browser acceptance item is not marked complete until tested with that provider in a real browser.
- External account approvals are marked Blocked — external, not silently counted as completed.
- Keep deployment static on GitHub Pages. Do not introduce a required hosted .NET API.
- Work only on completion/professionalhub-final; main is out of scope and must not be read, changed, merged, or deployed by this sprint.
- Deliver only changed/new files for local replacement and testing.


## Verification record — 2026-12-09

- Central toast observer now converts transient feedback from action, payment, reminder, task-centre, spreadsheet-import and legacy alert surfaces into the shared bottom-centre toast stack. Persistent progress/autosave state and field-level validation are intentionally not converted.
- Global JavaScript namespace initialization is assigned to `window.professionalHub`; the browser cache key is refreshed. Runtime error and not-found notifications are routed through the toast host, with a reload action retained for fatal runtime errors.
- The unified workspace can render the original specialist page in place through `DynamicComponent`, reusing its existing validation, persistence and history rather than duplicating CRUD rules. A full-screen route remains available.
- Search and related-record links now carry stable record IDs. Specialist screens accept the record ID and attempt to scroll/highlight the loaded record; reminder cards are focused by their stable DOM ID.
- Automated build and browser verification are not yet available for this branch head. Verify embedded specialist pages, direct record focus, notification placement, and all CRUD paths before marking these workstreams complete.


## Unified workspace follow-up — 2026-12-09

- Bounded the shared overview to the first 100 records per canonical shelf instead of walking every page of every collection during workspace initialization. The workspace labels these as loaded records; full collection operations remain in the owning specialist screens.
- Added a leave confirmation before closing an embedded specialist screen or switching purpose while that screen is open. If the browser cannot show the confirmation, the embedded screen remains open.
- Payment settlement links in workspace search, purpose records, and related-record views now carry the settlement ID. The Payments screen can open the requested settlement directly, including completed settlements; pending records remain editable under their existing rules.
- Source changes are committed. Automated build/test, embedded-screen interaction, and browser checks are still pending; this item is not marked fully complete until those checks pass.


## Dashboard visual polish — 2026-12-09

- Rebalanced the five numbered destination cards into a 3-column desktop layout (3+2), 2 columns on medium screens, and one column on mobile.
- Consolidated the dashboard's repeated saved-but-disconnected Data Source messaging into one status strip with a single settings/reconnect action.
- Moved Regional Weather into a labelled Daily Planning / Local Conditions section so it has a clear relationship to daily scheduling.
- Clarified the header indicator as Network with connected/disconnected state, distinguishing internet connectivity from the Google Drive / Data Source connection. Constrained the account-name width and tightened auth spacing to reduce crowding.
- Source changes committed; visual verification at desktop/tablet/mobile widths is still pending.

## Batch 4 implementation notes — 2026-12-11

- Task Center: added a source-feature recovery action for failed/interrupted tasks and clarified the result-review action.
- Task history: clearing history now retains queued, pending and running tasks; the confirmation explicitly describes which task states are cleared and retained.
- Exception Reports: originating-feature links are now restricted to the supported Medical Records, Stock and Income & Expenses routes rather than constructing a route from arbitrary task data.
- Exception Reports: successful report-rule and alert-rule saves now produce shared toast confirmations.
- These are source changes only. Build/CI and browser acceptance have not yet been verified; Task Center retry/review/recovery, exception report data coverage, and notification behaviour remain open until those checks pass.


### Batch 4 follow-up — 2026-12-11

- Task Center help and clear-history confirmation now match the implemented task states: queued, pending and running entries are retained; other retained entries are removed. Failed/interrupted tasks are described as requiring review in their source feature; the UI no longer implies that a Task Center retry action exists.
- Toast path review: `MainLayout` creates the shared toast host and attaches the browser toast observer after first render; `ToastNotice` forwards route-level errors/not-found messages to `GlobalToastService`. This is source inspection only, not browser proof that every notification is visible.
- The toast observer intentionally handles transient feedback and leaves persistent progress/status and field validation contextual. Its broad legacy alert selector still needs browser regression to ensure it does not remove useful validation or other non-transient content.
- No build, automated test, or browser run has been verified for this branch head. Keep Batch 4 open until the retry/restart decision, exception-report data coverage, toast regression, and build/browser checks are completed.


### Batch 4 implementation close-out — 2026-12-11

- Task Center now exposes saved results only for completed tasks that actually have a saved result. Failed/interrupted tasks have a clearly described restart path back to the owning feature; the user must select the original file again because task history deliberately does not retain source-file bytes. This is a safe restart workflow, not an automatic in-place retry.
- Task history retention now protects queued, pending and running tasks from expiry as well as from manual history clearing.
- Task Center recovery guidance has a compact explanatory hint styled alongside its action.
- Exception Reports now describes the number of failed/interrupted tasks within the currently loaded page separately from the total task records available, avoiding the previous misleading count.
- GitHub Actions run 48817699833 for source commit `048ecbb65d5dce72a6d4edcdd5f86c9046904952` completed successfully: browser JavaScript syntax verification (including `professionalhub.js`), Creator build, Professional Hub web build, and the configured test-project suite all passed. The Pages publish job was correctly skipped because this is not `main`.
- Browser acceptance (including Local Folder/Google Drive task persistence, OCR result restoration, toast visibility, and Exception Reports with real records) cannot be certified from source inspection alone and remains a release acceptance check.


- Verification note: the successful run above validates the Batch 4 source changes. The only later commit updates this backlog record; it does not change application source.


## Batch 5 implementation close-out — 2026-12-11

**Scope:** UI, navigation, Creator, advertising readiness, notifications/help, and automated source verification. Work was performed only on `completion/professionalhub-final`; `main` was not read, changed, merged, or deployed.

### Source implementation completed

- Settings navigation is consolidated into one Settings entry with tab-based destinations.
- Shared Back and Dashboard navigation is available on feature screens, with Dashboard/authentication routes excluded and Dashboard used as the safe back fallback.
- Shared toast notifications use the bottom-centre default. The observer no longer treats generic `role="alert"` as transient feedback, preserving persistent field validation in its original form.
- Screen-level help is now reachable from the main navigation. It uses the route-scoped help catalog for purpose, usage steps, and field guidance. Automatic per-input question marks remain disabled to avoid clutter; explicitly authored `HelpTip` help remains available.
- Career Workspace source includes document search/category filters, group ordering, attachment upload/replace/remove, preview, editable extracted text, canonical save/version history, and resume generation/preview/save. Provider/browser end-to-end acceptance remains separate.
- Creator Web Settings includes horizontal tabs and the Advertising configuration surface. Owner-side RSA configuration signing protects configuration integrity without a purchased code-signing certificate; the private signing key is DPAPI-protected for the Creator Windows user and only the public verification key plus signed configuration are published.
- Advertising loader verifies the signed configuration before mounting approved placements. Verification-only mode does not request the AdSense provider script or mount ad placements. Publisher validation checks the publisher ID, approval flag, verification/advertising mode conflict, and numeric ad-unit IDs before publishing. No live ads are enabled by this source change.

### Automated verification

- Latest branch-head commit at this close-out: `40a682b84b9cc18e7fbe70c9e0bbb2d1db771907`.
- GitHub Actions run `48822977550` completed successfully for that commit: browser JavaScript syntax check, Creator build, Professional Hub WebApp build, and configured test projects all passed.
- The Pages publish job was skipped by the workflow because this work is intentionally not being performed on `main`. No deployment was attempted.

### Release acceptance still required (not claimed as passed)

- Run the app in a real browser and visually verify bottom-centre toast appearance and all notification types, including that inline validation and persistent status remain in place.
- Verify Back/Dashboard navigation and screen-help popovers at desktop and mobile widths.
- Complete Local Folder and Google Drive browser UAT: persistence, permission renewal, account isolation, concurrent tabs, version restore/conflict, and partial-save recovery.
- Exercise Career Workspace upload/preview/edit/save/version/replace/remove flows with real files and the configured provider.
- Exercise Task Center, OCR result restoration, and Exception Reports using real records.
- AdSense site ownership, provider approval, policy/consent review, and publisher-specific checks are external prerequisites. Creator signing is a signature/integrity mechanism, not encryption of public browser configuration. Secrets must not be placed in static public `appsettings.json`; browser-delivered values are visible to users.

**Batch 5 source implementation and automated CI are complete.** The above real-browser/provider and external-account acceptance items remain release checks and must not be represented as completed by CI alone.


## Batch 5 follow-up — Guided deployment setup and provider-neutral publishing

**New requirement from user — add to Batch 5 follow-up; not implemented yet.**

The current Creator screen for deploying/publishing to Git is too technical and unclear. The owner has not used it because the required inputs, permissions, and consequences are not explained. Replace the hard-coded Git-focused experience with a guided deployment setup that a non-specialist can understand.

- Start with a plain-language choice of what the user wants to do: connect a source-control account, choose an existing project/repository, configure a build, publish/deploy, or manage an existing deployment.
- Explain each required input in context: what it means, why it is needed, where to find it, whether it is optional, and what Creator will do with it.
- Provide a guided connection and permission check before saving configuration. Never ask users to paste secrets into source files or expose credentials in logs, UI state, generated static files, or commits.
- Separate the deployment workflow from the hosting/source-control provider. Use a provider-neutral contract and capability discovery so GitHub is one adapter rather than a hard-coded assumption.
- Plan a first-class Microsoft Azure DevOps adapter alongside GitHub, including organization/project/repository selection and the relevant pipeline/build/deployment capabilities. Do not assume every provider supports identical features; show only supported options.
- Keep provider connection, repository/project selection, build configuration, deployment target, and deployment history/status as understandable stages. Reuse saved configuration and explain how to edit, test, disconnect, or change providers.
- Include a safe validation/test-connection step and a clear pre-deployment summary/confirmation that identifies the target, branch, build action, files affected, and expected public destination.
- Show actionable progress, success/failure details, and a safe retry path. Do not claim a deployment succeeded until the provider confirms it.
- Keep credentials in an appropriate secure local credential store and request only the minimum permissions required. Document provider-specific prerequisites in the UI rather than assuming users know Git terminology.
- Preserve existing GitHub publishing behavior during the transition; do not break current publishing while introducing the provider abstraction.
- Acceptance: a first-time Creator user can connect and deploy using guided explanations without needing to understand Git internals; GitHub works end-to-end; Azure DevOps can be configured and exercised through its adapter; provider-specific unsupported capabilities are clearly explained.

This is a Batch 5 follow-up enhancement. It does not change the completed Batch 5 source/CI close-out above, and it must be included in the next Creator/publishing UX implementation pass.
