/* tslint:disable */
/* eslint-disable */
/**
 * Return the exact model artifacts required by this build.
 * The browser fetches these from their immutable Hugging Face revisions, verifies
 * their SHA-256 digests, and supplies the bytes to `OcrEngine`.
 */
export function getModelManifest(): string;
export function run_wasm_constructors(): void;
/**
 * English OCR engine for the browser. Model bytes are host-supplied so they can
 * be downloaded, integrity-checked, and cached by the JavaScript worker without
 * relying on a filesystem or a server-side OCR service.
 */
export class OcrEngine {
  free(): void;
  constructor(detection_model: Uint8Array, recognition_model: Uint8Array);
  /**
   * Analyze row-major RGBA pixels copied from a browser Canvas.
   * Returns the complete Sceptre result as JSON, including recognized lines,
   * quadrilateral coordinates, and per-line confidence values.
   */
  getText(width: number, height: number, pixels: Uint8Array): string;
}

export type InitInput = RequestInfo | URL | Response | BufferSource | WebAssembly.Module;

export interface InitOutput {
  readonly memory: WebAssembly.Memory;
  readonly __wbg_ocrengine_free: (a: number, b: number) => void;
  readonly getModelManifest: (a: number) => void;
  readonly ocrengine_getText: (a: number, b: number, c: number, d: number, e: number, f: number) => void;
  readonly ocrengine_new: (a: number, b: number, c: number, d: number, e: number) => void;
  readonly run_wasm_constructors: () => void;
  readonly __wbindgen_export_0: (a: number) => void;
  readonly __wbindgen_add_to_stack_pointer: (a: number) => number;
  readonly __wbindgen_export_1: (a: number, b: number, c: number) => void;
  readonly __wbindgen_export_2: (a: number, b: number) => number;
  readonly __wbindgen_start: () => void;
}

export type SyncInitInput = BufferSource | WebAssembly.Module;
/**
* Instantiates the given `module`, which can either be bytes or
* a precompiled `WebAssembly.Module`.
*
* @param {{ module: SyncInitInput }} module - Passing `SyncInitInput` directly is deprecated.
*
* @returns {InitOutput}
*/
export function initSync(module: { module: SyncInitInput } | SyncInitInput): InitOutput;

/**
* If `module_or_path` is {RequestInfo} or {URL}, makes a request and
* for everything else, calls `WebAssembly.instantiate` directly.
*
* @param {{ module_or_path: InitInput | Promise<InitInput> }} module_or_path - Passing `InitInput` directly is deprecated.
*
* @returns {Promise<InitOutput>}
*/
export default function __wbg_init (module_or_path?: { module_or_path: InitInput | Promise<InitInput> } | InitInput | Promise<InitInput>): Promise<InitOutput>;
