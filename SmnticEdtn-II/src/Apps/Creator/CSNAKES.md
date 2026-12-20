# Creator — direct Python Document Intelligence integration

## Runtime boundary

Creator calls the Python Document Intelligence package in-process through CSnakes. No HTTP server, REST endpoint, tunnel or cloud service is used for local document processing.

```text
Creator source import
    |
PythonDocumentImportService
    |  maps generic extraction into Creator's review model
PythonDocumentIntelligenceService
    |
CSnakes generated DocintelBridge binding
    |
python-document-intelligence/src/docintel/csnakes_adapter.py
    |
DocumentIntelligenceManager
    |-- Docling extraction and native structure
    |-- optional EasyOCR observations attached to image blocks
    |-- context-preserving processing decisions
    |
Structured JSON result
    |
Creator review dialog and explicit user approval
```

The Python repository is pinned as a Git submodule at
`SmnticEdtn-II/src/Dependencies/PythonDocumentIntelligence`. Initialize it after cloning:

```powershell
git submodule update --init --recursive
```

## First-use environment

Python initialization is lazy: Creator does not download Python or install Python packages at ordinary startup. The first source-document import initializes the CSnakes environment:

- CPython 3.12 is provisioned through the CSnakes redistributable locator.
- A virtual environment is created under `%LOCALAPPDATA%\OpenExamSuite\Python\venv`.
- Dependencies from `python-requirements.txt` are installed into that environment.
- EasyOCR model weights are downloaded on the first image OCR operation and cached by EasyOCR.

The first document import therefore requires internet access for runtime/dependency provisioning. Later runs reuse the local environment and cached models. This is local provisioning, not cloud processing.

## Import behavior

- Source-file imports use the Python extraction result for text, table cells and image assets.
- Creator retains responsibility for question-specific interpretation and the editable review workflow.
- OCR observations are read from their originating visual blocks; they are not silently treated as independent native paragraphs.
- Conservative OCR confidence bands and their review rationale are shown in the import review. Engine scores are not presented as probabilities.
- Images are attached only when an explicit question-number anchor is present; otherwise the review reports them as unassigned.
- Images without an explicit, reliable question relationship remain unassigned rather than being attached by positional guesswork.
- The completed standard question-template workflow remains a separate Creator-specific spreadsheet path.
- Legacy binary `.doc` and `.xls` sources continue through the existing Creator extraction path; modern `.docx` and `.xlsx` use the Python core.

## Verification status

- Python repository workflow run `50612173169` passed its standard tests, Ruff, Docling integration and real EasyOCR integration jobs.
- ProfessionalHub branch `completion/professionalhub-final`, commit `ddf6e7efee16d9c9a3a4119a3d28bef2ce87aaa2`, passed Creator CSnakes workflow run `50617448212`. Restore, Creator Engine tests and the Creator application build all completed successfully.
- The same commit also passed the Publish Professional Hub and Provider Publication Schedules workflows.

These CI results prove the C# project restores, the Creator Engine test suite passes, and the Creator application compiles. They do **not** execute the Windows desktop application or initialize the CSnakes runtime.

## Windows acceptance test — still required

On the Windows development machine, from the repository root:

```powershell
git checkout completion/professionalhub-final
git pull
git submodule update --init --recursive

dotnet test SmnticEdtn-II/src/Tests/OpenExam/Creator.Engine.Tests/Creator.Engine.Tests.csproj -c Release
dotnet build SmnticEdtn-II/src/Apps/Creator/Creator.csproj -c Release
```

Then launch Creator and use the source-file import workflow with representative `.docx`, `.xlsx`, `.csv`, `.pdf` and image files. Confirm first-use CPython provisioning and package installation complete, the review preview is populated, images remain correctly associated or explicitly unassigned, and approved questions import into the exam. Repeat an import after restarting Creator to confirm the local environment is reused.

Production readiness remains open until this Windows runtime and real-document acceptance test passes.
