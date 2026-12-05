# Professional Hub — Implementation Backlog

Updated: 2026-12-05  
Working branch: `assistant/professionalhub-import-fix-01`

This is the tracked completion list for the current Canonical Return Architecture (CRA), import, viewer, reporting, and presentation work. Items are not marked complete until implementation and the relevant verification are recorded.

## Architecture and data lifecycle

- [ ] **Application-wide CRA migration:** inventory every feature page/service that reads or writes feature collections through `SessionYamlStore`; migrate each entity family to `ICanonicalHome` checkout/return semantics, stable entity IDs/version checks, and lease release through `CanonicalComponentBase` (or an equivalent scoped application workflow). Keep existing YAML data readable and preserve Local Folder and Google Drive adapters.
- [ ] **CRA migration sequence and compatibility:** migrate one entity family at a time with backward-compatible reads and explicit verification. Do not introduce Web API persistence, a server dependency, silent data rewrites, or an unverified dual-write path.
- [ ] **Architecture governance:** expand dependency/isolation rules and automated architecture fitness tests. Cover forbidden UI/YAML dependencies in the core assembly, allowed dependency direction, module boundaries, persistence abstraction usage, and static-hosting constraints.
- [ ] **Lease lifecycle hardening:** test success, validation failure, exception, cancellation, conflict, navigation away, component disposal, and repeated checkout/return. Ensure every lease is returned or released exactly once.

## Import, OCR, and Task Center

- [ ] **End-to-end import verification:** manually run the exact “18 to review” screenshot/input through the UI in each supported tolerance mode; verify that only genuinely missing/invalid values are flagged and no values are invented.
- [ ] **Import move workflow regression:** verify repeated drag/drop operations, failed/cancelled drops, invalid destinations, duplicate drops, occupied cells, save, and Task Center restore against the actual spreadsheet model.
- [ ] **Unified OCR/task flow:** verify image OCR and supported document imports create one reviewable Task Center workflow, preserve source metadata and edited text, and do not create duplicate preview tasks.
- [ ] **Import screen regression:** verify file/text mode switching, multi-file selection, prescription medicines flow, and that the explicitly excluded Family Members, Health Records, and Record History areas remain unchanged.

## Exception reporting

- [ ] **Full exception query/report experience:** complete the query builder, filter/group/sort, report preview and exports for ingestion, validation, lease, storage, conflict, and provider exceptions. Keep Task Center runtime failures visible as a separate operational input where appropriate.
- [ ] **Exception coverage:** add representative and boundary tests for every exception family, severity, query operator, lookback, comparison, ranking, and export format.

## Viewer and editor

- [ ] **Career Workspace visual verification:** inspect `/career-workspace` in a real browser at desktop and narrow widths; verify loading, paging, empty/error states, preview, print, and navigation.
- [ ] **Legacy format fidelity:** document and improve the DOC/XLS preview limitations; verify DOCX/XLSX previews and print output separately.
- [ ] **Editor cursor/scroll investigation:** reproduce the reported pointer/cursor movement issue with a controlled test case. Verify editor event handlers, scroll containers, pointer capture, zoom, and browser/Visual Studio 2026 interaction before attributing a cause.

## Appearance and product identity

- [ ] **VS Code-style theme switch:** add the requested separate switch/behavior while preserving the existing theme system and its current selections. Apply the selected workbench surface palette coherently to body, menus, navigation, panels, editor surfaces, cards, borders, dialogs, inputs, and controls. Do not replace or regress existing themes.
- [ ] **Application heading caption / brand line:** add a concise, distinctive, professional caption that communicates the product promise: organizing data, structuring folders, and shaping information into something useful. Proposed direction: **“Organize your data. Structure your workspace. Shape what matters.”** Review placement, hierarchy, and responsive wrapping before finalizing.

## Verification and delivery

- [ ] Run the available automated tests and JavaScript syntax/behavior checks; record exactly what was run and what could not be run.
- [ ] Perform browser-level regression checks for Local Folder and Google Drive. Do not claim visual or full integration verification without running it.
- [ ] Deliver the complete changed-file list and a ZIP containing only changed/new files with original repository paths, once the implementation pass is ready.

## Explicit constraints

- Static Blazor WebAssembly / GitHub Pages deployment remains the target.
- **No Web API based persistence.** No server-side persistence dependency is to be introduced.
- Keep Local Folder and Google Drive support.
- Preserve existing YAML records and existing feature behavior; no destructive migrations.
- Do not push to `main`, merge, deploy, or trigger GitHub Pages deployment as part of this work.
