# ProfessionalHub Product UX and Data Lifecycle Standard

## Product structure

ProfessionalHub is organized into five user-facing areas:

1. **Career** — resume tools, applied jobs, career workspace and documents.
2. **Learning** — exam suite, practice, attempts and certificates.
3. **Personal Life** — income and expenditure, medical records, household stock, people, vault and payments.
4. **Productivity** — tasks, quick capture, reminders, reminder history, communications and exception reports.
5. **Reports & Settings** — insights, settings, data sources and configuration.

The Home page is the starting point. The Explore menu groups the feature areas. Existing routes must remain reachable while navigation is reorganized.

## Help without visual clutter

Help must be available at the point where a user needs it, but it must not decorate every field with a question-mark button.

Use three levels:

- **Screen help:** one visible help entry near the page title or in the persistent Help Assistant. Explain the page purpose, what the user can do, and the normal next step.
- **Group help:** a short explanation beside a complex section heading, preferably expandable inline. Use it when a section has multiple related controls or a non-obvious workflow.
- **Field help:** provide concise helper text under a field for common instructions. Use a contextual help trigger only for fields whose meaning, format, privacy impact or consequences are not self-evident.

Rules:
- Never automatically add help icons to every input, select or textarea.
- Do not repeat the same explanation at screen, group and field levels.
- Keep help collapsed until requested; support keyboard and touch interaction.
- Explain technical terms in plain language and include an example where it helps.
- Preserve authored HelpTip, HelpAssistantTooltip and page-level help controls.
- Help must explain what happens to the data, where it is stored, and whether an action is reversible when that matters.

## Data lifecycle acceptance standard

Every user-facing feature that creates or manages a record must be assessed against this lifecycle:

1. **Create** — the user can add a valid record with clear required-field guidance.
2. **Read** — saved records can be found, opened and understood; lists show useful empty, loading and error states.
3. **Update** — the user can edit a saved record and receive confirmation that the change was saved.
4. **Delete or archive** — the user can remove a record or archive it where history, auditability or recovery is important. Destructive actions require clear confirmation.
5. **Persistence** — records remain available after refresh and follow the selected storage provider's documented behavior.
6. **Feedback** — save, update, archive and delete actions report success or failure; never show success when the operation failed.
7. **Recovery and export** — where the data is important, explain backup/export and recovery options.

Not every feature needs a delete button. For certificates, financial history, medical history, audit logs and other records where retention matters, use archive, void, correction or another domain-appropriate action rather than silently erasing history. Explain retention behavior to the user.

## Definition of ready for each screen

A screen is not ready for release merely because it renders. Verify:
- The purpose and next action are clear.
- Screen-level help is available without crowding the page.
- Complex groups have optional group-level guidance.
- Only genuinely confusing fields have contextual help.
- Controls are labelled, readable, keyboard accessible and usable on mobile.
- Loading, empty, validation, success and failure states are present.
- Every record operation supported by the feature works against the selected storage provider.
- Create/read/update/delete-or-archive behavior is tested, including refresh persistence.
- No action reports success before its storage operation succeeds.

## Release discipline

This standard is an acceptance target, not a claim that every existing screen already passes. Track each screen and its data operations against it. Preserve existing records and routes while improving the experience. Do not remove a feature merely to simplify navigation. Do not publish until critical screens have been tested in a real browser and the storage, authentication and backup behavior is verified.
