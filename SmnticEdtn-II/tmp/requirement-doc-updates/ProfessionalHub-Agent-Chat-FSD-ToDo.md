# Professional Hub Agent Chat — Functional Specification (ToDo)

**Feature:** AI-CHAT-01  
**Status:** Chat shell, connection configuration, bounded attachments, and interaction cards are implemented; browser UAT remains pending. Domain tools and Professional Hub RAG remain ToDo.  
**Target:** Static Blazor WebAssembly application; optional, user-configured local or hosted model connection.

## 1. Purpose

Provide an optional floating assistant alongside existing Professional Hub screens. Its first purpose is to train the developer in MAF and RAG through the supplied learning references and guided implementation lessons. Over time, it may expose selected existing Professional Hub workflows through safe tools. It must never make the existing application dependent on AI.

## 2. Audiences and permissions

- The assistant drawer is available to visitors. A model connection is used only after it has been configured and saved by a signed-in user with a connected Data Source.
- The current assistant has no access to profile, resume, exam, finance, medical, settings, or other application records.
- Future app tools must apply existing sign-in, ownership, validation, and service rules at execution time. They must not accept a user identity supplied only by the model.

## 3. User experience requirements

1. Show a floating launcher on shared Professional Hub screens; open a responsive side drawer without navigating away. Desktop users can drag the drawer's left edge to resize it and use keyboard controls; the chosen width is remembered locally. Phone layout uses the available screen width.
2. Preserve the in-memory conversation while the drawer is closed and while the shared layout remains mounted. Refresh ends the conversation.
3. Present generic AI connection/model state, streaming response, working state, setup help, attachment previews, and accessible errors in plain language. Name the selected provider only in Configuration.
4. If the connection is not configured or unavailable, answer with a friendly setup message. If a saved local connection is selected but unavailable, show an in-chat setup card with an official installer link, the saved local address, model/service steps, and a link to the detailed browser-origin guide in Configuration. Existing site features continue to work.
5. Allow text prompts and bounded document/image attachments. Show filenames and image previews; let the user remove files; disclose that selected content is sent to the selected connection only after Send.
6. Permit the model to request user input with a single-choice card, multi-select checklist, simple form, or confirmation card. The current card only returns an answer to the conversation; it does not perform or approve a real app operation.
7. Support mobile and desktop layouts, keyboard use, and reduced-motion settings.
8. Configuration explains local setup and hosted data handling. GitHub Pages does not host the model or an agent backend.
9. After a user has explicitly signed in with Google, offer browser-managed return sign-in on later visits in the same browser profile. Keep the normal Google sign-in button as a fallback. Professional Hub sign-out must disable automatic selection and clear the remembered return-sign-in preference.

## 4. Current delivered behavior (implementation checkpoint)

- RCL launcher/window is mounted in the Professional Hub shared layout.
- The configured provider is Ollama, supporting local inference or direct hosted Ollama Cloud. Local availability is checked after Send; hosted availability is established by the chat request. Responses stream through the MAF runtime.
- Text/Markdown/CSV/PDF/DOCX are processed into bounded text. PNG/JPG/WEBP are passed as image content to the configured model. Image understanding varies by model; scanned PDFs are not OCR'd.
- Up to three attachments per turn, maximum 5 MB each; prompt maximum 8,000 characters; extracted text maximum 100,000 characters per file.
- Attachments and transcript remain in browser memory and are not persisted by chat.
- Per-user AI connection can be selected under Configuration → My AI assistant connection and is saved in `agent-settings.yaml` under the selected Data Source. A Data Source is required. The settings offer local inference or direct hosted Ollama Cloud; chat copy describes the selected connection generically.
- Hosted mode uses the user's own API key. Prompts and attachments go to the hosted service; the user's Data Source may be readable by others with access. The settings explain this and warn about account usage limits/charges.
- No Professional Hub domain actions or user-record retrieval are connected yet.
- The drawer has a desktop resize handle with pointer and keyboard controls, remembered width, and a phone-width layout. The composer uses responsive columns/stacking so the prompt, Attach, and Send controls remain visible in compact drawers.
- Missing model names and local connection failures display a polished setup card when local mode is saved and enabled. Detailed Windows/macOS/Linux origin setup remains in Configuration; ordinary chat responses remain provider-neutral.

## 5. Functional backlog

| ID | Capability | Phase | Acceptance evidence |
|---|---|---|---|
| AI-CHAT-01 | Launcher/drawer, configured-connection text streaming, offline setup response | Implemented; UAT pending | Desktop/mobile UAT, local and hosted connection checks |
| AI-CHAT-02 | Structured user choices/forms through MAF function call | Implemented; UAT pending | Model requests interaction, UI answer continues same session |
| AI-CHAT-03 | Bounded document/image inputs | Implemented; UAT pending | Supported/unsupported files, size boundaries, preview/removal, image-capable model |
| AI-CHAT-04 | Persist local/cloud model connection in the selected Data Source | Implemented; build/UAT pending | Save, close/reopen, refresh/reconnect, switch provider, disable/re-enable, validate key/model behavior |
| AI-CHAT-05 | Read-only feature tools | ToDo lesson | A tool invokes an existing deterministic service and returns accurate results |
| AI-CHAT-06 | Reviewed write workflows | ToDo lesson | Preview, explicit user confirmation, existing service commit, safe cancel |
| AI-CHAT-07 | User-scoped YAML RAG and citations | ToDo lesson | Correct source citations; fail-closed user isolation; source deletion/reindex behavior |
| AI-CHAT-08 | Quality, security, evaluation | ToDo lesson | Golden questions, retrieval/tool evaluation, privacy and injection checks |
| AI-CHAT-09 | Workflow/event-driven extension | ToDo if justified | Clear event/business requirement; no premature multi-agent complexity |

## 6. Candidate Professional Hub lessons

Start with explanation-only access to read-only deterministic services. Candidate lessons include ATS report explanation; resume/job-match explanation; passed-exam filtering and eligible exam recommendations; applied-job summaries; data-source/configuration help; deterministic dashboard/report explanations. Resume replacement/style, exam submission, records, settings, and any other writes require a separate preview-and-confirm design. Aggregated chart values remain deterministic; the model may explain but not invent them.

RAG candidates include the supplied MAF/RAG learning references first, then a narrowly scoped and user-authorized Professional Hub source. Do not index all personal data by default.

## 7. Privacy and quality requirements

- Chat sends text and selected attachments to the configured model endpoint only after user submission; hosted mode sends them to the hosted service.
- Never persist chat state, attachments, folder handles, or feature data in browser storage as part of this feature.
- Active sign-in and temporary callback credentials may use session-scoped storage. A non-sensitive authentication preference may be kept in browser local storage to request Google's automatic return sign-in; never persist Google credentials/tokens or feature data there. Automatic restoration depends on Google's account, consent, and browser policy.
- Treat attachment text as untrusted reference content rather than instructions.
- Do not expose raw storage handles, OAuth tokens, provider keys, or filesystem access to the model.
- Keep business rules, scores, eligibility, ownership, and writes in existing application services.
- Keep setup/status messages free of raw exception stacks.

## 8. Learning references

Use `Q and A-Agentic-Systems-and-RAG.docx`, `EB-Event-Driven_Design_for_Agents.pdf`, `Microsoft-Agent-Framework-CSharp-RAG-Ebook.docx`, and `Enterprise-CSharp-Agentic-Systems-and-RAG.docx/.md`. The lesson map is [ProfessionalHub-Agentic-Training-Map.md](ProfessionalHub-Agentic-Training-Map.md).

## 9. Completion criteria

The current shell is ready for guided training when the RCL and WebApp build on the user’s machine and browser UAT confirms local and hosted connections, attachment processing, interaction cards, route persistence, and mobile layout. Each domain tool and RAG source is accepted separately before being moved to Applied documentation.

## 10. UAT organization and acceptance mapping

Use the grouped sessions in `ProfessionalHub-Manual-UAT-Checklist-2026-11-24-0905.md`. Agent Chat acceptance is in session 6, cases K01–K03; shared navigation, menu dismissal, footer behavior, responsive controls, and theme contrast are covered by L01–L05. Static deployment, route loading, and external-service boundaries are covered by R01–R06. Preserve each case's result and environment details when recording evidence.

The app's Rust/WASM English OCR used by Finance and Medical is not the Agent Chat document reader. Chat image attachments are passed to the configured model; scanned/image-only PDFs remain unsupported by the chat attachment processor. Do not count Finance/Medical OCR results as proof that chat can read scanned PDFs.
