import { WebOcrEngine } from './engine/webEngine.js';
// Default singleton instance
const defaultEngine = new WebOcrEngine();
/**
 * Initializes the default RustO Web OCR engine.
 */
export function initialize(config) {
    return defaultEngine.initialize(config);
}
/**
 * Checks if the default engine is ready for inference.
 */
export function isReady() {
    return defaultEngine.isReady();
}
/**
 * Checks if the default engine has been initialized.
 */
export function isInitialized() {
    return isReady();
}
/**
 * Returns the Web OCR engine library version string.
 */
export function version() {
    return defaultEngine.version();
}
/**
 * Returns the active inference engine backend identifier ('rusto-nn' | 'rusto-rten' | 'rusto-webgpu').
 */
export function engineBackend() {
    return defaultEngine.backend();
}
/**
 * Downloads or pre-fetches model asset URLs for a specific pipeline ahead of time.
 */
export function downloadModel(model, lang, cacheDir) {
    return defaultEngine.downloadModel(model, lang, cacheDir);
}
export function detectText(source, options) {
    if (arguments.length === 0) {
        return defaultEngine.detectText();
    }
    if (arguments.length === 1 || options === undefined) {
        return defaultEngine.detectText(source);
    }
    return defaultEngine.executeDetectText(source, options);
}
export function detectTextRgb(pixels, width, height, stride, options) {
    return defaultEngine.detectTextRgb(pixels, width, height, stride, options);
}
/**
 * Releases worker resources and closes the default engine.
 */
export function close() {
    defaultEngine.close();
}
// Named exports
export { WebOcrEngine, DetectTextBuilder } from './engine/webEngine.js';
export * from './types/index.js';
export * from './utils/imageUtils.js';
