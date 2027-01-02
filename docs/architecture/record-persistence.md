# ProfessionalHub record persistence architecture

Status: Adopted direction; migration in progress.

## Decision

ProfessionalHub remains a static Blazor WebAssembly application hosted on GitHub Pages. It does not add a Web API, server, Python runtime, or new hosting dependency.

Ordinary module-owned business records have one logical source of truth: the canonical record identified by the tuple `(module, entity, stable ID)`. Notepad is an editor for those records, not a second business-data store. A record edited in Notepad and in its module screen must resolve to the same canonical identity and path.

The selected user provider remains the durable storage boundary (mapped local folder or Google Drive). YAML remains the portable durable representation. Existing provider mapping and configuration are preserved.

## Application API

`ModuleRecordRepository` is the application-facing facade for ordinary record reads, paged/list reads, saves and deletes. It delegates to `CanonicalCollectionStore`, which owns canonical paths, metadata envelopes, optimistic version checks, provider I/O and read-after-write verification.

Save outcomes are typed (`Saved`, `Conflict`, `NotReady`, `FeatureDisabled`, `Failed`). Callers must not infer success by inspecting human-readable status strings. Autosave accepts incomplete drafts; stable identity is required, while domain validation is reserved for explicit user actions.

All module screens and Notepad must migrate to this same facade and the same module/entity/id mapping. Legacy month-file and direct shelf adapters must not remain alternate writers for migrated ordinary records. Specialized stores (provider configuration, encrypted/file payloads, exam-attempt recovery, and other non-record assets) remain specialized where their data model requires it.

## Performance and consistency invariants

- Read one record by deterministic path when opening/editing it; do not enumerate a collection for a single-record read.
- Use bounded paging for collection views and bounded concurrency for bulk reads.
- Use stable IDs; never identify a record by row position or display text.
- Use optimistic version tokens to prevent silent lost updates.
- Verify provider writes through the canonical path before reporting a durable save.
- Do not block closing an editor on unrelated authorization UI or a background refresh.
- A monthly screen is a filtered/indexed view over canonical records, not a second copy of those records.
- Preserve the user's selected provider and mapping; do not reset user data as part of migration.

## Browser cache and synchronization

The browser may cache read metadata and provider handles, but a cache is not a second business-data authority. Do not add an IndexedDB mirror/outbox until its transaction, replay, conflict, quota, and crash-recovery semantics are implemented and tested. In the current provider model, a save is reported successful only after the selected canonical provider acknowledges and verifies the write. Offline queueing is not claimed.

## Migration sequence

1. Introduce the typed shared repository contract.
2. Migrate each module screen and its Notepad adapter together, preserving the existing canonical path and stable IDs.
3. Remove obsolete ordinary-record month-file/direct CRUD paths only after all consumers of that collection have moved.
4. Validate reopen/refresh, draft autosave, same-record visibility, delete, conflict, permission restoration, and both supported provider modes.
5. Only after migration and verification, perform any requested test-data cleanup while preserving provider configuration.

## Non-goals

No Redux requirement. Dependency-injection lifetime (scoped/singleton) is not itself a state-management architecture. No REST API or server-side persistence is introduced.
