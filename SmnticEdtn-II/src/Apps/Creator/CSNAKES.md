# Creator — direct Python Document Intelligence integration

## Runtime boundary

Creator calls the Python Document Intelligence package in-process through CSnakes. No HTTP server, REST endpoint, tunnel or cloud service is used for local document processing.

```text
Creator source import
    |
PythonDocumentImportService
    |-- progressive JSONL event reader (byte-offset tailer)
    |-- Creator question review and explicit user approval
    |
PythonDocumentIntelligenceService
    |
CSnakes generated DocintelBridge binding
    |
python-document-intelligence/src/docintel/csnakes_adapter.py
    |
generic progressive source dispatcher
    |-- PDF page/content blocks (optimized page-level resume)
    |-- DOCX paragraphs, tables and images
    |-- PPTX slides, tables and images
    |-- XLSX/XLSM and CSV rows
    |-- TXT and Markdown chunks
    |
bounded producer/handler queue + durable checkpoints
    |
JSONL progress + record_completed events
```

The Python core remains domain-neutral. The Creator bridge applies question interpretation as a downstream policy. Other applications can supply their own record-boundary detector and handler through the generic pipeline.

The Python repository is pinned as a Git submodule at
`SmnticEdtn-II/src/Dependencies/PythonDocumentIntelligence`. The integration branch pins the current Python `main` revision. Update the submodule pointer whenever a new Python core revision is validated.

Initialize it after cloning:

```powershell
git submodule update --init --recursive
```

## Progressive import behavior

For PDF, DOCX, PPTX, XLSX/XLSM, CSV, TXT and Markdown, Creator calls
`ExtractQuestionsJsonlWithProgress`. Python appends and flushes one JSONL event
per progress update or completed question record. Previously checkpointed
records are replayed on resume; new records are published while later source
units continue processing.

The producer identifies complete logical records and durably hands them to
the bounded handler queue. Checkpoints preserve completed records and pending
assembly. PDF continues to use its optimized page-level resume path; other
registered formats use the generic source-unit pipeline.

Creator tails only newly appended JSONL bytes and retains an incomplete trailing
line between polls. It does not reread and recount the entire progress file on
each poll. The Task Center displays completed question records while extraction
continues, allowing review and editing without blocking the Creator workspace.
User approval is still required before questions are imported into an exam.

### Progressive format boundaries

- PDF uses Docling and EasyOCR by default in the progressive question path.
- DOCX/PPTX preserve native text, tables, embedded image bytes and their source context. Per-image OCR within these progressive adapters remains a follow-up validation item.
- Standalone raster images retain the established OCR-first extraction path.
- Legacy binary DOC/XLS and formats without a progressive source adapter retain the existing extraction fallback.
- The standard question-template spreadsheet workflow remains separate from source-document import.

## First-use environment

Python initialization is lazy: Creator does not download Python or install Python packages at ordinary startup. The first source-document import initializes the CSnakes environment:

- CPython 3.12 is provisioned through the CSnakes redistributable locator.
- A virtual environment is created under `%LOCALAPPDATA%\\OpenExamSuite\\Python\\venv`.
- Dependencies from `python-requirements.txt` are installed into that environment.
- EasyOCR model weights are downloaded on the first image OCR operation and cached by EasyOCR.

The first document import therefore requires internet access for runtime/dependency provisioning. Later runs reuse the local environment and cached models. This is local provisioning, not cloud processing.

## Verification status

- Python Document Intelligence `main`: standard tests and Ruff passed; real Docling integration and real EasyOCR integration passed together in GitHub Actions run `50811682440` (validated code commit `59da8b5`; subsequent README/roadmap changes are documentation-only).
- ProfessionalHub branch `completion/professionalhub-final` pins the validated Python core.
- Creator restore, Engine tests, application build and Windows desktop publishing passed in GitHub Actions run `51113108013`.
- The same run's `verify-windows-csnakes-runtime` job successfully exercised the actual in-process CSnakes runtime. This verifies runtime initialization and bridge invocation in CI.

CI does **not** launch the interactive Creator desktop and complete representative real-document imports through the Task Center. Those end-to-end acceptance checks remain outstanding.

## Windows acceptance test — still required

On the Windows development machine, from the repository root:

```powershell
git checkout completion/professionalhub-final
git pull
git submodule update --init --recursive

dotnet test SmnticEdtn-II/src/Tests/OpenExam/Creator.Engine.Tests/Creator.Engine.Tests.csproj -c Release
dotnet build SmnticEdtn-II/src/Apps/Creator/Creator.csproj -c Release
```

Then launch Creator and import representative PDF, DOCX, PPTX, XLSX, CSV and Markdown documents. Confirm first-use CPython provisioning, progressive records appearing in Task Center while Creator remains usable, correct table/image context, stop/resume behavior, review-draft persistence, final review and explicit import approval. Test standalone images separately to verify the established OCR-first path. Repeat after restarting Creator to confirm the local environment is reused.

Production readiness remains open until this Windows desktop and real-document acceptance test passes.

## Local Qwen2.5-VL visual understanding

Creator's progressive record handler can run Qwen2.5-VL locally for images associated with each completed logical record. It adds observation-only metadata to the record before the checkpoint is committed and the JSONL record is published. It does not generate answers or options in this integration shot.

The model and projector are not bundled or downloaded by Creator. Configure the model files on the Windows machine using user-scoped environment variables:

```cmd
setx DOCINTEL_VISION_MODEL_PATH "D:\Models\Qwen2.5-VL-3B-Instruct-Q4_K_M.gguf"
setx DOCINTEL_VISION_MMPROJ_PATH "D:\Models\mmproj-Qwen2.5-VL-3B-Instruct-f16.gguf"
setx DOCINTEL_VISION_GPU_LAYERS "8"
```

Replace the example model paths with the actual local files, then restart Creator so it receives the updated environment. Both model-path variables are required. If they are absent, extraction and review continue without local vision. The default GPU offload setting is 8 layers; reduce it if the GPU runs out of memory.

For Windows x64, first-use pip provisioning installs the tested `llama-cpp-python` 0.3.36 CUDA 12.4 wheel together with its CUDA runtime and cuBLAS wheels. The runtime registers those package DLL directories before importing llama.cpp. The process caches one model instance for the configured paths and serializes inference calls so repeated image records do not reload the 3B model.

The Task Center keeps the original image and shows the model's visual description, readable text, visible relationships, and ambiguity notes. These are observations, not verified answers. Visual records remain flagged for human review. Confidence is deliberately marked uncalibrated.
