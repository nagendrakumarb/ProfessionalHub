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

The Python bridge, manager-level OCR attachment, adapter contract, standard tests, Ruff and real OCR/Docling integration jobs passed in Python repository workflow run `50611154031`.

The Creator CSnakes build workflow has been added, but GitHub did not assign a runner (the failed job returned no steps or logs). Therefore the C# compile, Windows runtime initialization, first-use dependency installation and end-to-end Creator run are **not yet verified**. Production packaging and Windows acceptance testing remain open.
