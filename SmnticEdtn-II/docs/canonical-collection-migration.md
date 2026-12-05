# Canonical collection migration

## Shared implementation

`Services/CanonicalCollectionStore.cs` provides a browser-hosted bridge from a legacy YAML collection to one canonical YAML file per record. It uses the existing `ICanonicalStorageProvider` and `ICanonicalYamlSerializer`; it does not introduce a Web API or server persistence.

Each collection uses a deterministic path:

- `Notes/Captures/{record-id}.yaml`
- `Reminders/Sticky/{record-id}.yaml`
- `Directory/People/{record-id}.yaml`
- `Stock/Items/{record-id}.yaml`
- `Vault/Entries/{record-id}.yaml`
- `Health/Prescriptions/{record-id}.yaml`
- `Vault/ReminderState/{encoded-key}.yaml`

Each file uses the same `{ canonical: { moduleName, entityFolder, entityId, lastModifiedUtc }, record }` envelope as the browser's existing canonical collection reader, so paged viewers and legacy read adapters can see the same per-record files. The storage provider's version token is retained by the UI and supplied on updates and deletes.

## Non-destructive first-use migration

On the first load, the store reads records through the existing collection API and ensures each stable record has its canonical per-record path. Existing canonical records are never overwritten by a collection snapshot. After this idempotent import check, it writes a collection-specific marker under `ProfessionalHubMigration/Markers`; the marker is outside the feature collection folder.

The marker is stored outside the collection folder so the browser's existing canonical collection reader never mistakes it for a feature record. It is important: once the feature has moved to canonical records, an explicitly deleted record must not be recreated from the untouched legacy collection on the next visit. If import is interrupted before the marker is written, a later load retries only missing records. The existing collection data and canonical record files are deliberately left unchanged unless a user explicitly edits or deletes a record; no migration step deletes source data.

## Migrated feature families

### Quick Capture

- Reads canonical per-record files after the additive first-use import.
- Saves edited rows individually using the last observed version token.
- Deletes rows individually when the user clears them from the spreadsheet.
- Preserves existing captures when the Task Center import callback adds newly imported rows.
- Rejects duplicate spreadsheet row IDs by assigning a new ID to the duplicate row.

### People Directory

- Uses the shared `Directory/People/{id}.yaml` collection for the Directory page and dependent finance, medical, vault, and stock readers/synchronizers.
- Person updates are version checked; deleting a person does not delete linked finance, medical, vault, or stock records.

### Stock, Vault, and prescription records

- Stock items use `Stock/Items/{id}.yaml`; Insights reads the same canonical collection.
- Vault entries use `Vault/Entries/{id}.yaml`; Stock resolves linked vault records from that collection.
- Prescription medicines use `Health/Prescriptions/{id}.yaml`; Stock resolves linked prescriptions from that collection.
- Vault reminder states use their existing composite key as the canonical identity; the browser-compatible path segment encoding safely escapes its separators.

### Sticky Reminders and finance-linked reminders

- Loads sticky notes from canonical per-record files.
- Persists only changed notes, avoiding whole-collection rewrites on every keystroke.
- Deletes one reminder with its observed version token and restores it in the UI if deletion fails.
- Finance balance synchronization deletes and recreates only the finance-generated reminders for the requested month; ordinary sticky notes and other months are retained.

## Progressive collection reads

`CanonicalCollectionStore.LoadPageAsync` uses the existing canonical collection page API and returns only the requested record page plus version tokens for those records. The underlying provider uses Local Folder file metadata, Google Drive page tokens, IndexedDB's `prefixModified` index, or localStorage metadata sidecars depending on the selected browser storage mode.

## LocalStorage paging metadata

IndexedDB continues to use its `prefixModified` index. The last-resort localStorage fallback writes a lightweight `ph-canonical-meta:` sidecar containing the record key, version, collection prefix, and modification time. Existing entries without a sidecar are parsed once to derive metadata and receive a sidecar without rewriting their original YAML payload.

## Cross-tab write coordination

For File System Access API-backed Local Folder and Google Drive handles, canonical write and delete operations serialize their read/version-check/write sequence through the browser Web Locks API when available. IndexedDB uses a read-write transaction for its compare-and-swap update, while the localStorage fallback uses a Web Lock when available. This reduces same-origin tab lost-update races; it does not claim transactional guarantees across different browsers/devices.

## Remaining migration

This is a feature-by-feature migration, not an application-wide completion claim. The shared People, Quick Capture, Sticky Reminder, Stock, Vault-entry, Prescription, and Vault reminder-state collections use the same canonical namespaces and envelope as the browser's existing canonical collection APIs. Medical Records and Finance use the existing browser canonical collection implementation. Additional feature families and remaining editor/lease lifecycle integrations still require review before the application-wide CRA objective can be considered complete. Original data is preserved during migration.
