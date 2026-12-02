# Professional Hub Agent Chat — Technical Specification (ToDo)

**Feature:** AI-CHAT-01  
**Status:** Chat shell code and host integration are implemented. The last recorded verification reported an RCL build pass and a WebApp build blocked during SDK workload-resolver evaluation; treat that as historical evidence and rerun against the current branch. Browser UAT, app-domain tool adapters, and user-scoped RAG remain pending.  
**Target:** .NET 11 Blazor WebAssembly with reusable OmniFlow libraries.

## 1. Component architecture

| Component | Current responsibility |
|---|---|
| `OmniFlow.MAF.Agents` | Ollama local/cloud factory/runtime, sessions, streaming, tool support, document chunking/embeddings/retrieval/RAG primitives. Now accepts both prompt strings and typed `ChatMessage` content. |
| `OmniFlow.MAF.Agents.Razor` | Reusable floating launcher/drawer, chat transcript/composer, attachment contract, input card, citation and tool-trace components. No Professional Hub domain dependencies. |
| `ProfessionalHub` WebAssembly | Composition root; registers configured Ollama runtime, per-user persisted connection settings, renders launcher from shared layout, and provides PDF/DOCX/image attachment processing. |
| Existing domain services | Remain authoritative for ATS, job match, exam eligibility, data ownership, records, settings, and analytics. No chat adapters exist yet. |

## 2. Current file-level integration

- Core runtime: `src/Dependencies/OmniFlow/MAF.Agents/IAgentRuntime.cs`, `AgentRuntime.cs`. String prompts remain supported; typed overloads pass `ChatMessage` to MAF for multimodal input and structured-output work.
- Generic UI: `src/Dependencies/OmniFlow/MAF.Agents.Razor/Components/AgentChatLauncher.razor`, `AgentChatWindow.razor`, `AgentInteractionCard.razor`, `AgentCitationList.razor`, and `AgentToolTrace.razor`.
- Structured user input: the `ask_user_for_input` MAF function is limited to explicit interaction needs; its instructions prohibit showing function-call syntax to users, and the host validates titles, enum values, option/field counts, and option/field contents before rendering a card.
- Generic attachment contract/default reader: `Contracts/IAgentAttachmentProcessor.cs`, `BasicAgentAttachmentProcessor.cs`.
- User-selected connection contract: `Contracts/AgentConnectionSettings.cs` and `IAgentConnectionSettingsProvider`; the generic drawer loads the host-supplied setting when it opens and creates the MAF runtime using that endpoint/model/key.
- Professional Hub reader: `src/Apps/WebApp/Services/ProfessionalHubAgentAttachmentProcessor.cs` using PdfPig and OpenXML for PDF/DOCX text extraction and typed image content for PNG/JPG/WEBP.
- Persistent connection adapter: `src/Apps/WebApp/Services/AgentConnectionSettingsStore.cs`; stores the per-user profile via `SessionYamlStore` in `Configuration/agent-settings.yaml` and requires sign-in plus a connected Data Source. `agent-settings.yaml` is feature-gated by the AI assistant connection switch.
- Connection editor: Configuration → My AI assistant connection. Local and direct hosted modes share the provider-aware MAF factory. The agent drawer uses generic connection labels; provider-specific setup instructions appear in this editor only.
- Local setup guidance is shown only when Local is selected. Configuration prints the current site origin, explains localhost defaults, and provides OS-specific Windows user-variable, macOS `launchctl`, Linux systemd, and manual-process instructions with restart and verification steps. Users must allow the exact origin, without a wildcard. When a saved local connection has no model name or is unavailable, the chat displays an official installer link, saved endpoint, basic start/model steps, and points back to Configuration for origin access.
- The chat drawer is resizable on desktop through a left-edge pointer handle and Arrow/Home/End keyboard controls. Width is bounded against the viewport and remembered in browser local storage; phone layout fills the viewport and hides the handle. `wwwroot/agent-chat-resize.js` owns these browser interactions.
- Chat composer uses a two-column grid on wide panels and stacks at compact widths. The textarea uses `min-width: 0`; Attach and Send stay grouped and fully visible rather than being clipped at the drawer edge.
- Composition: `src/Apps/WebApp/Program.cs`, `src/Apps/WebApp/Components/Layout/MainLayout.razor`, and WebApp `_Imports.razor`.

## 3. Runtime sequence

1. The shared layout renders the RCL launcher; no route is added.
2. Opening/closing the drawer does not dispose its chat window. The shared layout owns the component lifetime; a full refresh clears conversation/session memory.
3. On drawer open, load current connection settings from the selected Data Source. If they changed since the existing conversation, recreate the runtime and clear session-scoped transcript/attachments.
4. On Send, validate prompt and prepared attachments. For a local endpoint, request `GET {Endpoint}/api/tags`; for direct cloud, send the authenticated chat request (no preliminary model-list call).
5. If the local endpoint is unavailable/CORS-blocked, show generic connection help and retain prepared attachments for a retry. Direct cloud errors are shown generically; hosted CORS and account/model access need browser UAT.
6. If reachable, create one `AgentSession` for this window instance and build a typed `ChatMessage` from `TextContent` plus `DataContent` for images. Extracted document content is explicitly delimited as untrusted source material.
7. Run MAF `RunStreamingAsync(ChatMessage, session, token)` and update the transcript progressively.
8. If the MAF `ask_user_for_input` function is called, validate bounds, render `AgentInteractionCard`, await user input, and return a serialized answer to the same tool call/session. The current tool is conversational only.
9. Cancellation/error is shown in friendly terms; raw exceptions are not rendered. Transcript and uploaded bytes are not persisted.

### Google return sign-in

- After a successfully validated Google sign-in, store only a non-sensitive boolean preference (`professionalhub.google.automatic-sign-in`) in browser `localStorage`. Do not store an ID token, access token, profile, or feature data there.
- Keep active identity and temporary OAuth callback credential/nonce in `sessionStorage`; the existing session therefore survives refresh in the same tab and is discarded when that tab session ends.
- On a later app visit, if the preference exists, initialize Google Identity Services with `auto_select: true` and request its browser-managed automatic sign-in. Validate the returned credential with the existing signature, audience, issuer, expiry, and nonce checks before creating the session.
- If browser storage, Google consent/account state, FedCM/browser policy, or GIS automatic sign-in is unavailable, keep the explicit Google button usable. Do not block app startup on automatic sign-in.
- Professional Hub sign-out removes the preference and invokes `disableAutoSelect()` to prevent an automatic sign-in loop. A user's Google browser session is separate and is not signed out by Professional Hub.
- This restores only within a compatible browser profile; it does not synchronize a Professional Hub session across devices or browsers.
- The `/auth/callback/google` route exclusively verifies and consumes the one-time credential and nonce. App-wide `getUser()` checks must not inspect or clear pending callback state, because they can run before the callback page and race the explicit sign-in completion.

## 4. Limits and data handling

- Maximum three attachments per turn; 5 MiB per file; 8,000 prompt characters; extracted text capped at 100,000 characters per file.
- Supported extension families: PDF, DOCX, CSV, TXT, MD, PNG, JPG/JPEG, WEBP. This current code trusts extension for dispatch; MIME/signature validation is a hardening item before public rollout.
- PDF extraction in the Agent Chat attachment pipeline is text-based; scanned/image-only PDFs return a clear unsupported message. This is separate from the Rust/WASM English OCR path used by Finance and Medical; OCR is not wired into chat attachments.
- Image model capability differs by installed Ollama model; validate actual model behavior in UAT.
- Attachments are sent only when user presses Send, to the configured local or hosted endpoint. UI includes per-turn disclosure and removal controls.
- Connection settings including cloud API key are stored in the user's selected YAML Data Source. The cloud key is not encrypted by the current storage layer; the editor warns that anyone with Data Source access can read it. The browser necessarily uses that user-provided key for direct hosted requests. The app has no server-side secret vault.
- Ollama documents direct cloud API at `https://ollama.com/api` using an `Authorization: Bearer` API key; the current MAF OllamaSharp client targets the service root `https://ollama.com` and sends that bearer header. Verify real hosted-origin CORS and model behavior during UAT.
- Chat/session is component memory only. No JSON/YAML/browser persistence is added.

## 5. Ollama and static hosting boundary

- Provider implementation is Ollama, with local inference or direct hosted Ollama Cloud selected by the user in Configuration. Per-user mode, endpoint, model, enabled state, and hosted key are saved in `Configuration/agent-settings.yaml` through the host `IAgentConnectionSettingsProvider`.
- Local inference targets the user’s own machine, ordinarily `http://127.0.0.1:11434`. GitHub Pages serves static assets and does not run Ollama or backend code.
- A deployed HTTPS website is a different browser origin. Each user may need to allow the exact Professional Hub origin in Ollama’s `OLLAMA_ORIGINS`, then restart Ollama. Verify current Ollama/browser behavior on each target browser; localhost success alone does not prove deployed access.
- Never embed a shared API key or server secret in WebAssembly assets.

## 6. Reusable RCL contract and constraints

- Consumers register `AddOmniFlowAgentChat()` plus their `IAgentRuntime`/`IAgentFactory` configuration and render `<AgentChatLauncher />` once in a shared layout.
- Consumers may replace `IAgentAttachmentProcessor` to add safe local readers.
- Consumers may implement `IAgentConnectionSettingsProvider` to load their own per-user configuration, or use the configured-options fallback. Connection persistence remains the host application's responsibility.
- The RCL may not reference Professional Hub service types. Generic components for citations and tool activity exist, but no real RAG source or domain-tool event currently supplies them.
- Current chat-specific MAF runtime is created with one bounded `ask_user_for_input` tool. It receives no app service, storage service, auth principal, or user records.

## 7. Planned tool architecture

For each feature lesson, create an app-specific tool adapter in WebApp, inject the existing deterministic service, validate a bounded DTO, obtain identity from the established auth context, enforce ownership inside the service, and return a small structured result. Read tools come first. Any write requires a visible preview and an explicit confirmation event before the deterministic service is called. A conversational confirmation card alone must never commit a change.

Initial candidates: ATS/match report explanation; passed-exam exclusion and exam recommendation; applied-job summary; user-approved configuration help; deterministic analytics explanation. Add no tool without a matching UX and UAT case.

## 8. Planned RAG architecture

1. Select one narrow source and enforce the authenticated user/source boundary before loading records.
2. Reuse `IDocumentReader`, `ITextChunker`/`TextChunker`, `ITextEmbeddingService`/`OllamaTextEmbeddingService`, `IEmbeddingIndex`, `IRetrievalService`, `RagPromptBuilder`, `IRagAnswerService`, and `RetrievalEvaluator`.
3. Attach source id, authorized owner scope, document label, chunk order/offset, and content hash to chunks. Do not rely on prompt text for access filtering.
4. Bound retrieval count and passage size; frame retrieved passages as untrusted data.
5. Return citations separately from generated prose and render only sources the current user can reopen.
6. Define delete/reindex lifecycle and index memory limits before using personal records. Existing `InMemoryEmbeddingIndex` is educational and non-durable.

## 9. Learning sequence and acceptance gates

Follow the lesson map in [ProfessionalHub-Agentic-Training-Map.md](ProfessionalHub-Agentic-Training-Map.md): runtime/streaming, RCL behavior, function tool, deterministic read tool, reviewed write, multimodal, one-source RAG/citations, evaluation/security, and only then event-driven or orchestration patterns. Each lesson includes exact files, code walkthrough, optional test, practice variation, and manual UAT.

Current code verification: MAF.Agents.Razor builds successfully. The WebApp build could not complete in this environment because MSBuild failed evaluating project-reference target frameworks (`SDK WorkloadAutoImportPropsLocator`/`WorkloadManifestTargetsLocator` resolver paths); it reported no C# source errors. User machine build and browser UAT remain required.

## 10. UAT mapping and deployment checks

The current grouped manual checklist is `ProfessionalHub-Manual-UAT-Checklist-2026-11-24-0905.md`. Exercise chat panel behavior in K01–K03 (desktop resize and keyboard control, compact composer, connection setup/error states); shared navigation and theme behavior in L01–L05; and static deployment/network boundaries in R01–R06. Check the direct deployment route and model/CORS behavior in the actual GitHub Pages origin; localhost success does not establish deployed-origin compatibility.

Do not require a separate Agent Chat or OCR server deployment for the static application. The chat runtime calls the user-selected local Ollama endpoint or hosted Ollama Cloud directly from the browser. The separate Finance/Medical OCR runtime packages Rust/WASM with the app and fetches/caches English model assets; that OCR path is not available to chat attachments.
