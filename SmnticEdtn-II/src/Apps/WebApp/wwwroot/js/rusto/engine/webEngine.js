import { extractImageData } from '../utils/imageUtils.js';
import { loadModelAssets, initWasmRuntime, RtenOcrPipeline, } from './wasmLoader.js';
import { OcrWorkerBridge } from './workerBridge.js';
/**
 * Fluent builder for chaining text detection options and running inference.
 */
export class DetectTextBuilder {
    _engine;
    _source = null;
    _rgbSource = null;
    _options = {};
    constructor(engine, source = null) {
        this._engine = engine;
        this._source = source;
    }
    /** Specify the image source (file path, URL, Blob, Canvas, ImageData, or byte buffer). */
    image(source) {
        this._source = source;
        this._rgbSource = null;
        return this;
    }
    /** Specify raw interleaved 24-bit RGB pixel buffer. */
    rgb(pixels, width, height, stride) {
        this._rgbSource = { pixels, width, height, stride };
        this._source = null;
        return this;
    }
    /** Enable or disable document unwarping. */
    withAutoUnwarp(enabled = true) {
        this._options.autoUnwarp = enabled;
        return this;
    }
    /** Enable or disable document layout reading order analysis. */
    withLayoutReading(enabled = true) {
        this._options.layoutReading = enabled;
        return this;
    }
    /** Specify document layout / reading order architecture or model identifier ('indra', 'cdla', 'publaynet', 'heuristic', 'none'). */
    withLayoutModel(model) {
        this._options.layoutModel = model;
        return this;
    }
    /** Enable or disable document orientation detection. */
    withOrientationDetection(enabled = true) {
        this._options.orientationDetection = enabled;
        return this;
    }
    /** Enable or disable text line orientation classification. */
    withLineClassification(enabled = true) {
        this._options.lineClassification = enabled;
        return this;
    }
    /** Configure pre-detection options. */
    withPreDetection(options) {
        this._options.preDetection = { ...this._options.preDetection, ...options };
        return this;
    }
    /** Configure detection inference options. */
    withDetection(options) {
        this._options.detection = { ...this._options.detection, ...options };
        return this;
    }
    /** Configure post-detection filtering options. */
    withPostDetection(options) {
        this._options.postDetection = { ...this._options.postDetection, ...options };
        return this;
    }
    /** Configure pre-recognition clustering options. */
    withPreRecognition(options) {
        this._options.preRecognition = { ...this._options.preRecognition, ...options };
        return this;
    }
    /** Configure recognition inference options. */
    withRecognition(options) {
        this._options.recognition = { ...this._options.recognition, ...options };
        return this;
    }
    /** Configure post-recognition filtering options. */
    withPostRecognition(options) {
        this._options.postRecognition = { ...this._options.postRecognition, ...options };
        return this;
    }
    /** Set output format to line-level results. */
    asLines() {
        this._options.output = 'lines';
        return this;
    }
    /** Set output format to word-level results. */
    asWords() {
        this._options.output = 'words';
        return this;
    }
    /** Set output format to 2D spatial text layout. */
    asSpatial() {
        this._options.output = 'spatial';
        return this;
    }
    /** Set output format to TSV (tab-separated values). */
    asTsv() {
        this._options.output = 'tsv';
        return this;
    }
    withOutput(granularity) {
        this._options.output = granularity;
        return this;
    }
    withOptions(options) {
        this._options = { ...this._options, ...options };
        return this;
    }
    /** Execute OCR detection with chained options. */
    async run(source) {
        if (source !== undefined) {
            return this._engine.executeDetectText(source, this._options);
        }
        if (this._rgbSource !== null) {
            return this._engine.executeDetectTextRgb(this._rgbSource.pixels, this._rgbSource.width, this._rgbSource.height, this._rgbSource.stride, this._options);
        }
        if (this._source !== null) {
            return this._engine.executeDetectText(this._source, this._options);
        }
        throw new Error('Image source or RGB buffer must be provided to detectText() or run()');
    }
}
export class WebOcrEngine {
    initialized = false;
    currentConfig = {};
    loadedModels = {};
    pipeline = null;
    workerBridge = new OcrWorkerBridge();
    /**
     * Initializes the Web OCR engine with RTen WebAssembly runtime and models.
     */
    async initialize(config = {}) {
        this.currentConfig = { ...config };
        const backend = config.backend || (config.webgpu ? 'rusto-webgpu' : 'rusto-nn');
        // Prefer a dedicated worker before loading WASM/models on the UI thread.
        // The worker owns the runtime and model memory; do not duplicate both on main.
        if (config.worker && typeof Worker !== 'undefined') {
            await this.workerBridge.initialize(config);
            if (!this.workerBridge.isAvailable()) {
                throw new Error('RustO OCR worker could not be started. Check the local worker script path and browser worker support.');
            }
            this.initialized = true;
            return;
        }
        // Main-thread fallback is used only when explicitly configured with worker:false.
        await initWasmRuntime(config.wasmUrl, backend);
        if (config.models) {
            this.loadedModels = await loadModelAssets(config.models);
        }
        if (this.loadedModels.detection && this.loadedModels.recognition && this.loadedModels.dictionary) {
            this.pipeline = new RtenOcrPipeline(this.loadedModels.detection, this.loadedModels.recognition, this.loadedModels.dictionary, this.loadedModels.layout);
        }
        this.initialized = true;
    }
    /**
     * Checks if the engine has been successfully initialized and is ready for inference.
     */
    isReady() {
        return this.initialized;
    }
    /**
     * Checks if the engine has been successfully initialized.
     */
    isInitialized() {
        return this.isReady();
    }
    /**
     * Returns the Web OCR engine library version string.
     */
    version() {
        return '0.4.1';
    }
    /**
     * Returns the active inference engine backend identifier ('rusto-nn' | 'rusto-rten' | 'rusto-webgpu').
     */
    backend() {
        return (this.currentConfig.backend ||
            (this.currentConfig.webgpu ? 'rusto-webgpu' : 'rusto-nn'));
    }
    /**
     * Downloads or pre-fetches model asset URLs for a specific pipeline ahead of time.
     */
    async downloadModel(model = 'ppocrv6-tiny', _lang, _cacheDir) {
        const ext = model.includes('fp16') ? 'mnn' : 'rten';
        const dict = model.startsWith('indra') ? 'meta.json' : 'dict.txt';
        return [
            `https://huggingface.co/byrizki/rusto-models/resolve/main/${model}/det.${ext}`,
            `https://huggingface.co/byrizki/rusto-models/resolve/main/${model}/rec.${ext}`,
            `https://huggingface.co/byrizki/rusto-models/resolve/main/${model}/${dict}`,
        ];
    }
    detectText(source, options) {
        if (arguments.length === 0) {
            return new DetectTextBuilder(this);
        }
        if (arguments.length === 1 || options === undefined) {
            return new DetectTextBuilder(this, source);
        }
        return this.executeDetectText(source, options);
    }
    detectTextRgb(pixels, width, height, stride, options) {
        return this.executeDetectTextRgb(pixels, width, height, stride, options);
    }
    /**
     * Direct execution of text detection on an image source with given options.
     */
    async executeDetectText(source, options = {}) {
        if (!this.initialized) {
            throw new Error('Rusto Web engine is not initialized. Call initialize() before calling detectText().');
        }
        const rawImage = await extractImageData(source);
        if (this.workerBridge.isAvailable()) {
            return await this.workerBridge.detect(rawImage, options);
        }
        return await this.executePipeline(rawImage.data, rawImage.width, rawImage.height, rawImage.channels, null, options);
    }
    /**
     * Direct execution of text detection on raw RGB pixels with given options.
     */
    async executeDetectTextRgb(pixels, width, height, stride, options = {}) {
        if (!this.initialized) {
            throw new Error('Rusto Web engine is not initialized. Call initialize() before calling detectText().');
        }
        if (this.workerBridge.isAvailable()) {
            return await this.workerBridge.detectRgb(pixels, width, height, stride, options);
        }
        return await this.executePipeline(pixels, width, height, 3, stride, options);
    }
    /**
     * Pipeline execution running RTen model inference and post-processing in WebAssembly.
     * Yields to the event loop so that animations/render frames remain fluid.
     */
    async executePipeline(pixels, width, height, channels, stride, options = {}) {
        if (!this.pipeline) {
            return options.output === 'spatial' ? '' : [];
        }
        // Yield to the event loop once before computation to allow the browser to paint
        await new Promise((resolve) => {
            if (typeof setTimeout === 'function') {
                setTimeout(resolve, 0);
            }
            else {
                resolve();
            }
        });
        const pixelBytes = pixels instanceof Uint8Array
            ? pixels
            : pixels instanceof Uint8ClampedArray
                ? new Uint8Array(pixels.buffer, pixels.byteOffset, pixels.byteLength)
                : new Uint8Array(pixels);
        const optionsJson = options ? JSON.stringify(options) : null;
        const jsonStr = this.pipeline.detectText(pixelBytes, width, height, channels, stride ?? null, optionsJson);
        try {
            const parsed = JSON.parse(jsonStr);
            return parsed;
        }
        catch {
            return jsonStr;
        }
    }
    /**
     * Closes the engine and cleans up worker and model resources.
     */
    close() {
        this.workerBridge.terminate();
        if (this.pipeline) {
            this.pipeline.free();
            this.pipeline = null;
        }
        this.initialized = false;
        this.loadedModels = {};
    }
}
