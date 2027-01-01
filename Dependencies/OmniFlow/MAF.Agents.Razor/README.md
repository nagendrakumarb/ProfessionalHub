# OmniFlow.MAF.Agents.Razor

Reusable Blazor UI for applications using `OmniFlow.MAF.Agents`. The library provides a floating assistant launcher and responsive side drawer; it does not depend on Professional Hub domain services.

## Implemented in this learning shell

- `AgentChatLauncher`: floating launcher and in-app drawer. The window remains mounted while closed, preserving its in-memory conversation as the user navigates within the shared layout.
- `AgentChatWindow`: Ollama-only streaming chat through `IAgentFactory`, `IAgentRuntime`, and `AgentSession`. Ollama availability is checked only after the user sends a message; failures show setup guidance instead of a stack trace.
- Structured human input through the MAF `ask_user_for_input` function tool. `AgentInteractionCard` renders single choice, multi-select, simple forms, and confirmation. These cards return conversational input only; they are not connected to app actions.
- Bounded attachment flow: up to three files, maximum 5 MB each. The generic reader accepts text, Markdown, and CSV, and Professional Hub supplies PDF/DOCX extraction and PNG/JPG/WEBP image content. Image understanding depends on the selected Ollama model. Scanned PDFs are not OCR processed.
- Attachment preview/removal and a disclosure before sending content to the local Ollama process. Prompts are capped at 8,000 characters and extracted text at 100,000 characters per file.
- Responsive drawer and form controls, keyboard submission, accessible status updates, and reduced-motion support.
- Typed `ChatMessage` overloads in the MAF runtime allow text and multimodal `AIContent` to pass through the library without stringifying image bytes.

The chat and session are in component memory only. Refreshing or leaving the app ends that conversation. This feature does not read or write Professional Hub records.

## Deliberately still learning work

- Wire read-only Professional Hub actions through narrowly scoped tools which call existing deterministic services.
- Add previews and explicit approval for any future write operation.
- Connect the existing RAG pipeline to a user-selected, authorized source; add source metadata, citations, and visible retrieval results.
- Add evaluation examples and optional unit/component tests during the corresponding lesson.
- Verify local Ollama access from localhost and the deployed GitHub Pages origin in the user's browsers. The user runs Ollama on their own device and must allow the exact website origin; the static website does not host Ollama or a backend.

## Add the library to a Blazor app

Reference this project, add `using OmniFlow.MAF.Agents.Razor.Components;`, register `AddOmniFlowAgentChat()` and the app's MAF/Ollama runtime, then render `<AgentChatLauncher />` once in the shared layout. Apps may register their own `IAgentAttachmentProcessor` for additional safe formats. Do not put provider secrets in a static WebAssembly bundle.
