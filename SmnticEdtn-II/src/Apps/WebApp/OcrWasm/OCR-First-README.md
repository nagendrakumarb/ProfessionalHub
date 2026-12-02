# Professional Hub Rust/WASM OCR

This module runs the Rust `ocrs` engine in the browser. It is the primary OCR
path for image uploads and scanned PDF pages. Text-based PDFs continue through
the existing text parser before OCR is considered.

The current model supports the Latin alphabet (English). `build-ocr-wasm.ps1`
downloads both ONNX models from the upstream ocrs model host and verifies their
pinned SHA-256 digests. Published builds can therefore load the models from the
same site origin; if they are absent, the browser tries the upstream host and a
pinned Hugging Face revision, then caches verified files in the browser Cache
API. OCR input pixels remain in the browser and are passed directly to
WebAssembly. Model attribution and license terms are in
[`ATTRIBUTION.md`](../wwwroot/ocr-wasm/ATTRIBUTION.md).

## Build

Install stable Rust and the `wasm32-unknown-unknown` target. The build script
downloads the matching `wasm-bindgen-cli 0.2.100` release into the system temp
directory if it is not already installed. From this directory's parent, run:

```powershell
./build-ocr-wasm.ps1
```

The generated `wwwroot/ocr-wasm/` files are build outputs and should be
regenerated as part of the web app build/release process. A publish can invoke
the script automatically with:

```powershell
dotnet publish ProfessionalHub.csproj -c Release -p:BuildRustOcrWasm=true
```
