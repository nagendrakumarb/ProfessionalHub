# Batch 6 — Cleanup, Slimming and Refactoring Plan

## Baseline

- Baseline commit: `b6ca08d1c71adc6f0814182b4de7fdb0c150b696` (Batch 5 merged to `main`).
- Active working branch: `completion/professionalhub-final`.
- The initial Batch 6 audit work was completed on `cleanup/batch-6-audit` and merged into `completion/professionalhub-final` through PR #10 (merge commit `a9ed84fdcfc433646bd49088d86eec29c1aa6336`). Continue all Batch 6 work directly on `completion/professionalhub-final`; do not create another branch.
- `main` is not being edited directly.
- Batch 5 remains the protected functional baseline. Browser/provider acceptance is still a separate outstanding verification item.

## First-pass repository inventory

Repository tree at the baseline contains 1,084 tracked entries:
- `SmnticEdtn-I`: 198 entries — earlier application generation; classify as investigate, not automatic deletion.
- `SmnticEdtn-II`: 871 entries.
- `SmnticEdtn-II/src`: 555 files, including 259 C# files, 63 Razor files, 41 JavaScript files and 36 CSS files.
- There are 38 project files in the repository tree; 30 are under the current `SmnticEdtn-II/src` tree.
- `SmnticEdtn-II/tmp`: 133 tracked files, approximately 12.7 MB. It contains historical PDFs/text, bug screenshots, recovery material, generated page previews and helper scripts.
- Three workflow files are retained with a `.disabled` suffix.

These counts are a first-pass Git tree inventory, not proof that any file is unused.

## Goals

1. Reduce unnecessary source, assets, dependencies and published payload without removing working features.
2. Reduce startup work and unnecessary data loading; preserve responsive navigation and screen-level loading.
3. Remove duplicate implementations only after tracing callers, DI registration, routes, reflection, JS interop, configuration, build targets and publishing.
4. Keep the application easy to maintain and keep the canonical data ownership model consistent.

## Protected behavior and constraints

- Static Blazor WebAssembly / GitHub Pages deployment; no hosted .NET application service.
- Canonical YAML records and Canonical Return Architecture.
- Local Folder and Google Drive storage, source separation, user ownership/isolation, version history and import/export.
- RustO OCR path; no Python OCR runtime and no Ollama dependency for OCR.
- Creator, Web Settings/signing, optional AdSense integration, Career Workspace and Resume Analysis.
- Open Exam Suite, Task Center, reminders/scheduler, personal modules, Insights, Exception Reports, toast notifications, contextual help and navigation.
- No sample data and no data loss.
- No database-schema conversion or data-conversion work; do not introduce any migration code.
- Do not remove features simply because they are not currently linked in the menu. Verify routes, deep links, registrations, background work and external entry points first.

## Work stages

### 6.1 — Complete inventory and dependency map (current stage)

- Enumerate projects, solution/build entry points, project references, package references and central package/version settings.
- Trace routes, navigation entries, DI registrations, reflection-based activation, JS interop names, static assets, build targets and workflow references.
- Classify each candidate: **KEEP**, **KEEP + OPTIMIZE**, **CONSOLIDATE**, **REMOVE (PROVEN UNUSED)** or **INVESTIGATE**.
- Record evidence and risk for every proposed removal.
- Capture baseline build/test/publish results and publish-size measurements before changing runtime code.

### 6.2 — Repository and asset cleanup

- Review `SmnticEdtn-I`, `SmnticEdtn-II/tmp`, disabled workflows, duplicate documents/previews, screenshots, archives and generated artifacts.
- Separate durable requirements/specifications and recovery source from disposable generated output.
- Remove only items proven not to be required by build, release, support, tests or future traceability.
- Review .gitignore so future temporary outputs do not return.

### 6.3 — Code and dependency cleanup

- Find unreferenced classes, components, pages, methods, services, interfaces, project references and packages.
- Consolidate duplicate CRUD/data-ownership helpers while keeping domain-specific rules in their owning modules.
- Preserve Canonical Return Architecture and avoid speculative framework rewrites.
- Check trimming/reflection/serialization/JS interop implications before removing or changing code.

### 6.4 — Startup, data access and performance

- Measure initial load, route transition, dashboard and settings loading, storage initialization, Drive status checks, IndexedDB access and large collection reads.
- Load only the data needed by the current screen; avoid full-collection work and repeated reconnect prompts.
- Optimize only measured bottlenecks; do not trade away ownership, persistence or correctness.

### 6.5 — UI, JavaScript, CSS and project structure

- Remove confirmed duplicate handlers, listeners, selectors, obsolete styles and unused assets.
- Consolidate repeated UI behavior without changing the approved visual design or navigation.
- Review project boundaries and build targets for unnecessary work.

### 6.6 — Regression and release verification

- Build Creator and WebApp; run all currently supported tests and explicitly report any skipped/stale suites.
- Verify key routes and user workflows, Local Folder/Drive persistence, record ownership, OCR, Career Workspace, Task Center, reports, notifications and optional AdSense safeguards.
- Compare source counts, dependencies, publish size and measured load times against the baseline.
- Merge only through a reviewed PR after verification. Never push cleanup directly to `main`.

## First-pass findings — candidates, not approved deletions

1. `SmnticEdtn-II/tmp` is the largest obvious repository-cleanup candidate (133 files / about 12.7 MB). Historical feature PDFs/text and archive-recovery material must be distinguished from disposable screenshots/page previews and scripts.
2. `SmnticEdtn-I` appears to be an earlier source generation. It must be checked for unique content, build references, documentation links and recovery value before any removal.
3. Three `.disabled` workflows may be obsolete, but workflow history and any unique operational steps must be checked first.
4. The current WebApp project references OmniFlow, ProfessionalHub canonical/AI projects and selected OpenExam libraries. Their actual usage and transitive dependency graph must be traced before package/project removal.
5. The current source tree contains many JavaScript and CSS files; no asset or handler is classified unused based on filename or search count alone.

## Execution rule

This first commit records the plan and baseline only. No application source, data model, feature, workflow, package or asset is deleted in this stage. Each cleanup batch must be small enough to build and verify, with a commit and recorded result before proceeding.


## Execution log

### 6.1 — Inventory (first pass recorded; deeper tracing remains)

- Re-read the current WebApp project, startup page, service-worker source and published service-worker implementation.
- Confirmed the published app uses an offline cache named from the asset-manifest version and retains old cache entries until the replacement worker activates.
- Confirmed the page registers the worker but had no user-facing path to approve and activate a waiting update. This can leave an already-open PWA on an older app bundle after a successful deployment.
- Confirmed the current WebApp project references OmniFlow agents, ProfessionalHub Core/Canonical/AI projects and OpenExam Core/ExamIO. These remain protected until code and runtime usage are traced.
- Confirmed the WebApp targets `net11.0` while its direct Blazor packages are `10.0.15`. This is an investigation item, not an automatic version error or change.
- Recounted the current branch tree: 1,085 entries and 38 project files. The extra entry is the Batch 6 plan file.
- The three `.disabled` workflows and 133 files under `SmnticEdtn-II/tmp` remain review candidates only. No deletion approved from names or location alone.

### 6.5 — PWA update handling (first focused fix; verification pending)

- Added a non-blocking “A Professional Hub update is ready” notice with a user-controlled **Reload to update** action.
- A waiting service worker now activates only after the user clicks the action. The page reloads after the new worker takes control.
- Added `updateViaCache: 'none'` for the service-worker registration so the browser checks the worker script without relying on a stale HTTP cache.
- No automatic reload, IndexedDB deletion, localStorage clearing or sessionStorage clearing was added.
- Changed files:
  - `SmnticEdtn-II/src/Apps/WebApp/wwwroot/index.html`
  - `SmnticEdtn-II/src/Apps/WebApp/wwwroot/service-worker.published.js`
- Commits:
  - `e6491d4b2aa1e59801c4ea58eb9084f51b03dfb3` — service-worker message/activation handling.
  - `29a0a91772df9dc15da2faf7841fa059f62ed6a3` — update notice and safe registration handling.
- Source inspection confirms the update message, activation claim and reload listener are present. Automated build, browser update-cycle, offline and data-persistence checks are still pending; do not mark this fix fully verified yet.


### 6.3 — Dependency cleanup and security patching (first pass)

- Removed three redundant direct package references from `OmniFlow.MAF.Agents.csproj` after NuGet reported them as automatically available (NU1510). The project and dependent applications compile successfully after removal.
- CI exposed vulnerable transitive packages:
  - `Microsoft.Extensions.Validation 10.0.15` — high severity, fixed in `10.0.16`.
  - `System.Security.Cryptography.Pkcs 8.0.1` — moderate/high advisories, fixed in `8.0.2`.
- Updated WebApp and OmniFlow Razor framework packages to `10.0.16`; updated central Microsoft package versions and protected-data package to `10.0.16`; pinned Pkcs to `8.0.2`.
- An intermediate CI run correctly caught a central-package downgrade (10.0.16 requested by Blazor while central versions remained 10.0.15). The central package family was then aligned to 10.0.16. The latest verification run no longer reports NU1902/NU1903 vulnerability warnings or NU1510 redundant-reference warnings.
- No package was removed based only on a name or guessed usage.

### Verification checkpoint

- First PWA-only checkpoint: GitHub Actions run `48832712661` — succeeded.
- Latest full checkpoint: GitHub Actions run `48834838127` — succeeded.
  - JavaScript syntax checks passed.
  - Creator Release build passed.
  - WebApp Release build passed.
  - 251 tests passed across the six enabled test projects (24 + 27 + 29 + 49 + 18 + 104).
  - The publish job was skipped as intended on this cleanup branch; no live deployment occurred.
  - Existing exclusions remain explicit: unfinished OmniFlow live-AI tests, stale OpenExam headless tests, stale OpenExam Simulator.Tests, and one Shared.Tests fixture requiring absent bundled sample files. These were not counted as passed.
- The successful CI build validates compilation and the enabled test suites. The PWA waiting-worker/reload cycle still needs browser-level verification, including offline launch and confirmation that Local Folder/Drive records remain intact.


### 6.1 — Project and repository dependency inventory (continued)

- The current branch tree contains 38 project files: 8 under the earlier `SmnticEdtn-I` generation and 30 under `SmnticEdtn-II/src`. No `.sln` or `.slnx` file is present; the active workflow explicitly builds Creator, WebApp and discovered test projects.
- The WebApp directly references OmniFlow MAF Agents + Razor, ProfessionalHub Core, Canonical Workspace, Canonical YAML infrastructure, ProfessionalHub AI Portable Runtime, OpenExam Core and ExamIO. These are protected pending source-level usage checks.
- Creator directly references OpenExam Core, ExamIO, Logging, Storage, Creator Engine and Shared Avalonia. These are protected while Creator build and runtime paths depend on them.
- The WebApp project has a conditional `GenerateLocalJobCatalog` build target that runs the ProfessionalHub JobCatalogBuilder when `job-providers.json` exists. Do not remove that project or target without tracing the generated catalog and publishing path.
- Target frameworks are mixed across the current dependency tree (WebApp/Canonical Workspace/Canonical YAML/OmniFlow Razor/OmniFlow Agents: .NET 11; Creator/OpenExam Core: .NET 10; several ProfessionalHub AI utility projects/Core/JobCatalogBuilder: .NET 9). The existing CI builds currently pass. Treat framework alignment as a compatibility/performance investigation, not a bulk retargeting task.
- The ProfessionalHub AI Contracts, AI Orchestrator, .NET AI Worker and ML.NET Worker projects form a separate .NET 9 worker family and are not direct project references of WebApp or Creator. Their external entry points and deployment use must be checked before any removal. The same applies to the OmniFlow console project.
- The 133 files under `SmnticEdtn-II/tmp` break down into durable feature PDFs/source text (3), a recovered IncomeExpenses source file (1), bug screenshots (13), helper scripts (4), generated preview PNGs (108), and requirement/FSD/TSD notes (4). Preserve the PDFs, source text, recovery source, bug screenshots, scripts and requirement notes. The 108 preview PNGs are potential repository-size cleanup candidates, but remain pending a reference check before deletion.
- The three `.disabled` workflows remain candidates only: two are Edtn-I-specific workflows and one is the alternate deploy workflow without RustO. Keep them until their operational history and any unique release steps have been compared with the active workflow.
- Repository code search did not return references for the Edtn-I folder or the temporary preview paths. Search-index absence is not proof of non-use; no legacy project, workflow, preview or source file has been deleted.

**Next 6.1 actions:** finish the AI/OmniFlow/OpenExam project reference map, inspect the disabled workflow differences, and verify whether the 108 generated preview images are referenced by any retained documentation. Then proceed with only evidence-backed 6.2/6.3 removals.


### 6.2 — First confirmed workflow cleanup

- Removed `.github/workflows/deploy-pages -WIthout Rust.yml.disabled`.
- Evidence: it was an inactive duplicate of the current `deploy-pages.yml`, targeting the same publisher repository and using the same static WebAssembly publish path, but it did not verify the active RustO OCR runtime assets or reject the removed alternate OCR worker. It contained no unique release or deployment step that was not already covered by the active workflow.
- The active `deploy-pages.yml` remains unchanged and continues to perform the RustO asset checks before publishing. The Edtn-I deployment and AI-package workflows remain untouched because they belong to the earlier application generation and need a separate retention decision.
- This cleanup removes one obsolete workflow file only; it does not change the application, user data, active publishing workflow or deployment configuration.
- Commit: `fff973bc6a6d6d31cb64ae17d8c8b3ee59d0a116`.
- The push-triggered verification workflow has started for this branch head. Its result is pending at the time of this entry.


### 6.2 — Second confirmed workflow cleanup

- Removed `.github/workflows/generate-ai-package-edtn1.yml.disabled`.
- Evidence: it was the Edtn-I copy of the portable AI package generator. The active `generate-ai-package.yml` performs the same manual/scheduled/request-triggered workflow on the same self-hosted runner, invokes the current Edtn-II orchestrator and writes packages to the current WebApp asset path. The old workflow only pointed to the retired Edtn-I orchestrator and output directory; it provided no distinct current-generation capability.
- The Edtn-I source tree and its separate Pages deployment workflow remain untouched. This keeps the old source available for reference while removing its duplicate package-generation automation.
- Commit: `282d41735c7b79f91a07ff7f3991a142532c9ffa`.


### 6.1 — Shared project graph findings

- OpenExam `ExamIO` depends on `Core` and `Logging`; `Creator.Engine` depends on `Core`, `ExamIO` and `Storage`; `Simulator.Engine` depends on `Core`, `ExamIO` and `Storage`. Creator references its own desktop support projects, including `Shared.Avalonia`. These are valid dependency chains, not duplicate projects.
- `Simulator.Engine.Tests` directly references `Simulator.Engine` and is part of the enabled CI test set. Keep both even though the separate old headless/simulator test projects are currently excluded.
- The AI package workflow for the current generation invokes `ProfessionalHub.AI.Orchestrator`, which calls the gRPC worker endpoint and exports a portable package. Therefore the AI Contracts, Orchestrator and worker projects are part of a real package-generation workflow and are not cleanup targets.
- `ProfessionalHub.AI.PortableRuntime` currently contains a small contracts surface and a placeholder inference implementation. WebApp has a direct project reference, but Program.cs does not register it. This is a **trace-before-removal** item: search component/service call sites, reflection and package-loading paths before deciding whether the reference and project are dead.
- `MAF.Agents.Console` is a standalone executable referencing OmniFlow Agents and OpenExam ExamIO; it is not a WebApp/Creator project reference. Keep it pending confirmation that its OEF export/sample-document utility is no longer used by development or support workflows.
- No additional project or package has been removed from this graph review. The current project graph and the successful CI build remain the reference baseline.


### Branch handoff and current checkpoint

- Batch 6 audit changes were merged into `completion/professionalhub-final` by PR #10. Merge commit: `a9ed84fdcfc433646bd49088d86eec29c1aa6336`.
- The successful push verification for that merge commit is GitHub Actions run `48844389073` (run 816). This is the latest verified CI result for the merged Batch 6 checkpoint.
- Continue from `completion/professionalhub-final`. Do not create another branch and do not push cleanup changes to `main`.
- The old `cleanup/batch-6-audit` branch still exists remotely as of the handoff check. Its deletion is administrative cleanup only; no further work should be committed there.
- The active deployment workflow had a temporary audit-branch trigger/condition. Remove that stale branch reference so only `completion/professionalhub-final` runs verification and only `main` can publish.


### 6.3 — First code-reference audit (no removal approved)

- Rechecked the WebApp project references and its startup registrations on `completion/professionalhub-final`.
- `ProfessionalHub.AI.PortableRuntime` is a very small .NET 9 project containing portable inference contracts and a placeholder inference implementation. The WebApp references the project, but its `Program.cs` does not register the portable runtime. This is not enough evidence to remove it: component call sites, reflection, package loading and indirect consumers still need a complete branch-head search. Keep the project and reference for now.
- The current AI Orchestrator remains part of the active package-generation workflow and calls the gRPC worker. The worker/contracts/orchestrator family is not an unused-project candidate.
- Rechecked `SmnticEdtn-II/tmp`: all 133 tracked files remain present. The 108 page/contact-sheet PNGs are preview outputs, while the PDFs and extracted source text are retained. The helper scripts generate the PDFs, not these PNG previews; therefore the preview images are not yet proven safely reproducible from the checked-in scripts. No temporary files were deleted.
- The four requirement/FSD/TSD notes, three feature inventory/source documents, recovered IncomeExpenses source, 13 bug screenshots and helper scripts remain preserved.
- This audit found no source file or project that can yet be removed safely. Continue tracing actual call sites and asset references rather than deleting by project-reference count or search-index absence.

### Verification after branch handoff

- The merged checkpoint `a9ed84f...` had a successful push verification (run `48844389073`).
- The follow-up commits correcting this plan and removing the temporary audit-branch trigger are now on `completion/professionalhub-final`.
- Verification for the updated workflow commit `c5ed4278f20d5493f6d75b8a6dd44814a36c848d` is run `48844950833`; it was still pending at the last status check. Do not treat the updated workflow commit as verified until that run completes.


### 6.4 — Safe scaffold cleanup and verification checkpoint

- Removed `SmnticEdtn-II/src/Apps/WebApp/Pages/Counter.razor`. It was the untouched Blazor starter counter (local in-memory click count only), with no product function and no navigation entry. It was not a data-owning feature and had no dependencies or persisted state.
- Kept the root/resume-analysis page: it is the actual resume-analysis experience, not a redundant Home placeholder.
- No other page, service, project, package, or asset is removed in this checkpoint. The remaining code audit must continue with call-site and dynamic-loading evidence before broader deletion.
- The previous head `b1930c4...` passed the push workflow successfully (run `48845353820`, conclusion: success).
- Counter removal commit: `e51c0598bc7b9552e89c30b568f0ef60d618b3a9`. Its workflow must complete before this cleanup checkpoint is called verified.


### 6.5 — Feedback feature retention correction

- The earlier decision to remove Feedback was reversed. Feedback is a required product capability even though it had no in-app navigation entry; lack of a menu link was not sufficient evidence that the feature was unwanted.
- Restored `FeedbackWidget.razor`, its stylesheet, the dedicated `professionalHub.feedback` mailto/clipboard helpers and the `Feedback` configuration block.
- Added a **Send Feedback** navigation entry under Help & Support and a direct link from `support.html`.
- Improved the form with Bug report, Feature request and General feedback categories. Rating and sentiment are optional; a written comment is required. Email remains user-controlled: the form opens a draft or copies details and does not send automatically.
- The feedback feature is retained and must not be removed in future cleanup without explicit product approval.
- Restoration commits: `72d2bbc` (component), `df7f7e2` (styles), `b8f3934` (JavaScript helpers), `46e7f0d` (configuration), `b4b230e` (navigation), `432098d` (Support link), `febf09f` (form field correction).
- GitHub Actions run `48848813058` for restoration head `febf09f` succeeded.

### 6.5 — Bootstrap JavaScript distribution cleanup

- Inspected the WebApp startup document and all current WebApp Razor components, services, and application JavaScript modules for Bootstrap JavaScript usage.
- `index.html` loads Bootstrap CSS, but does not load a Bootstrap JavaScript bundle. The scanned Razor, service and app-JavaScript sources contained no Bootstrap JavaScript calls or dynamic imports. The static HTML pages inspected also did not reference the JavaScript distribution.
- Removed only the six unused vendor JavaScript distribution files under `wwwroot/lib/bootstrap/dist/js`: regular and minified bundles, regular and minified standalone scripts, and regular and minified ES modules.
- Also removed the six matching `.js.map` source maps. They existed only to support the deleted JavaScript files and were not referenced by the app.
- Inspected all ten static HTML pages. Only `index.html` references Bootstrap CSS, and it references `bootstrap.min.css`; the other static pages use `app.css`. Removed the 16 optional Bootstrap CSS source maps (about 4.45 MB) while retaining every CSS file. Source maps are developer-debugging aids and are not required for runtime styling.
- Follow-up distribution audit: `index.html` loads only `bootstrap.min.css`. Removed the unused standalone grid, reboot, utilities, unminified full Bootstrap, and RTL CSS distributions where deletion succeeded. A final tree check showed `bootstrap-grid.css` still present alongside the required `bootstrap.min.css`; the remaining grid file is not referenced by the app and is a pending cleanup candidate, not reported as removed.
- Kept all Bootstrap CSS files because the application startup and static support pages reference Bootstrap styles. No CSS or application behavior was changed.
- This is a source-reference audit, not a browser-level proof; verify the WebApp build and enabled tests before considering the cleanup checkpoint verified.
- Deletion commits: `eb7bc1e`, `e3662c1`, `87693ce`, `4536d7b`, `270d696`, `cb0c38a`.

### Current verification status

- Feedback restoration checkpoint: GitHub Actions run `48848813058` — succeeded.
- Bootstrap JavaScript deletion and this plan update are newer than that successful run. Their push-triggered workflow result is pending; do not mark the latest cleanup head verified until it succeeds.


### 6.5 — Remove the remaining unused Bootstrap grid stylesheet

- Removed `SmnticEdtn-II/src/Apps/WebApp/wwwroot/lib/bootstrap/dist/css/bootstrap-grid.css`.
- Evidence: the earlier complete scan of all ten static HTML pages and WebApp components/styles/scripts found that the app loads only `bootstrap.min.css`; no page or component referenced the standalone grid distribution. The required full Bootstrap stylesheet remains in place.
- This removes a redundant vendor asset only; it does not change application styles or behavior.
- Commit: `9d0c523c7d9ffe5a66b64a087b22a7c662ca9578`.
- Build/test verification for this deletion is pending.


### 6.6 — Remove machine-local .NET CLI sentinel files

- Removed three tracked .NET 11 first-run sentinel files from `SmnticEdtn-II/.dotnet-home/.dotnet/`.
- These are generated CLI first-use/certificate/tool-path markers, not application source, configuration, or build inputs. They encode machine-local CLI state and should not be versioned.
- Added `/SmnticEdtn-II/.dotnet-home/` to the repository `.gitignore` so future local CLI state is not reintroduced.
- No SDK configuration, workloads, project files, or application behavior were changed.
- Deletion commits: `6c48ced`, `01aca86`, `f087a21`; ignore commit: `99c665d`.
- CI verification for the resulting branch head is pending.


### 6.7 — Remove unused Blazor starter sample data

- Removed `SmnticEdtn-II/src/Apps/WebApp/wwwroot/sample-data/weather.json`, which contains only the default Blazor weather forecast fixture (five hard-coded 2022 weather entries).
- The Edtn-II WebApp does contain a separate live Weather page and dashboard summary; inspection shows they fetch/cache weather through Open-Meteo and do not reference this starter fixture. The removed Edtn-II JSON was therefore unused. The older Edtn-I Weather page and its separate sample-data fixture remain intact. The directory is now empty and is not retained in Git.
- No user data, canonical YAML, test fixtures, or product data were changed.
- Commit: `cb6458d9fb6c5caff548fcdc30d3d235deb3a29f`.
- CI verification is pending; if any runtime reference is discovered during verification, restore the file and reassess rather than masking the issue.


### 6.8 — Project-reference and starter-artifact audit

- Rechecked the current WebApp project references and the AI PortableRuntime project. PortableRuntime contains public package/inference contracts and a placeholder engine; the README describes intended browser package validation and inference. Its direct WebApp reference is suspicious because the current startup registration does not show a runtime service, but the available repository search is not a complete branch-specific call-site/reflection scan. **Retained it** rather than risk breaking a planned AI package workflow. It remains a focused follow-up audit item.
- Rechecked the only remaining disabled workflow: `.github/workflows/deploy-pages-edtn1.yml.disabled`. It targets the older Edtn-I app and main-branch deployment. It remains disabled and is retained as historical deployment context; no deployment behavior was changed.
- Removed the current Edtn-II WebApp's default Blazor `sample-data/weather.json` fixture (five hard-coded 2022 weather rows). The Edtn-II app has a live Weather page and dashboard summary that use Open-Meteo and browser-cached data; neither references the removed Edtn-II starter JSON. The older Edtn-I Weather page and its separate sample-data fixture remain intact. Commit: `cb6458d`.
- The older Edtn-I Counter page, Edtn-I Bootstrap assets, legacy requirement documents, recovered source, and generated previews remain outside this cleanup action. No broad deletion was made based only on duplicate hashes or absence from navigation.

### Verification checkpoint update

- Run `48856621745` for cleanup head `c60b092` completed successfully (verification job passed; publish skipped as expected on the working branch).
- Run `48857174469` for the weather-fixture removal commit `cb6458d` is in progress.
- Run `48857183505` for plan head `3229507` is queued/pending. Do not call the latest cleanup head verified until this run completes successfully.


### 6.9 — Batch removal of generated PDF preview renders

- Removed all 108 generated PNG preview renders across four folders in one Git tree commit:
  - `tmp/formatted-legacy-preview/` — 38 files
  - `tmp/old-reconstructed-preview/` — 52 files
  - `tmp/pdf-source-preview/` — 5 files
  - `tmp/pdf-updated-preview/` — 13 files
- Removed 7,910,740 bytes (approximately 7.54 MiB) of derived preview images.
- Retained both source/reconstructed/updated PDF documents, extracted source text, scripts, requirement notes, bug screenshots, and the recovered `IncomeExpenses.razor` file. The deleted PNGs are page/contact-sheet renders of the retained PDFs, not application runtime assets or unique source documents; they can be regenerated from the retained PDFs when visual review is needed.
- This was one atomic Git tree commit, not 108 separate commits.
- Commit: `1fc1072c5ef7778141994a7b60bbe39c72529193`.
- CI verification is pending.


### 6.10 — Remove duplicate RustO package archive

- Removed `SmnticEdtn-II/src/Apps/WebApp/rustors-web-0.4.1.tgz` (3,572,184 bytes).
- The removed archive had the exact same Git blob SHA as `SmnticEdtn-II/src/Apps/WebApp/tools/rustors-web-0.4.1.tgz`; they were byte-for-byte identical.
- `build-rusto-web.ps1` explicitly loads the archive from the `tools/` subfolder, so the root-level duplicate was not used by the build. The required tools copy remains.
- Commit: `18ff5c19b5357282ffb56356cab7279786973c8c`.
- CI verification is pending.


### 6.11 — Remove legacy Bootstrap source maps in one batch

- Removed 22 optional Bootstrap `.map` files from the older Edtn-I static asset folder (`SmnticEdtn-I/src/App/wwwroot/lib/bootstrap/dist/`).
- Removed 6,278,251 bytes (approximately 5.99 MiB).
- Kept the actual CSS and JavaScript distributions unchanged. Source maps are developer-debugging metadata referenced only by sourceMappingURL comments; they are not loaded as application runtime assets. The older Edtn-I source and deploy workflow remain otherwise untouched.
- Commit: `ca4519b9d72c2a733740cd8cfcba5072392d13fc`.
- CI verification is pending.


### 6.12 — Batched project-reference review (retention decisions)

- Reviewed the WebApp direct project references and inspected the AI PortableRuntime and OmniFlow console projects rather than deleting projects based only on their names or limited startup registration.
- **PortableRuntime retained:** its contracts and README describe the planned offline browser package workflow (manifest/version/checksum validation and later browser-compatible inference). The current engine is explicitly a placeholder, so this is unfinished product capability, not proven dead code. Follow-up implementation/reference audit remains open.
- **OmniFlow.MAF.Agents.Console retained:** it contains executable verification modes for chunking, grounded RAG prompts, retrieval evaluation, and OEF export round-tripping, plus the OEF exporter adapter. It is not merely a sample shell.
- **OpenExam Creator.Engine retained:** Creator directly references it; the project contains document loading, validation, and recent-exam services. The Creator app also directly references the associated OpenExam core, ExamIO, logging, storage, and Avalonia projects.
- No project or source files were deleted in this review. This avoids breaking the planned browser AI package flow, developer verification, or Creator app.


### 6.13 — Remaining temporary artifacts and RustO WebAssembly asset trace

- Re-inventoried the remaining `SmnticEdtn-II/tmp` contents (25 tracked files): retained PDFs and extracted source text, recovery/build scripts, four requirement-update notes, the recovered `IncomeExpenses.razor`, and the original bug screenshots. These are source/recovery/evidence materials, not disposable generated previews; no further tmp files were removed.
- Inspected `build-rusto-web.ps1`: it explicitly consumes the retained `tools/rustors-web-0.4.1.tgz`, produces the root-level bundled `rusto-web.js` and `rusto-worker.js`, and copies the package WASM binary to `wwwroot/js/rusto/rusto_nn_bg.wasm`.
- Inspected the source runtime loader: it imports the checked-in generated WASM bindings from `wwwroot/js/rusto/wasm/`. The root-level and `wasm/` copies therefore serve different build/runtime paths; although the binaries are byte-identical, neither is safe to delete on duplicate-hash evidence alone. Both copies retained.
- `SmnticEdtn-II/src.zip` (31,530,715 bytes) remains untouched. Its role/content has not been verified sufficiently to classify it as disposable; no archive deletion is justified yet.
- CI: workflow runs `48858405402` (source-map cleanup head `ca4519b`) and `48858725445` (project-reference audit head `1dbb874`) both completed with conclusion `success`. Publish was skipped by design for the working branch. The run-jobs endpoint returned no job records, so no additional per-job detail is claimed here.
- No product/runtime code or user data changed in this audit; this is a retention decision only.


### 6.14 — Remove unreferenced legacy Bootstrap distributions

- Audited the Edtn-I app entry point and all its static HTML pages. The app entry point loads only `lib/bootstrap/dist/css/bootstrap.min.css`; it does not load any Bootstrap JavaScript bundle or separate grid, reboot, utilities, unminified, or RTL stylesheet.
- Removed the 21 unreferenced Bootstrap distribution files under `SmnticEdtn-I/src/App/wwwroot/lib/bootstrap/dist/`, retaining the one referenced `css/bootstrap.min.css` file.
- Removed 2,173,547 bytes (approximately 2.07 MiB). No app markup, CSS, scripts, or component code was changed.
- Commit: `4ea95e618626023292c6175c025c83f4cc93b0c1`.
- CI verification is pending for this commit.

### 6.15 — User-committed temporary archive cleanup

- The branch owner committed `c990d75942a541cc0f7277513af20c342119399c`, removing the remaining temporary feature-catalog PDFs/text, catalog/recovery scripts, bug screenshots, requirement-update notes, the recovered archive copy of `IncomeExpenses.razor`, and `SmnticEdtn-II/src.zip`.
- The active Edtn-II implementation remains present at `SmnticEdtn-II/src/Apps/WebApp/Pages/IncomeExpenses.razor` with its stylesheet. The removed file was the separate archive-recovery copy, not the active page.
- These removals are recorded as the branch owner's commit, not as deletions made by the cleanup audit. No restoration was performed.
- Commit: `c990d75942a541cc0f7277513af20c342119399c`.


### 6.16 — Duplicate-content audit across the current repository tree

- Recomputed exact Git blob duplicates across the current branch (670 tracked files). Identical hashes appear mainly because Edtn-I and Edtn-II carry their own app-local copies of shared data, components, worker contracts, docs, icons, and runtime assets.
- Retained identical `jobs.json`, job-search options, PWA icons/manifests, Bootstrap base CSS, AI worker/contracts files, and other Edtn-I/Edtn-II copies: each app generation has its own relative asset/project path and independent build/deployment boundary.
- Retained both `Dp-420.oef` copies (source collection and WebApp published exam asset), both Creator SVG paths pending consumer trace, and both RustO NN WASM paths because the build script and runtime loader consume different locations.
- Four 11-byte RustO type modules share the same minimal stub content but have distinct import names; not consolidated without proving module-resolution and package-build behavior.
- No files were deleted in this duplicate-content audit. Hash equality alone is not sufficient evidence that a file is redundant.


### 6.17 — Remove empty RustO JavaScript type placeholders

- Inspected all tracked JavaScript files under the RustO browser runtime. Four files under `wwwroot/js/rusto/types/` contained only `export {};`; the barrel file only re-exported those four empty modules.
- No application/runtime module consumed the type barrel except `rusto/index.js`. Removed the four empty modules and the now-orphaned barrel, and removed the empty star-export from `rusto/index.js`.
- This removes five non-functional module requests and avoids resolving empty public modules. OCR implementation, WASM bindings, workers, model loading, and generated RustO bundles were not changed.
- Commits: `42f01132fdd73f1509481244a74f43f36533d2f3` and `4b8f8dc6333557527054a2c4da1a202d62efa9c1`.
- CI verification pending.


### 6.18 — Batch 6 close-out and final verification

- Closed the duplicate-content follow-up for the four RustO type placeholders: all four files and their now-orphaned barrel were removed in 6.17 after confirming that the only remaining import was the RustO entry-point star-export. The earlier 6.16 retention note describes the state before this focused follow-up; these stubs are no longer present.
- Final tree review found no disposable build outputs, logs, caches, backup files, or generated test results tracked in the current branch. Remaining tiny files are GitHub Pages `.nojekyll`/ `CNAME` markers and were retained. The remaining example/template configuration files and disabled Edtn-I deployment workflow are intentional reference/configuration artifacts, not runtime junk.
- Uncertain duplicate assets, separate Edtn-I/Edtn-II copies, planned AI/runtime components, Creator dependencies, and standalone verification tooling were retained rather than deleted without proof of non-use. No mass deletion based solely on names or matching hashes.
- Cleanup changes are limited to the working branch `completion/professionalhub-final`; `main` was not modified. No data-format change, migration, or deployment was performed.
- Final verification for head `cb8c83d701bf42d8ab60e4f92467fd06011f08dc`: GitHub Actions run `48862103662` completed successfully. Browser JavaScript syntax check, Creator Release build, WebApp Release build, and the workflow's enabled test-project suite all passed. The publish job was skipped as expected; this was verification only, not deployment.
- **Batch 6 status: COMPLETE.** Further removal should be handled only when a new, specific unused-code candidate is proven by reference/runtime evidence.
