let enginePromise;

const MODEL_CACHE = "professionalhub-sceptre-models-v1";

function progress(id, message) {
    self.postMessage({ id, type: "progress", message });
}

async function sha256(bytes) {
    if (!self.crypto?.subtle) {
        throw new Error("This browser does not provide secure SHA-256 verification. Open ProfessionalHub over HTTPS.");
    }
    const digest = new Uint8Array(await self.crypto.subtle.digest("SHA-256", bytes));
    return [...digest].map(value => value.toString(16).padStart(2, "0")).join("");
}

async function verifyModel(model, bytes) {
    const actual = await sha256(bytes);
    if (actual !== model.sha256) {
        throw new Error(`The OCR model failed its SHA-256 integrity check (${model.name}).`);
    }
    return new Uint8Array(bytes);
}

function modelUrl(model) {
    const file = model.file.split("/").map(encodeURIComponent).join("/");
    return `https://huggingface.co/${model.repo}/resolve/${model.revision}/${file}`;
}

async function getModel(model, id) {
    const cacheUrl = new URL(`../ocr-wasm/models/${model.file.split("/").map(encodeURIComponent).join("/")}`, import.meta.url);
    let cache = null;
    try {
        if ("caches" in self) cache = await caches.open(MODEL_CACHE);
    } catch { /* Cache storage is an optimization; fetching still works without it. */ }

    if (cache) {
        try {
            const cached = await cache.match(cacheUrl.href);
            if (cached) return await verifyModel(model, await cached.arrayBuffer());
        } catch {
            try { await cache.delete(cacheUrl.href); } catch { }
        }
    }

    const sources = [cacheUrl.href, modelUrl(model)];
    const errors = [];
    for (const source of sources) {
        try {
            progress(id, `Downloading ${model.role === "detector" ? "CRAFT text detector" : "English CRNN recognizer"} model…`);
            const response = await fetch(source, { mode: "cors", cache: "no-cache", credentials: "omit" });
            if (!response.ok) {
                errors.push(`${new URL(source).host} returned HTTP ${response.status}`);
                continue;
            }
            const bytes = await response.arrayBuffer();
            const verified = await verifyModel(model, bytes);
            if (cache) {
                try {
                    await cache.put(cacheUrl.href, new Response(bytes.slice(0), {
                        headers: { "Content-Type": "application/octet-stream" }
                    }));
                } catch { /* A verified in-memory model remains usable without cache storage. */ }
            }
            return verified;
        } catch (error) {
            errors.push(`${new URL(source).host}: ${error?.message || "request failed"}`);
        }
    }

    throw new Error(`Could not load the verified Sceptre OCR model (${model.name}). ${errors.join("; ")}`);
}

async function getEngine(id) {
    if (!enginePromise) {
        enginePromise = (async () => {
            progress(id, "Starting the Rust/WebAssembly OCR engine…");
            const moduleUrl = new URL("../ocr-wasm/ocr_wasm.js", import.meta.url);
            const wasm = await import(moduleUrl.href);
            await wasm.default(new URL("../ocr-wasm/ocr_wasm_bg.wasm", import.meta.url));

            const manifest = JSON.parse(wasm.getModelManifest());
            const detector = manifest.find(model => model.role === "detector");
            const recognizer = manifest.find(model => model.role === "recognizer");
            if (!detector || !recognizer) {
                throw new Error("The Rust OCR module did not provide the expected CRAFT and English CRNN model manifest.");
            }

            const [detectionBytes, recognitionBytes] = await Promise.all([
                getModel(detector, id),
                getModel(recognizer, id)
            ]);

            progress(id, "Verifying models and warming up CRAFT + CRNN…");
            return new wasm.OcrEngine(detectionBytes, recognitionBytes);
        })();
    }

    try { return await enginePromise; }
    catch (error) { enginePromise = null; throw error; }
}

self.onmessage = async event => {
    const { id, width, height, pixels, tileNo, totalTiles } = event.data || {};
    try {
        const engine = await getEngine(id);
        progress(id, tileNo && totalTiles
            ? `Recognizing receipt section ${tileNo} of ${totalTiles} (${width}×${height}px)…`
            : `Detecting and recognizing English text (${width}×${height}px)…`);

        // Diagnostic: WASM inference is synchronous and has no internal progress callback.
        const inferenceStarted = performance.now();
        console.info(`[ProfessionalHub OCR] inference started: ${width}x${height}px; tile ${tileNo || 1}/${totalTiles || 1}`);
        const rawResult = engine.getText(width, height, new Uint8Array(pixels));
        const inferenceMs = Math.round(performance.now() - inferenceStarted);
        console.info(`[ProfessionalHub OCR] inference completed in ${(inferenceMs / 1000).toFixed(1)}s`);
        progress(id, `OCR inference finished in ${(inferenceMs / 1000).toFixed(1)}s; formatting results…`);
        const result = JSON.parse(rawResult);
        const lines = Array.isArray(result.lines) ? result.lines : [];
        const text = lines.map(line => line.text || "").filter(line => line.trim().length > 0).join("\n");

        // Keep the established { id, type, text } contract and add structured
        // line data for consumers that need geometry and confidence information.
        self.postMessage({ id, type: "result", text, lines, result });
    } catch (error) {
        self.postMessage({ id, type: "error", message: error?.message || String(error) });
    }
};
