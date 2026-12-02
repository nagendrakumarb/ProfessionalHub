import initRustoNn, { RtenOcrPipeline as NnPipeline, RtenModel as NnModel, engineBackend as nnEngineBackend, } from '../wasm/rusto_nn.js';
import initRustoRten, { RtenOcrPipeline as RtenPipeline, RtenModel as RtenModelClass, engineBackend as rtenEngineBackend, } from '../wasm/rusto_rten.js';
import initRustoWebGpu, { RtenOcrPipeline as WebGpuPipeline, RtenModel as WebGpuModel, initWebGpu as webgpuInitAsync, engineBackend as webgpuEngineBackend, } from '../wasm/rusto_webgpu.js';
let activeBackend = 'rusto-nn';
let activePipelineClass = NnPipeline;
let activeModelClass = NnModel;
const initializedBackends = new Set();
/**
 * Initializes the requested WebAssembly inference runtime engine.
 * - 'rusto-nn' (default): 100% pure-Rust Alibaba MNN/ONNX execution graph.
 * - 'rusto-rten': RTen pure-Rust neural network inference engine.
 * - 'rusto-webgpu': WebGPU hardware accelerated compute shader engine.
 */
export async function initWasmRuntime(wasmSource, backend = 'rusto-nn') {
    activeBackend = backend;
    if (backend === 'rusto-webgpu') {
        if (!initializedBackends.has('rusto-webgpu')) {
            if (wasmSource) {
                await initRustoWebGpu(wasmSource);
            }
            else {
                await initRustoWebGpu();
            }
            const hasWebGpuInBrowser = typeof navigator !== 'undefined' &&
                'gpu' in navigator &&
                Boolean(navigator.gpu);
            if (hasWebGpuInBrowser) {
                try {
                    await webgpuInitAsync();
                }
                catch (err) {
                    console.warn('WebGPU compute initialization failed; falling back to CPU execution:', err);
                }
            }
            initializedBackends.add('rusto-webgpu');
        }
        activePipelineClass = WebGpuPipeline;
        activeModelClass = WebGpuModel;
        return;
    }
    if (backend === 'rusto-rten') {
        if (!initializedBackends.has('rusto-rten')) {
            if (wasmSource) {
                await initRustoRten(wasmSource);
            }
            else {
                await initRustoRten();
            }
            initializedBackends.add('rusto-rten');
        }
        activePipelineClass = RtenPipeline;
        activeModelClass = RtenModelClass;
        return;
    }
    // Default: rusto-nn
    if (!initializedBackends.has('rusto-nn')) {
        if (wasmSource) {
            await initRustoNn(wasmSource);
        }
        else {
            await initRustoNn();
        }
        initializedBackends.add('rusto-nn');
    }
    activePipelineClass = NnPipeline;
    activeModelClass = NnModel;
}
/**
 * Returns whether WebAssembly engine runtime has completed initialization.
 */
export function isWasmRuntimeInitialized() {
    return initializedBackends.has(activeBackend);
}
/**
 * Returns the active inference engine backend identifier string.
 */
export function getActiveEngineBackend() {
    if (activeBackend === 'rusto-webgpu') {
        return typeof webgpuEngineBackend === 'function' ? webgpuEngineBackend() : 'rusto-webgpu';
    }
    if (activeBackend === 'rusto-rten') {
        return typeof rtenEngineBackend === 'function' ? rtenEngineBackend() : 'rusto-rten';
    }
    return typeof nnEngineBackend === 'function' ? nnEngineBackend() : 'rusto-nn';
}
/**
 * Dynamic proxy class wrapping the active backend's OCR pipeline.
 */
export class RtenOcrPipeline {
    _inner;
    constructor(detection, recognition, dictionary, layout) {
        if (!activePipelineClass) {
            throw new Error('WebAssembly runtime not initialized. Call initialize() first.');
        }
        if (typeof activePipelineClass.newWithModels === 'function' && layout) {
            this._inner = activePipelineClass.newWithModels(detection, recognition, dictionary, layout);
        }
        else {
            this._inner = new activePipelineClass(detection, recognition, dictionary);
            if (layout && typeof this._inner.setLayoutModel === 'function') {
                this._inner.setLayoutModel(layout);
            }
        }
    }
    setLayoutModel(layout_data) {
        if (this._inner && typeof this._inner.setLayoutModel === 'function') {
            this._inner.setLayoutModel(layout_data);
        }
    }
    detectText(image_bytes, width, height, channels, stride, options_json) {
        return this._inner.detectText(image_bytes, width, height, channels, stride, options_json);
    }
    detectTextRgb(image_rgb, width, height, stride, options_json) {
        return this._inner.detectTextRgb(image_rgb, width, height, stride, options_json);
    }
    detectAndRecognize(image_bytes, width, height, channels, stride, options_json) {
        return this._inner.detectAndRecognize(image_bytes, width, height, channels, stride, options_json);
    }
    isReady() {
        return this._inner ? this._inner.is_ready() : false;
    }
    version() {
        return this._inner ? this._inner.version() : '';
    }
    free() {
        if (this._inner && typeof this._inner.free === 'function') {
            this._inner.free();
        }
    }
}
/**
 * Dynamic proxy class wrapping the active backend's tensor model.
 */
export class RtenModel {
    _inner;
    constructor(model_data) {
        if (!activeModelClass) {
            throw new Error('WebAssembly runtime not initialized. Call initialize() first.');
        }
        this._inner = new activeModelClass(model_data);
    }
    findNode(name) {
        return this._inner.findNode(name);
    }
    inputIds() {
        return this._inner.inputIds();
    }
    outputIds() {
        return this._inner.outputIds();
    }
    run(input_shape, input_data) {
        return this._inner.run(input_shape, input_data);
    }
    runWithIds(input_id, input_shape, input_data, output_id) {
        return this._inner.runWithIds(input_id, input_shape, input_data, output_id);
    }
    runOrder(num_items, feats_data) {
        return this._inner.runOrder(num_items, feats_data);
    }
    free() {
        if (this._inner && typeof this._inner.free === 'function') {
            this._inner.free();
        }
    }
}
const disposeSymbol = Symbol.dispose;
if (disposeSymbol) {
    RtenOcrPipeline.prototype[disposeSymbol] = function () {
        this.free();
    };
    RtenModel.prototype[disposeSymbol] = function () {
        this.free();
    };
}
/**
 * Fetches an asset buffer from URL or passes through existing buffer.
 */
export async function resolveBinaryBuffer(input, assetName) {
    if (!input)
        return undefined;
    if (input instanceof Uint8Array) {
        return input;
    }
    if (input instanceof ArrayBuffer) {
        return new Uint8Array(input);
    }
    if (typeof input === 'string') {
        if (typeof fetch !== 'function') {
            throw new Error(`fetch is unavailable to load asset [${assetName}] from "${input}".`);
        }
        const response = await fetch(input);
        if (!response.ok) {
            throw new Error(`Failed to load [${assetName}] from "${input}": ${response.statusText}`);
        }
        const arrayBuffer = await response.arrayBuffer();
        return new Uint8Array(arrayBuffer);
    }
    return undefined;
}
/**
 * Fetches a text asset (e.g. dictionary) from URL or passes through text/buffer.
 */
export async function resolveTextContent(input, _assetName) {
    if (!input)
        return undefined;
    if (input instanceof Uint8Array || input instanceof ArrayBuffer) {
        const decoder = new TextDecoder('utf-8');
        return decoder.decode(input);
    }
    if (typeof input === 'string') {
        // If it contains newlines, treat directly as dictionary content
        if (input.includes('\n')) {
            return input;
        }
        if (typeof fetch === 'function') {
            try {
                const res = await fetch(input);
                if (res.ok) {
                    return await res.text();
                }
            }
            catch {
                // Fallback: string itself might be short dictionary
            }
        }
        return input;
    }
    return undefined;
}
/**
 * Loads all configured OCR models into memory.
 */
export async function loadModelAssets(modelsConfig) {
    if (!modelsConfig) {
        return {};
    }
    const [det, rec, dict, cls, orient, layout] = await Promise.all([
        resolveBinaryBuffer(modelsConfig.detection, 'detection'),
        resolveBinaryBuffer(modelsConfig.recognition, 'recognition'),
        resolveTextContent(modelsConfig.dictionary, 'dictionary'),
        resolveBinaryBuffer(modelsConfig.classification, 'classification'),
        resolveBinaryBuffer(modelsConfig.orientation, 'orientation'),
        resolveBinaryBuffer(modelsConfig.layout, 'layout'),
    ]);
    return {
        detection: det,
        recognition: rec,
        dictionary: dict,
        classification: cls,
        orientation: orient,
        layout,
    };
}
