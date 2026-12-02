# Spreadsheet Imports and Communications: Functional and Technical Requirements

**Status:** Requirements aligned to the current Professional Hub WebAssembly application and integration boundaries.
**Last updated:** 1 December 2026

## Scope

Applies to First Tab grid/template flows and Second Tab Excel import controls across Medical Records, Income & Expenditure, and every module using the shared import control. Modules lacking a Second Tab should be provisioned with the same import workflow and the First Tab mapper where a grid exists. Also records current Gmail and LinkedIn communication integration behavior.

## First Tab: standard template and saved mapper

- Keep a downloadable standard template whose columns are derived from the existing grid fields. The standard upload populates the grid and continues to allow manual grid entry/editing.
- Provide a Template Mapper configuration option. A mapper associates source headings with existing target grid fields and can be saved/reused.
- Mapper input may be CSV, TXT, XLSX, PDF, or DOCX. Image files are excluded. Users review mapped values in the grid before saving.
- Users choose standard-template upload or a saved mapper; mapping does not change the target grid schema.

## Second Tab: configured templates and dynamic sheet

- Provide Template Configuration to create unlimited named templates. Users paste plain-text/tab-separated headers, edit them with tab spacing, add columns manually, and save.
- Hide the spreadsheet control before a successful template match. The user can choose Upload File or Paste Free Text; only the selected input is shown. The text area wraps vertically and preserves tab spacing.
- Support the module's supported PDF, DOCX, XLSX, CSV, TXT and image parsing paths. An explicit Submit to Task Center action starts processing; file selection or text entry alone must not start it.
- Parse the input's header row and compare it to configured second-tab templates. On a match, create the dynamic spreadsheet columns from that template and populate extracted values. On no match, stop processing and explain that no template matched.
- Submit all second-tab work to Task Center regardless of file type. Use stable progress animation and a prominent in-progress notice. On return, populate only the Excel sheet control; do not silently write business records.

## Task Center execution boundary

The current shared component performs parsing in the browser and records task status locally. This does not provide a durable server queue: reload, closing the tab, or browser termination can interrupt work. UI copy and acceptance criteria must reflect this until a server worker, durable task store, and result callback are implemented. Durable long-running processing needs persisted task identity/status, retry/failure handling, and a secure result delivery path.

## Configuration and data

- Store user-created template and mapper definitions through the selected user data source/configuration model, scoped to the signed-in user.
- Preserve the separation between Local Folder and Google Drive data sources. Switching providers must not imply copying or merging data. A deleted/unavailable local folder must allow choosing/reconnecting another provider without removing source files.
- Browser IndexedDB/local storage is limited to signed-in user/session state and necessary browser cache; durable YAML feature/configuration data belongs in the selected Local Folder or Google Drive provider.

## Gmail Compose Email

- Send through the Gmail API using the currently signed-in Google identity; do not ask users to choose a different account.
- If provider authorization presents an account picker, validate the selected identity against the signed-in identity before sending. Reject mismatches with a clear user-facing message and do not expose raw exceptions.
- Lock/display the From address as the signed-in identity. Report success only after the API confirms the send.

## LinkedIn publishing configuration

- Configuration UI includes Client ID, Redirect URI, API version, member author URN, and profile URL, saved with communication settings.
- Direct publishing is not available in the static WebAssembly client alone. Authorization-code token exchange needs a protected client secret and publishing calls need approved LinkedIn permissions. Implement token exchange and post creation in a secure server-side service; never place a client secret in browser storage or YAML.
- Until that service and LinkedIn app approval exist, configuration may be saved but must not imply that posts were published.

## Acceptance references

Use `ProfessionalHub-Manual-UAT-Checklist-2026-11-24-0905.md`, section S, plus Finance F04-F05 and Medical G04-G05. Verify standard upload/manual entry, mapper reuse, template creation/match/no-match, explicit task submission for all input types, return-to-sheet-only behavior, and honest interruption handling. For communications, verify Gmail identity matching and the LinkedIn server-side prerequisite.
