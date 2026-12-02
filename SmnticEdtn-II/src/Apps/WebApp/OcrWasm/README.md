# ProfessionalHub Rust/WebAssembly OCR

ProfessionalHub uses [Sceptre](https://github.com/xberg-io/sceptre) for an EasyOCR-style pipeline:

1. CRAFT detects text regions.
2. The English Gen2 CRNN recognizer reads each detected line.
3. CTC decoding produces text and per-line confidence scores.

The pure-Rust `tract` backend is compiled to `wasm32-unknown-unknown`. OCR runs inside the existing JavaScript Web Worker, so CPU-heavy inference does not block the page. The WASM build does not require `SharedArrayBuffer`, cross-origin isolation headers, Python, Ollama, or a .NET OCR service. See [component attribution](ATTRIBUTION.md).

## Model provisioning

You do **not** need to download model files manually. The Rust module exposes Sceptre's immutable model descriptors (repository, revision, filename, and SHA-256 digest). The browser worker downloads the CRAFT and English Gen2 CRNN ONNX artifacts from Hugging Face on first use, verifies each file, and caches verified bytes with the browser Cache API. Sceptre's `VerifiedModelProvider` independently verifies the supplied model bytes before inference. Subsequent runs reuse the browser cache; the models remain available offline after a successful first download, subject to the browser retaining its cache.

Model files are not copied into `wwwroot` during the build. This keeps the GitHub Pages deployment static and avoids committing large binary model files.

## Build

Install Rust 1.92 or newer and the `wasm32-unknown-unknown` target. The build script downloads the matching `wasm-bindgen-cli 0.2.100` release into the system temporary directory when it is not already installed.

From `Apps/WebApp`, run:

```powershell
./build-ocr-wasm.ps1
```

The script compiles the Rust crate and generates the browser bindings under `wwwroot/ocr-wasm/`. Cargo resolves and updates `Cargo.lock` for the pinned Sceptre dependency when the build is run.

A publish can invoke the script with:

```powershell
dotnet publish ProfessionalHub.csproj -c Release -p:BuildRustOcrWasm=true
```

## Result format

The worker preserves the existing message envelope (`id`, `type`, and `text`) and also returns `lines` and `result`. Each recognized line includes its text, quadrilateral coordinates, and confidence in the Sceptre result structure.

## Accuracy validation

Do not treat a successful compilation as proof of OCR accuracy. Validate with labeled English images covering printed documents, receipts, small fonts, punctuation, decimal prices, skewed pages, low contrast, and multi-column/table layouts. Measure character error rate (CER), word error rate (WER), and text-box overlap against the reference transcription. The `tract` backend is pure Rust and browser-compatible; Sceptre documents that its fixed-canvas CRAFT path can group lines differently from its native `ort` backend, so browser results must be qualified on the actual target devices.
