# Canonical collection migration

## Shared implementation

`Services/CanonicalCollectionStore.cs` provides a browser-hosted bridge from a legacy YAML collection to one canonical YAML file per record. It uses the existing `ICanonicalStorageProvider` and `ICanonicalYamlSerializer`; it does not introduce a Web API or server persistence.

Each collection uses a deterministic path:

- `Personal/QuickCapture/{record-id}.yaml`
- `Personal/StickyReminders/{record-id}.yaml`

Each file contains a small envelope with the stable record ID, the feature record, and its last-modified timestamp. The storage provider's version token is retained by the UI and supplied on updates and deletes.

## Non-destructive first-use migration

On the first load, the store reads the old collection YAML and copies records that do not already exist at their canonical paths. It never overwrites an existing canonical record from the legacy collection. After the copy succeeds, it writes `_migration.yaml` in the collection folder.

The marker is important: once the feature has moved to canonical records, an explicitly deleted record must not be recreated from the untouched legacy file on the next visit. If import is interrupted before the marker is written, a later load retries only missing records. The legacy collection file is deliberately left unchanged and is not deleted.

## Migrated feature families

### Quick Capture

- Reads canonical per-record files after the additive first-use import.
- Saves edited rows individually using the last observed version token.
- Deletes rows individually when the user clears them from the spreadsheet.
- Preserves existing captures when the Task Center import callback adds newly imported rows.
- Rejects duplicate spreadsheet row IDs by assigning a new ID to the duplicate row.

### Sticky Reminders and finance-linked reminders

- Loads sticky notes from canonical per-record files.
- Persists only changed notes, avoiding whole-collection rewrites on every keystroke.
- Deletes one reminder with its observed version token and restores it in the UI if deletion fails.
- Finance balance synchronization deletes and recreates only the finance-generated reminders for the requested month; ordinary sticky notes and other months are retained.

## Cross-tab write coordination

For File System Access API-backed Local Folder and Google Drive handles, canonical write and delete operations serialize their read/version-check/write sequence through the browser Web Locks API when available. IndexedDB uses a read-write transaction for its compare-and-swap update, while the localStorage fallback uses a Web Lock when available. This reduces same-origin tab lost-update races; it does not claim transactional guarantees across different browsers/devices.

## Remaining migration

This is a feature-by-feature migration, not an application-wide completion claim. Shared data families such as People Directory, Medical Records, Finance, Stock, and Vault still require coordinated migration of all writers and readers before their legacy collection files can be retired. Their original YAML data must remain untouched during that work.
