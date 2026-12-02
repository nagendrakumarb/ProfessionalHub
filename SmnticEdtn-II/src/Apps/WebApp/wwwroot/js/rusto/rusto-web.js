var __defProp = Object.defineProperty;
var __getOwnPropDesc = Object.getOwnPropertyDescriptor;
var __getOwnPropNames = Object.getOwnPropertyNames;
var __hasOwnProp = Object.prototype.hasOwnProperty;
var __esm = (fn, res) => function __init() {
  return fn && (res = (0, fn[__getOwnPropNames(fn)[0]])(fn = 0)), res;
};
var __commonJS = (cb, mod) => function __require() {
  return mod || (0, cb[__getOwnPropNames(cb)[0]])((mod = { exports: {} }).exports, mod), mod.exports;
};
var __export = (target, all) => {
  for (var name in all)
    __defProp(target, name, { get: all[name], enumerable: true });
};
var __copyProps = (to, from, except, desc) => {
  if (from && typeof from === "object" || typeof from === "function") {
    for (let key of __getOwnPropNames(from))
      if (!__hasOwnProp.call(to, key) && key !== except)
        __defProp(to, key, { get: () => from[key], enumerable: !(desc = __getOwnPropDesc(from, key)) || desc.enumerable });
  }
  return to;
};
var __toCommonJS = (mod) => __copyProps(__defProp({}, "__esModule", { value: true }), mod);

// node_modules/@rustors/web/dist/utils/imageUtils.js
var require_imageUtils = __commonJS({
  "node_modules/@rustors/web/dist/utils/imageUtils.js"(exports) {
    "use strict";
    Object.defineProperty(exports, "__esModule", { value: true });
    exports.normalizeSourceToString = normalizeSourceToString;
    exports.loadImageElement = loadImageElement;
    exports.extractImageData = extractImageData;
    function normalizeSourceToString(source) {
      if (typeof source === "string") {
        return source.trim();
      }
      if (typeof source === "object" && source !== null) {
        if ("uri" in source && typeof source.uri === "string") {
          return source.uri.trim();
        }
        if ("base64" in source && typeof source.base64 === "string") {
          const b64 = source.base64.trim();
          return b64.startsWith("data:") ? b64 : `data:image/jpeg;base64,${b64}`;
        }
      }
      return null;
    }
    function loadImageElement(url) {
      return new Promise((resolve, reject) => {
        if (typeof Image === "undefined") {
          return reject(new Error("HTMLImageElement is not supported in non-browser environments."));
        }
        const img = new Image();
        img.crossOrigin = "anonymous";
        img.onload = () => resolve(img);
        img.onerror = () => reject(new Error(`Failed to load image from source: ${url}`));
        img.src = url;
      });
    }
    async function extractImageData(source) {
      if (!source) {
        throw new TypeError("ImageSource cannot be null or undefined.");
      }
      if (typeof ImageData !== "undefined" && source instanceof ImageData) {
        return {
          data: source.data,
          width: source.width,
          height: source.height,
          channels: 4
        };
      }
      if (typeof HTMLCanvasElement !== "undefined" && source instanceof HTMLCanvasElement || typeof OffscreenCanvas !== "undefined" && source instanceof OffscreenCanvas) {
        const ctx = source.getContext("2d");
        if (!ctx)
          throw new Error("Could not get 2D rendering context from canvas.");
        const imgData = ctx.getImageData(0, 0, source.width, source.height);
        return {
          data: imgData.data,
          width: source.width,
          height: source.height,
          channels: 4
        };
      }
      if (typeof ImageBitmap !== "undefined" && source instanceof ImageBitmap) {
        const canvas = typeof OffscreenCanvas !== "undefined" ? new OffscreenCanvas(source.width, source.height) : document.createElement("canvas");
        canvas.width = source.width;
        canvas.height = source.height;
        const ctx = canvas.getContext("2d");
        if (!ctx)
          throw new Error("Failed to get canvas 2d context for ImageBitmap extraction.");
        ctx.drawImage(source, 0, 0);
        const imgData = ctx.getImageData(0, 0, source.width, source.height);
        return {
          data: imgData.data,
          width: source.width,
          height: source.height,
          channels: 4
        };
      }
      if (typeof HTMLImageElement !== "undefined" && source instanceof HTMLImageElement) {
        const width = source.naturalWidth || source.width;
        const height = source.naturalHeight || source.height;
        const canvas = typeof OffscreenCanvas !== "undefined" ? new OffscreenCanvas(width, height) : document.createElement("canvas");
        canvas.width = width;
        canvas.height = height;
        const ctx = canvas.getContext("2d");
        if (!ctx)
          throw new Error("Failed to get canvas 2d context for image element extraction.");
        ctx.drawImage(source, 0, 0);
        const imgData = ctx.getImageData(0, 0, width, height);
        return {
          data: imgData.data,
          width,
          height,
          channels: 4
        };
      }
      if (typeof Blob !== "undefined" && source instanceof Blob) {
        if (typeof createImageBitmap === "function") {
          const bitmap = await createImageBitmap(source);
          return extractImageData(bitmap);
        }
        const url = URL.createObjectURL(source);
        try {
          const img = await loadImageElement(url);
          return await extractImageData(img);
        } finally {
          URL.revokeObjectURL(url);
        }
      }
      if (source instanceof Uint8Array || source instanceof ArrayBuffer || typeof source === "object" && "bytes" in source && source.bytes) {
        const rawBytes = source instanceof Uint8Array || source instanceof ArrayBuffer ? source : source.bytes;
        const uint8 = rawBytes instanceof ArrayBuffer ? new Uint8Array(rawBytes) : rawBytes;
        if (typeof Blob !== "undefined" && typeof createImageBitmap === "function") {
          const blob = new Blob([uint8]);
          const bitmap = await createImageBitmap(blob);
          return extractImageData(bitmap);
        }
        return {
          data: uint8,
          width: 100,
          height: 100,
          channels: 3
        };
      }
      const urlOrBase64 = normalizeSourceToString(source);
      if (urlOrBase64) {
        if (typeof window !== "undefined" && typeof Image !== "undefined") {
          const img = await loadImageElement(urlOrBase64);
          return extractImageData(img);
        }
        return {
          data: new Uint8Array([0, 0, 0, 255]),
          width: 1,
          height: 1,
          channels: 4
        };
      }
      throw new TypeError("Unsupported ImageSource format.");
    }
  }
});

// node_modules/@rustors/web/dist/wasm/rusto_nn.js
var rusto_nn_exports = {};
__export(rusto_nn_exports, {
  InferenceOutput: () => InferenceOutput,
  RtenModel: () => RtenModel,
  RtenOcrPipeline: () => RtenOcrPipeline,
  default: () => rusto_nn_default,
  engineBackend: () => engineBackend,
  initSync: () => initSync,
  initWebGpu: () => initWebGpu,
  isReady: () => isReady,
  version: () => version
});
function getObject(idx) {
  return heap[idx];
}
function getUint8ArrayMemory0() {
  if (cachedUint8ArrayMemory0 === null || cachedUint8ArrayMemory0.byteLength === 0) {
    cachedUint8ArrayMemory0 = new Uint8Array(wasm.memory.buffer);
  }
  return cachedUint8ArrayMemory0;
}
function decodeText(ptr, len) {
  numBytesDecoded += len;
  if (numBytesDecoded >= MAX_SAFARI_DECODE_BYTES) {
    cachedTextDecoder = new TextDecoder("utf-8", { ignoreBOM: true, fatal: true });
    cachedTextDecoder.decode();
    numBytesDecoded = len;
  }
  return cachedTextDecoder.decode(getUint8ArrayMemory0().subarray(ptr, ptr + len));
}
function getStringFromWasm0(ptr, len) {
  ptr = ptr >>> 0;
  return decodeText(ptr, len);
}
function addHeapObject(obj) {
  if (heap_next === heap.length) heap.push(heap.length + 1);
  const idx = heap_next;
  heap_next = heap[idx];
  heap[idx] = obj;
  return idx;
}
function handleError(f, args) {
  try {
    return f.apply(this, args);
  } catch (e) {
    wasm.__wbindgen_export(addHeapObject(e));
  }
}
function passStringToWasm0(arg, malloc, realloc) {
  if (realloc === void 0) {
    const buf = cachedTextEncoder.encode(arg);
    const ptr2 = malloc(buf.length, 1) >>> 0;
    getUint8ArrayMemory0().subarray(ptr2, ptr2 + buf.length).set(buf);
    WASM_VECTOR_LEN = buf.length;
    return ptr2;
  }
  let len = arg.length;
  let ptr = malloc(len, 1) >>> 0;
  const mem = getUint8ArrayMemory0();
  let offset = 0;
  for (; offset < len; offset++) {
    const code = arg.charCodeAt(offset);
    if (code > 127) break;
    mem[ptr + offset] = code;
  }
  if (offset !== len) {
    if (offset !== 0) {
      arg = arg.slice(offset);
    }
    ptr = realloc(ptr, len, len = offset + arg.length * 3, 1) >>> 0;
    const view = getUint8ArrayMemory0().subarray(ptr + offset, ptr + len);
    const ret = cachedTextEncoder.encodeInto(arg, view);
    offset += ret.written;
    ptr = realloc(ptr, len, offset, 1) >>> 0;
  }
  WASM_VECTOR_LEN = offset;
  return ptr;
}
function getDataViewMemory0() {
  if (cachedDataViewMemory0 === null || cachedDataViewMemory0.buffer.detached === true || cachedDataViewMemory0.buffer.detached === void 0 && cachedDataViewMemory0.buffer !== wasm.memory.buffer) {
    cachedDataViewMemory0 = new DataView(wasm.memory.buffer);
  }
  return cachedDataViewMemory0;
}
function isLikeNone(x) {
  return x === void 0 || x === null;
}
function makeMutClosure(arg0, arg1, dtor, f) {
  const state = { a: arg0, b: arg1, cnt: 1, dtor };
  const real = (...args) => {
    state.cnt++;
    const a = state.a;
    state.a = 0;
    try {
      return f(a, state.b, ...args);
    } finally {
      state.a = a;
      real._wbg_cb_unref();
    }
  };
  real._wbg_cb_unref = () => {
    if (--state.cnt === 0) {
      state.dtor(state.a, state.b);
      state.a = 0;
      CLOSURE_DTORS.unregister(state);
    }
  };
  CLOSURE_DTORS.register(real, state, state);
  return real;
}
function dropObject(idx) {
  if (idx < 132) return;
  heap[idx] = heap_next;
  heap_next = idx;
}
function takeObject(idx) {
  const ret = getObject(idx);
  dropObject(idx);
  return ret;
}
function version() {
  let deferred1_0;
  let deferred1_1;
  try {
    const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
    wasm.version(retptr);
    var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
    var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
    deferred1_0 = r0;
    deferred1_1 = r1;
    return getStringFromWasm0(r0, r1);
  } finally {
    wasm.__wbindgen_add_to_stack_pointer(16);
    wasm.__wbindgen_export2(deferred1_0, deferred1_1, 1);
  }
}
function isReady() {
  const ret = wasm.isReady();
  return ret !== 0;
}
function engineBackend() {
  let deferred1_0;
  let deferred1_1;
  try {
    const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
    wasm.engineBackend(retptr);
    var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
    var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
    deferred1_0 = r0;
    deferred1_1 = r1;
    return getStringFromWasm0(r0, r1);
  } finally {
    wasm.__wbindgen_add_to_stack_pointer(16);
    wasm.__wbindgen_export2(deferred1_0, deferred1_1, 1);
  }
}
function initWebGpu() {
  const ret = wasm.initWebGpu();
  return takeObject(ret);
}
function passArray8ToWasm0(arg, malloc) {
  const ptr = malloc(arg.length * 1, 1) >>> 0;
  getUint8ArrayMemory0().set(arg, ptr / 1);
  WASM_VECTOR_LEN = arg.length;
  return ptr;
}
function getFloat32ArrayMemory0() {
  if (cachedFloat32ArrayMemory0 === null || cachedFloat32ArrayMemory0.byteLength === 0) {
    cachedFloat32ArrayMemory0 = new Float32Array(wasm.memory.buffer);
  }
  return cachedFloat32ArrayMemory0;
}
function getArrayF32FromWasm0(ptr, len) {
  ptr = ptr >>> 0;
  return getFloat32ArrayMemory0().subarray(ptr / 4, ptr / 4 + len);
}
function getUint32ArrayMemory0() {
  if (cachedUint32ArrayMemory0 === null || cachedUint32ArrayMemory0.byteLength === 0) {
    cachedUint32ArrayMemory0 = new Uint32Array(wasm.memory.buffer);
  }
  return cachedUint32ArrayMemory0;
}
function getArrayU32FromWasm0(ptr, len) {
  ptr = ptr >>> 0;
  return getUint32ArrayMemory0().subarray(ptr / 4, ptr / 4 + len);
}
function passArray32ToWasm0(arg, malloc) {
  const ptr = malloc(arg.length * 4, 4) >>> 0;
  getUint32ArrayMemory0().set(arg, ptr / 4);
  WASM_VECTOR_LEN = arg.length;
  return ptr;
}
function passArrayF32ToWasm0(arg, malloc) {
  const ptr = malloc(arg.length * 4, 4) >>> 0;
  getFloat32ArrayMemory0().set(arg, ptr / 4);
  WASM_VECTOR_LEN = arg.length;
  return ptr;
}
function __wasm_bindgen_func_elem_141(arg0, arg1, arg2) {
  wasm.__wasm_bindgen_func_elem_141(arg0, arg1, addHeapObject(arg2));
}
function __wasm_bindgen_func_elem_170(arg0, arg1, arg2, arg3) {
  wasm.__wasm_bindgen_func_elem_170(arg0, arg1, addHeapObject(arg2), addHeapObject(arg3));
}
async function __wbg_load(module, imports) {
  if (typeof Response === "function" && module instanceof Response) {
    if (typeof WebAssembly.instantiateStreaming === "function") {
      try {
        return await WebAssembly.instantiateStreaming(module, imports);
      } catch (e) {
        const validResponse = module.ok && EXPECTED_RESPONSE_TYPES.has(module.type);
        if (validResponse && module.headers.get("Content-Type") !== "application/wasm") {
          console.warn("`WebAssembly.instantiateStreaming` failed because your server does not serve Wasm with `application/wasm` MIME type. Falling back to `WebAssembly.instantiate` which is slower. Original error:\n", e);
        } else {
          throw e;
        }
      }
    }
    const bytes = await module.arrayBuffer();
    return await WebAssembly.instantiate(bytes, imports);
  } else {
    const instance = await WebAssembly.instantiate(module, imports);
    if (instance instanceof WebAssembly.Instance) {
      return { instance, module };
    } else {
      return instance;
    }
  }
}
function __wbg_get_imports() {
  const imports = {};
  imports.wbg = {};
  imports.wbg.__wbg___wbindgen_is_function_ee8a6c5833c90377 = function(arg0) {
    const ret = typeof getObject(arg0) === "function";
    return ret;
  };
  imports.wbg.__wbg___wbindgen_is_undefined_2d472862bd29a478 = function(arg0) {
    const ret = getObject(arg0) === void 0;
    return ret;
  };
  imports.wbg.__wbg___wbindgen_throw_b855445ff6a94295 = function(arg0, arg1) {
    throw new Error(getStringFromWasm0(arg0, arg1));
  };
  imports.wbg.__wbg__wbg_cb_unref_2454a539ea5790d9 = function(arg0) {
    getObject(arg0)._wbg_cb_unref();
  };
  imports.wbg.__wbg_call_525440f72fbfc0ea = function() {
    return handleError(function(arg0, arg1, arg2) {
      const ret = getObject(arg0).call(getObject(arg1), getObject(arg2));
      return addHeapObject(ret);
    }, arguments);
  };
  imports.wbg.__wbg_call_e762c39fa8ea36bf = function() {
    return handleError(function(arg0, arg1) {
      const ret = getObject(arg0).call(getObject(arg1));
      return addHeapObject(ret);
    }, arguments);
  };
  imports.wbg.__wbg_error_7534b8e9a36f1ab4 = function(arg0, arg1) {
    let deferred0_0;
    let deferred0_1;
    try {
      deferred0_0 = arg0;
      deferred0_1 = arg1;
      console.error(getStringFromWasm0(arg0, arg1));
    } finally {
      wasm.__wbindgen_export2(deferred0_0, deferred0_1, 1);
    }
  };
  imports.wbg.__wbg_new_3c3d849046688a66 = function(arg0, arg1) {
    try {
      var state0 = { a: arg0, b: arg1 };
      var cb0 = (arg02, arg12) => {
        const a = state0.a;
        state0.a = 0;
        try {
          return __wasm_bindgen_func_elem_170(a, state0.b, arg02, arg12);
        } finally {
          state0.a = a;
        }
      };
      const ret = new Promise(cb0);
      return addHeapObject(ret);
    } finally {
      state0.a = state0.b = 0;
    }
  };
  imports.wbg.__wbg_new_8a6f238a6ece86ea = function() {
    const ret = new Error();
    return addHeapObject(ret);
  };
  imports.wbg.__wbg_new_no_args_ee98eee5275000a4 = function(arg0, arg1) {
    const ret = new Function(getStringFromWasm0(arg0, arg1));
    return addHeapObject(ret);
  };
  imports.wbg.__wbg_queueMicrotask_34d692c25c47d05b = function(arg0) {
    const ret = getObject(arg0).queueMicrotask;
    return addHeapObject(ret);
  };
  imports.wbg.__wbg_queueMicrotask_9d76cacb20c84d58 = function(arg0) {
    queueMicrotask(getObject(arg0));
  };
  imports.wbg.__wbg_resolve_caf97c30b83f7053 = function(arg0) {
    const ret = Promise.resolve(getObject(arg0));
    return addHeapObject(ret);
  };
  imports.wbg.__wbg_stack_0ed75d68575b0f3c = function(arg0, arg1) {
    const ret = getObject(arg1).stack;
    const ptr1 = passStringToWasm0(ret, wasm.__wbindgen_export3, wasm.__wbindgen_export4);
    const len1 = WASM_VECTOR_LEN;
    getDataViewMemory0().setInt32(arg0 + 4 * 1, len1, true);
    getDataViewMemory0().setInt32(arg0 + 4 * 0, ptr1, true);
  };
  imports.wbg.__wbg_static_accessor_GLOBAL_89e1d9ac6a1b250e = function() {
    const ret = typeof global === "undefined" ? null : global;
    return isLikeNone(ret) ? 0 : addHeapObject(ret);
  };
  imports.wbg.__wbg_static_accessor_GLOBAL_THIS_8b530f326a9e48ac = function() {
    const ret = typeof globalThis === "undefined" ? null : globalThis;
    return isLikeNone(ret) ? 0 : addHeapObject(ret);
  };
  imports.wbg.__wbg_static_accessor_SELF_6fdf4b64710cc91b = function() {
    const ret = typeof self === "undefined" ? null : self;
    return isLikeNone(ret) ? 0 : addHeapObject(ret);
  };
  imports.wbg.__wbg_static_accessor_WINDOW_b45bfc5a37f6cfa2 = function() {
    const ret = typeof window === "undefined" ? null : window;
    return isLikeNone(ret) ? 0 : addHeapObject(ret);
  };
  imports.wbg.__wbg_then_4f46f6544e6b4a28 = function(arg0, arg1) {
    const ret = getObject(arg0).then(getObject(arg1));
    return addHeapObject(ret);
  };
  imports.wbg.__wbindgen_cast_2241b6af4c4b2941 = function(arg0, arg1) {
    const ret = getStringFromWasm0(arg0, arg1);
    return addHeapObject(ret);
  };
  imports.wbg.__wbindgen_cast_7a9218f878f4eac5 = function(arg0, arg1) {
    const ret = makeMutClosure(arg0, arg1, wasm.__wasm_bindgen_func_elem_136, __wasm_bindgen_func_elem_141);
    return addHeapObject(ret);
  };
  imports.wbg.__wbindgen_object_clone_ref = function(arg0) {
    const ret = getObject(arg0);
    return addHeapObject(ret);
  };
  imports.wbg.__wbindgen_object_drop_ref = function(arg0) {
    takeObject(arg0);
  };
  return imports;
}
function __wbg_finalize_init(instance, module) {
  wasm = instance.exports;
  __wbg_init.__wbindgen_wasm_module = module;
  cachedDataViewMemory0 = null;
  cachedFloat32ArrayMemory0 = null;
  cachedUint32ArrayMemory0 = null;
  cachedUint8ArrayMemory0 = null;
  return wasm;
}
function initSync(module) {
  if (wasm !== void 0) return wasm;
  if (typeof module !== "undefined") {
    if (Object.getPrototypeOf(module) === Object.prototype) {
      ({ module } = module);
    } else {
      console.warn("using deprecated parameters for `initSync()`; pass a single object instead");
    }
  }
  const imports = __wbg_get_imports();
  if (!(module instanceof WebAssembly.Module)) {
    module = new WebAssembly.Module(module);
  }
  const instance = new WebAssembly.Instance(module, imports);
  return __wbg_finalize_init(instance, module);
}
async function __wbg_init(module_or_path) {
  if (wasm !== void 0) return wasm;
  if (typeof module_or_path !== "undefined") {
    if (Object.getPrototypeOf(module_or_path) === Object.prototype) {
      ({ module_or_path } = module_or_path);
    } else {
      console.warn("using deprecated parameters for the initialization function; pass a single object instead");
    }
  }
  if (typeof module_or_path === "undefined") {
    module_or_path = new URL("rusto_nn_bg.wasm", import.meta.url);
  }
  const imports = __wbg_get_imports();
  if (typeof module_or_path === "string" || typeof Request === "function" && module_or_path instanceof Request || typeof URL === "function" && module_or_path instanceof URL) {
    module_or_path = fetch(module_or_path);
  }
  const { instance, module } = await __wbg_load(await module_or_path, imports);
  return __wbg_finalize_init(instance, module);
}
var wasm, heap, cachedUint8ArrayMemory0, cachedTextDecoder, MAX_SAFARI_DECODE_BYTES, numBytesDecoded, heap_next, WASM_VECTOR_LEN, cachedTextEncoder, cachedDataViewMemory0, CLOSURE_DTORS, cachedFloat32ArrayMemory0, cachedUint32ArrayMemory0, InferenceOutputFinalization, InferenceOutput, RtenModelFinalization, RtenModel, RtenOcrPipelineFinalization, RtenOcrPipeline, EXPECTED_RESPONSE_TYPES, rusto_nn_default;
var init_rusto_nn = __esm({
  "node_modules/@rustors/web/dist/wasm/rusto_nn.js"() {
    heap = new Array(128).fill(void 0);
    heap.push(void 0, null, true, false);
    cachedUint8ArrayMemory0 = null;
    cachedTextDecoder = new TextDecoder("utf-8", { ignoreBOM: true, fatal: true });
    cachedTextDecoder.decode();
    MAX_SAFARI_DECODE_BYTES = 2146435072;
    numBytesDecoded = 0;
    heap_next = heap.length;
    WASM_VECTOR_LEN = 0;
    cachedTextEncoder = new TextEncoder();
    if (!("encodeInto" in cachedTextEncoder)) {
      cachedTextEncoder.encodeInto = function(arg, view) {
        const buf = cachedTextEncoder.encode(arg);
        view.set(buf);
        return {
          read: arg.length,
          written: buf.length
        };
      };
    }
    cachedDataViewMemory0 = null;
    CLOSURE_DTORS = typeof FinalizationRegistry === "undefined" ? { register: () => {
    }, unregister: () => {
    } } : new FinalizationRegistry((state) => state.dtor(state.a, state.b));
    cachedFloat32ArrayMemory0 = null;
    cachedUint32ArrayMemory0 = null;
    InferenceOutputFinalization = typeof FinalizationRegistry === "undefined" ? { register: () => {
    }, unregister: () => {
    } } : new FinalizationRegistry((ptr) => wasm.__wbg_inferenceoutput_free(ptr >>> 0, 1));
    InferenceOutput = class _InferenceOutput {
      static __wrap(ptr) {
        ptr = ptr >>> 0;
        const obj = Object.create(_InferenceOutput.prototype);
        obj.__wbg_ptr = ptr;
        InferenceOutputFinalization.register(obj, obj.__wbg_ptr, obj);
        return obj;
      }
      __destroy_into_raw() {
        const ptr = this.__wbg_ptr;
        this.__wbg_ptr = 0;
        InferenceOutputFinalization.unregister(this);
        return ptr;
      }
      free() {
        const ptr = this.__destroy_into_raw();
        wasm.__wbg_inferenceoutput_free(ptr, 0);
      }
      /**
       * @returns {Float32Array}
       */
      get data() {
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          wasm.inferenceoutput_data(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          var v1 = getArrayF32FromWasm0(r0, r1).slice();
          wasm.__wbindgen_export2(r0, r1 * 4, 4);
          return v1;
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @returns {Uint32Array}
       */
      get shape() {
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          wasm.inferenceoutput_shape(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          var v1 = getArrayU32FromWasm0(r0, r1).slice();
          wasm.__wbindgen_export2(r0, r1 * 4, 4);
          return v1;
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
        }
      }
    };
    if (Symbol.dispose) InferenceOutput.prototype[Symbol.dispose] = InferenceOutput.prototype.free;
    RtenModelFinalization = typeof FinalizationRegistry === "undefined" ? { register: () => {
    }, unregister: () => {
    } } : new FinalizationRegistry((ptr) => wasm.__wbg_rtenmodel_free(ptr >>> 0, 1));
    RtenModel = class {
      __destroy_into_raw() {
        const ptr = this.__wbg_ptr;
        this.__wbg_ptr = 0;
        RtenModelFinalization.unregister(this);
        return ptr;
      }
      free() {
        const ptr = this.__destroy_into_raw();
        wasm.__wbg_rtenmodel_free(ptr, 0);
      }
      /**
       * @returns {Uint32Array}
       */
      outputIds() {
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          wasm.rtenmodel_outputIds(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          var v1 = getArrayU32FromWasm0(r0, r1).slice();
          wasm.__wbindgen_export2(r0, r1 * 4, 4);
          return v1;
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {number} input_id
       * @param {Uint32Array} input_shape
       * @param {Float32Array} input_data
       * @param {number} output_id
       * @returns {InferenceOutput}
       */
      runWithIds(input_id, input_shape, input_data, output_id) {
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray32ToWasm0(input_shape, wasm.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN;
          const ptr1 = passArrayF32ToWasm0(input_data, wasm.__wbindgen_export3);
          const len1 = WASM_VECTOR_LEN;
          wasm.rtenmodel_runWithIds(retptr, this.__wbg_ptr, input_id, ptr0, len0, ptr1, len1, output_id);
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory0().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject(r1);
          }
          return InferenceOutput.__wrap(r0);
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {Uint8Array} model_data
       */
      constructor(model_data) {
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm0(model_data, wasm.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN;
          wasm.rtenmodel_new(retptr, ptr0, len0);
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory0().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject(r1);
          }
          this.__wbg_ptr = r0 >>> 0;
          RtenModelFinalization.register(this, this.__wbg_ptr, this);
          return this;
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {Uint32Array} input_shape
       * @param {Float32Array} input_data
       * @returns {InferenceOutput}
       */
      run(input_shape, input_data) {
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray32ToWasm0(input_shape, wasm.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN;
          const ptr1 = passArrayF32ToWasm0(input_data, wasm.__wbindgen_export3);
          const len1 = WASM_VECTOR_LEN;
          wasm.rtenmodel_run(retptr, this.__wbg_ptr, ptr0, len0, ptr1, len1);
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory0().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject(r1);
          }
          return InferenceOutput.__wrap(r0);
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {string} name
       * @returns {number | undefined}
       */
      findNode(name) {
        const ptr0 = passStringToWasm0(name, wasm.__wbindgen_export3, wasm.__wbindgen_export4);
        const len0 = WASM_VECTOR_LEN;
        const ret = wasm.rtenmodel_findNode(this.__wbg_ptr, ptr0, len0);
        return ret === 4294967297 ? void 0 : ret;
      }
      /**
       * @returns {Uint32Array}
       */
      inputIds() {
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          wasm.rtenmodel_inputIds(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          var v1 = getArrayU32FromWasm0(r0, r1).slice();
          wasm.__wbindgen_export2(r0, r1 * 4, 4);
          return v1;
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {number} num_items
       * @param {Float32Array} feats_data
       * @returns {InferenceOutput}
       */
      runOrder(num_items, feats_data) {
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArrayF32ToWasm0(feats_data, wasm.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN;
          wasm.rtenmodel_runOrder(retptr, this.__wbg_ptr, num_items, ptr0, len0);
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory0().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject(r1);
          }
          return InferenceOutput.__wrap(r0);
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
        }
      }
    };
    if (Symbol.dispose) RtenModel.prototype[Symbol.dispose] = RtenModel.prototype.free;
    RtenOcrPipelineFinalization = typeof FinalizationRegistry === "undefined" ? { register: () => {
    }, unregister: () => {
    } } : new FinalizationRegistry((ptr) => wasm.__wbg_rtenocrpipeline_free(ptr >>> 0, 1));
    RtenOcrPipeline = class _RtenOcrPipeline {
      static __wrap(ptr) {
        ptr = ptr >>> 0;
        const obj = Object.create(_RtenOcrPipeline.prototype);
        obj.__wbg_ptr = ptr;
        RtenOcrPipelineFinalization.register(obj, obj.__wbg_ptr, obj);
        return obj;
      }
      __destroy_into_raw() {
        const ptr = this.__wbg_ptr;
        this.__wbg_ptr = 0;
        RtenOcrPipelineFinalization.unregister(this);
        return ptr;
      }
      free() {
        const ptr = this.__destroy_into_raw();
        wasm.__wbg_rtenocrpipeline_free(ptr, 0);
      }
      /**
       * Run full OCR pipeline directly in WebAssembly accepting RGBA or RGB buffers with runtime options.
       * @param {Uint8Array} image_bytes
       * @param {number} width
       * @param {number} height
       * @param {number} channels
       * @param {number | null} [stride]
       * @param {string | null} [options_json]
       * @returns {string}
       */
      detectText(image_bytes, width, height, channels, stride, options_json) {
        let deferred4_0;
        let deferred4_1;
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm0(image_bytes, wasm.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN;
          var ptr1 = isLikeNone(options_json) ? 0 : passStringToWasm0(options_json, wasm.__wbindgen_export3, wasm.__wbindgen_export4);
          var len1 = WASM_VECTOR_LEN;
          wasm.rtenocrpipeline_detectText(retptr, this.__wbg_ptr, ptr0, len0, width, height, channels, isLikeNone(stride) ? 4294967297 : stride >>> 0, ptr1, len1);
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory0().getInt32(retptr + 4 * 2, true);
          var r3 = getDataViewMemory0().getInt32(retptr + 4 * 3, true);
          var ptr3 = r0;
          var len3 = r1;
          if (r3) {
            ptr3 = 0;
            len3 = 0;
            throw takeObject(r2);
          }
          deferred4_0 = ptr3;
          deferred4_1 = len3;
          return getStringFromWasm0(ptr3, len3);
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
          wasm.__wbindgen_export2(deferred4_0, deferred4_1, 1);
        }
      }
      /**
       * Run full OCR pipeline on raw RGB pixels directly in WebAssembly.
       * @param {Uint8Array} image_rgb
       * @param {number} width
       * @param {number} height
       * @param {number | null} [stride]
       * @param {string | null} [options_json]
       * @returns {string}
       */
      detectTextRgb(image_rgb, width, height, stride, options_json) {
        let deferred4_0;
        let deferred4_1;
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm0(image_rgb, wasm.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN;
          var ptr1 = isLikeNone(options_json) ? 0 : passStringToWasm0(options_json, wasm.__wbindgen_export3, wasm.__wbindgen_export4);
          var len1 = WASM_VECTOR_LEN;
          wasm.rtenocrpipeline_detectTextRgb(retptr, this.__wbg_ptr, ptr0, len0, width, height, isLikeNone(stride) ? 4294967297 : stride >>> 0, ptr1, len1);
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory0().getInt32(retptr + 4 * 2, true);
          var r3 = getDataViewMemory0().getInt32(retptr + 4 * 3, true);
          var ptr3 = r0;
          var len3 = r1;
          if (r3) {
            ptr3 = 0;
            len3 = 0;
            throw takeObject(r2);
          }
          deferred4_0 = ptr3;
          deferred4_1 = len3;
          return getStringFromWasm0(ptr3, len3);
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
          wasm.__wbindgen_export2(deferred4_0, deferred4_1, 1);
        }
      }
      /**
       * @param {Uint8Array} det_data
       * @param {Uint8Array} rec_data
       * @param {string} dict_text
       * @param {Uint8Array | null} [layout_data]
       * @returns {RtenOcrPipeline}
       */
      static newWithModels(det_data, rec_data, dict_text, layout_data) {
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm0(det_data, wasm.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN;
          const ptr1 = passArray8ToWasm0(rec_data, wasm.__wbindgen_export3);
          const len1 = WASM_VECTOR_LEN;
          const ptr2 = passStringToWasm0(dict_text, wasm.__wbindgen_export3, wasm.__wbindgen_export4);
          const len2 = WASM_VECTOR_LEN;
          var ptr3 = isLikeNone(layout_data) ? 0 : passArray8ToWasm0(layout_data, wasm.__wbindgen_export3);
          var len3 = WASM_VECTOR_LEN;
          wasm.rtenocrpipeline_newWithModels(retptr, ptr0, len0, ptr1, len1, ptr2, len2, ptr3, len3);
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory0().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject(r1);
          }
          return _RtenOcrPipeline.__wrap(r0);
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {Uint8Array} layout_data
       */
      setLayoutModel(layout_data) {
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm0(layout_data, wasm.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN;
          wasm.rtenocrpipeline_setLayoutModel(retptr, this.__wbg_ptr, ptr0, len0);
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          if (r1) {
            throw takeObject(r0);
          }
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * Run full OCR pipeline directly in WebAssembly with calibrated image optimization
       * @param {Uint8Array} image_rgba
       * @param {number} width
       * @param {number} height
       * @param {number} det_thresh
       * @param {number} box_thresh
       * @param {number} unclip_ratio
       * @param {boolean} apply_calibration
       * @param {number | null} [max_side_len]
       * @param {number | null} [descreen_strength]
       * @returns {string}
       */
      detectAndRecognize(image_rgba, width, height, det_thresh, box_thresh, unclip_ratio, apply_calibration, max_side_len, descreen_strength) {
        let deferred3_0;
        let deferred3_1;
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm0(image_rgba, wasm.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN;
          wasm.rtenocrpipeline_detectAndRecognize(retptr, this.__wbg_ptr, ptr0, len0, width, height, det_thresh, box_thresh, unclip_ratio, apply_calibration, isLikeNone(max_side_len) ? 4294967297 : max_side_len >>> 0, isLikeNone(descreen_strength) ? 4294967297 : Math.fround(descreen_strength));
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory0().getInt32(retptr + 4 * 2, true);
          var r3 = getDataViewMemory0().getInt32(retptr + 4 * 3, true);
          var ptr2 = r0;
          var len2 = r1;
          if (r3) {
            ptr2 = 0;
            len2 = 0;
            throw takeObject(r2);
          }
          deferred3_0 = ptr2;
          deferred3_1 = len2;
          return getStringFromWasm0(ptr2, len2);
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
          wasm.__wbindgen_export2(deferred3_0, deferred3_1, 1);
        }
      }
      /**
       * @param {Uint8Array} det_data
       * @param {Uint8Array} rec_data
       * @param {string} dict_text
       */
      constructor(det_data, rec_data, dict_text) {
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm0(det_data, wasm.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN;
          const ptr1 = passArray8ToWasm0(rec_data, wasm.__wbindgen_export3);
          const len1 = WASM_VECTOR_LEN;
          const ptr2 = passStringToWasm0(dict_text, wasm.__wbindgen_export3, wasm.__wbindgen_export4);
          const len2 = WASM_VECTOR_LEN;
          wasm.rtenocrpipeline_new(retptr, ptr0, len0, ptr1, len1, ptr2, len2);
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory0().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject(r1);
          }
          this.__wbg_ptr = r0 >>> 0;
          RtenOcrPipelineFinalization.register(this, this.__wbg_ptr, this);
          return this;
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * Returns the engine library version string.
       * @returns {string}
       */
      version() {
        let deferred1_0;
        let deferred1_1;
        try {
          const retptr = wasm.__wbindgen_add_to_stack_pointer(-16);
          wasm.rtenocrpipeline_version(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory0().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory0().getInt32(retptr + 4 * 1, true);
          deferred1_0 = r0;
          deferred1_1 = r1;
          return getStringFromWasm0(r0, r1);
        } finally {
          wasm.__wbindgen_add_to_stack_pointer(16);
          wasm.__wbindgen_export2(deferred1_0, deferred1_1, 1);
        }
      }
      /**
       * Returns whether the pipeline is initialized and ready.
       * @returns {boolean}
       */
      isReady() {
        const ret = wasm.rtenocrpipeline_isReady(this.__wbg_ptr);
        return ret !== 0;
      }
    };
    if (Symbol.dispose) RtenOcrPipeline.prototype[Symbol.dispose] = RtenOcrPipeline.prototype.free;
    EXPECTED_RESPONSE_TYPES = /* @__PURE__ */ new Set(["basic", "cors", "default"]);
    rusto_nn_default = __wbg_init;
  }
});

// node_modules/@rustors/web/dist/wasm/rusto_rten.js
var rusto_rten_exports = {};
__export(rusto_rten_exports, {
  InferenceOutput: () => InferenceOutput2,
  RtenModel: () => RtenModel2,
  RtenOcrPipeline: () => RtenOcrPipeline2,
  default: () => rusto_rten_default,
  engineBackend: () => engineBackend2,
  initSync: () => initSync2,
  initWebGpu: () => initWebGpu2,
  isReady: () => isReady2,
  version: () => version2
});
function getObject2(idx) {
  return heap2[idx];
}
function getUint8ArrayMemory02() {
  if (cachedUint8ArrayMemory02 === null || cachedUint8ArrayMemory02.byteLength === 0) {
    cachedUint8ArrayMemory02 = new Uint8Array(wasm2.memory.buffer);
  }
  return cachedUint8ArrayMemory02;
}
function decodeText2(ptr, len) {
  numBytesDecoded2 += len;
  if (numBytesDecoded2 >= MAX_SAFARI_DECODE_BYTES2) {
    cachedTextDecoder2 = new TextDecoder("utf-8", { ignoreBOM: true, fatal: true });
    cachedTextDecoder2.decode();
    numBytesDecoded2 = len;
  }
  return cachedTextDecoder2.decode(getUint8ArrayMemory02().subarray(ptr, ptr + len));
}
function getStringFromWasm02(ptr, len) {
  ptr = ptr >>> 0;
  return decodeText2(ptr, len);
}
function addHeapObject2(obj) {
  if (heap_next2 === heap2.length) heap2.push(heap2.length + 1);
  const idx = heap_next2;
  heap_next2 = heap2[idx];
  heap2[idx] = obj;
  return idx;
}
function handleError2(f, args) {
  try {
    return f.apply(this, args);
  } catch (e) {
    wasm2.__wbindgen_export(addHeapObject2(e));
  }
}
function passStringToWasm02(arg, malloc, realloc) {
  if (realloc === void 0) {
    const buf = cachedTextEncoder2.encode(arg);
    const ptr2 = malloc(buf.length, 1) >>> 0;
    getUint8ArrayMemory02().subarray(ptr2, ptr2 + buf.length).set(buf);
    WASM_VECTOR_LEN2 = buf.length;
    return ptr2;
  }
  let len = arg.length;
  let ptr = malloc(len, 1) >>> 0;
  const mem = getUint8ArrayMemory02();
  let offset = 0;
  for (; offset < len; offset++) {
    const code = arg.charCodeAt(offset);
    if (code > 127) break;
    mem[ptr + offset] = code;
  }
  if (offset !== len) {
    if (offset !== 0) {
      arg = arg.slice(offset);
    }
    ptr = realloc(ptr, len, len = offset + arg.length * 3, 1) >>> 0;
    const view = getUint8ArrayMemory02().subarray(ptr + offset, ptr + len);
    const ret = cachedTextEncoder2.encodeInto(arg, view);
    offset += ret.written;
    ptr = realloc(ptr, len, offset, 1) >>> 0;
  }
  WASM_VECTOR_LEN2 = offset;
  return ptr;
}
function getDataViewMemory02() {
  if (cachedDataViewMemory02 === null || cachedDataViewMemory02.buffer.detached === true || cachedDataViewMemory02.buffer.detached === void 0 && cachedDataViewMemory02.buffer !== wasm2.memory.buffer) {
    cachedDataViewMemory02 = new DataView(wasm2.memory.buffer);
  }
  return cachedDataViewMemory02;
}
function isLikeNone2(x) {
  return x === void 0 || x === null;
}
function makeMutClosure2(arg0, arg1, dtor, f) {
  const state = { a: arg0, b: arg1, cnt: 1, dtor };
  const real = (...args) => {
    state.cnt++;
    const a = state.a;
    state.a = 0;
    try {
      return f(a, state.b, ...args);
    } finally {
      state.a = a;
      real._wbg_cb_unref();
    }
  };
  real._wbg_cb_unref = () => {
    if (--state.cnt === 0) {
      state.dtor(state.a, state.b);
      state.a = 0;
      CLOSURE_DTORS2.unregister(state);
    }
  };
  CLOSURE_DTORS2.register(real, state, state);
  return real;
}
function dropObject2(idx) {
  if (idx < 132) return;
  heap2[idx] = heap_next2;
  heap_next2 = idx;
}
function takeObject2(idx) {
  const ret = getObject2(idx);
  dropObject2(idx);
  return ret;
}
function version2() {
  let deferred1_0;
  let deferred1_1;
  try {
    const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
    wasm2.version(retptr);
    var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
    var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
    deferred1_0 = r0;
    deferred1_1 = r1;
    return getStringFromWasm02(r0, r1);
  } finally {
    wasm2.__wbindgen_add_to_stack_pointer(16);
    wasm2.__wbindgen_export2(deferred1_0, deferred1_1, 1);
  }
}
function isReady2() {
  const ret = wasm2.isReady();
  return ret !== 0;
}
function engineBackend2() {
  let deferred1_0;
  let deferred1_1;
  try {
    const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
    wasm2.engineBackend(retptr);
    var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
    var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
    deferred1_0 = r0;
    deferred1_1 = r1;
    return getStringFromWasm02(r0, r1);
  } finally {
    wasm2.__wbindgen_add_to_stack_pointer(16);
    wasm2.__wbindgen_export2(deferred1_0, deferred1_1, 1);
  }
}
function initWebGpu2() {
  const ret = wasm2.initWebGpu();
  return takeObject2(ret);
}
function passArray8ToWasm02(arg, malloc) {
  const ptr = malloc(arg.length * 1, 1) >>> 0;
  getUint8ArrayMemory02().set(arg, ptr / 1);
  WASM_VECTOR_LEN2 = arg.length;
  return ptr;
}
function getFloat32ArrayMemory02() {
  if (cachedFloat32ArrayMemory02 === null || cachedFloat32ArrayMemory02.byteLength === 0) {
    cachedFloat32ArrayMemory02 = new Float32Array(wasm2.memory.buffer);
  }
  return cachedFloat32ArrayMemory02;
}
function getArrayF32FromWasm02(ptr, len) {
  ptr = ptr >>> 0;
  return getFloat32ArrayMemory02().subarray(ptr / 4, ptr / 4 + len);
}
function getUint32ArrayMemory02() {
  if (cachedUint32ArrayMemory02 === null || cachedUint32ArrayMemory02.byteLength === 0) {
    cachedUint32ArrayMemory02 = new Uint32Array(wasm2.memory.buffer);
  }
  return cachedUint32ArrayMemory02;
}
function getArrayU32FromWasm02(ptr, len) {
  ptr = ptr >>> 0;
  return getUint32ArrayMemory02().subarray(ptr / 4, ptr / 4 + len);
}
function passArray32ToWasm02(arg, malloc) {
  const ptr = malloc(arg.length * 4, 4) >>> 0;
  getUint32ArrayMemory02().set(arg, ptr / 4);
  WASM_VECTOR_LEN2 = arg.length;
  return ptr;
}
function passArrayF32ToWasm02(arg, malloc) {
  const ptr = malloc(arg.length * 4, 4) >>> 0;
  getFloat32ArrayMemory02().set(arg, ptr / 4);
  WASM_VECTOR_LEN2 = arg.length;
  return ptr;
}
function __wasm_bindgen_func_elem_185(arg0, arg1, arg2) {
  wasm2.__wasm_bindgen_func_elem_185(arg0, arg1, addHeapObject2(arg2));
}
function __wasm_bindgen_func_elem_214(arg0, arg1, arg2, arg3) {
  wasm2.__wasm_bindgen_func_elem_214(arg0, arg1, addHeapObject2(arg2), addHeapObject2(arg3));
}
async function __wbg_load2(module, imports) {
  if (typeof Response === "function" && module instanceof Response) {
    if (typeof WebAssembly.instantiateStreaming === "function") {
      try {
        return await WebAssembly.instantiateStreaming(module, imports);
      } catch (e) {
        const validResponse = module.ok && EXPECTED_RESPONSE_TYPES2.has(module.type);
        if (validResponse && module.headers.get("Content-Type") !== "application/wasm") {
          console.warn("`WebAssembly.instantiateStreaming` failed because your server does not serve Wasm with `application/wasm` MIME type. Falling back to `WebAssembly.instantiate` which is slower. Original error:\n", e);
        } else {
          throw e;
        }
      }
    }
    const bytes = await module.arrayBuffer();
    return await WebAssembly.instantiate(bytes, imports);
  } else {
    const instance = await WebAssembly.instantiate(module, imports);
    if (instance instanceof WebAssembly.Instance) {
      return { instance, module };
    } else {
      return instance;
    }
  }
}
function __wbg_get_imports2() {
  const imports = {};
  imports.wbg = {};
  imports.wbg.__wbg___wbindgen_is_function_ee8a6c5833c90377 = function(arg0) {
    const ret = typeof getObject2(arg0) === "function";
    return ret;
  };
  imports.wbg.__wbg___wbindgen_is_undefined_2d472862bd29a478 = function(arg0) {
    const ret = getObject2(arg0) === void 0;
    return ret;
  };
  imports.wbg.__wbg___wbindgen_throw_b855445ff6a94295 = function(arg0, arg1) {
    throw new Error(getStringFromWasm02(arg0, arg1));
  };
  imports.wbg.__wbg__wbg_cb_unref_2454a539ea5790d9 = function(arg0) {
    getObject2(arg0)._wbg_cb_unref();
  };
  imports.wbg.__wbg_call_525440f72fbfc0ea = function() {
    return handleError2(function(arg0, arg1, arg2) {
      const ret = getObject2(arg0).call(getObject2(arg1), getObject2(arg2));
      return addHeapObject2(ret);
    }, arguments);
  };
  imports.wbg.__wbg_call_e762c39fa8ea36bf = function() {
    return handleError2(function(arg0, arg1) {
      const ret = getObject2(arg0).call(getObject2(arg1));
      return addHeapObject2(ret);
    }, arguments);
  };
  imports.wbg.__wbg_error_7534b8e9a36f1ab4 = function(arg0, arg1) {
    let deferred0_0;
    let deferred0_1;
    try {
      deferred0_0 = arg0;
      deferred0_1 = arg1;
      console.error(getStringFromWasm02(arg0, arg1));
    } finally {
      wasm2.__wbindgen_export2(deferred0_0, deferred0_1, 1);
    }
  };
  imports.wbg.__wbg_new_3c3d849046688a66 = function(arg0, arg1) {
    try {
      var state0 = { a: arg0, b: arg1 };
      var cb0 = (arg02, arg12) => {
        const a = state0.a;
        state0.a = 0;
        try {
          return __wasm_bindgen_func_elem_214(a, state0.b, arg02, arg12);
        } finally {
          state0.a = a;
        }
      };
      const ret = new Promise(cb0);
      return addHeapObject2(ret);
    } finally {
      state0.a = state0.b = 0;
    }
  };
  imports.wbg.__wbg_new_8a6f238a6ece86ea = function() {
    const ret = new Error();
    return addHeapObject2(ret);
  };
  imports.wbg.__wbg_new_no_args_ee98eee5275000a4 = function(arg0, arg1) {
    const ret = new Function(getStringFromWasm02(arg0, arg1));
    return addHeapObject2(ret);
  };
  imports.wbg.__wbg_queueMicrotask_34d692c25c47d05b = function(arg0) {
    const ret = getObject2(arg0).queueMicrotask;
    return addHeapObject2(ret);
  };
  imports.wbg.__wbg_queueMicrotask_9d76cacb20c84d58 = function(arg0) {
    queueMicrotask(getObject2(arg0));
  };
  imports.wbg.__wbg_resolve_caf97c30b83f7053 = function(arg0) {
    const ret = Promise.resolve(getObject2(arg0));
    return addHeapObject2(ret);
  };
  imports.wbg.__wbg_stack_0ed75d68575b0f3c = function(arg0, arg1) {
    const ret = getObject2(arg1).stack;
    const ptr1 = passStringToWasm02(ret, wasm2.__wbindgen_export3, wasm2.__wbindgen_export4);
    const len1 = WASM_VECTOR_LEN2;
    getDataViewMemory02().setInt32(arg0 + 4 * 1, len1, true);
    getDataViewMemory02().setInt32(arg0 + 4 * 0, ptr1, true);
  };
  imports.wbg.__wbg_static_accessor_GLOBAL_89e1d9ac6a1b250e = function() {
    const ret = typeof global === "undefined" ? null : global;
    return isLikeNone2(ret) ? 0 : addHeapObject2(ret);
  };
  imports.wbg.__wbg_static_accessor_GLOBAL_THIS_8b530f326a9e48ac = function() {
    const ret = typeof globalThis === "undefined" ? null : globalThis;
    return isLikeNone2(ret) ? 0 : addHeapObject2(ret);
  };
  imports.wbg.__wbg_static_accessor_SELF_6fdf4b64710cc91b = function() {
    const ret = typeof self === "undefined" ? null : self;
    return isLikeNone2(ret) ? 0 : addHeapObject2(ret);
  };
  imports.wbg.__wbg_static_accessor_WINDOW_b45bfc5a37f6cfa2 = function() {
    const ret = typeof window === "undefined" ? null : window;
    return isLikeNone2(ret) ? 0 : addHeapObject2(ret);
  };
  imports.wbg.__wbg_then_4f46f6544e6b4a28 = function(arg0, arg1) {
    const ret = getObject2(arg0).then(getObject2(arg1));
    return addHeapObject2(ret);
  };
  imports.wbg.__wbindgen_cast_2241b6af4c4b2941 = function(arg0, arg1) {
    const ret = getStringFromWasm02(arg0, arg1);
    return addHeapObject2(ret);
  };
  imports.wbg.__wbindgen_cast_c17ad911aeac17bb = function(arg0, arg1) {
    const ret = makeMutClosure2(arg0, arg1, wasm2.__wasm_bindgen_func_elem_180, __wasm_bindgen_func_elem_185);
    return addHeapObject2(ret);
  };
  imports.wbg.__wbindgen_object_clone_ref = function(arg0) {
    const ret = getObject2(arg0);
    return addHeapObject2(ret);
  };
  imports.wbg.__wbindgen_object_drop_ref = function(arg0) {
    takeObject2(arg0);
  };
  return imports;
}
function __wbg_finalize_init2(instance, module) {
  wasm2 = instance.exports;
  __wbg_init2.__wbindgen_wasm_module = module;
  cachedDataViewMemory02 = null;
  cachedFloat32ArrayMemory02 = null;
  cachedUint32ArrayMemory02 = null;
  cachedUint8ArrayMemory02 = null;
  return wasm2;
}
function initSync2(module) {
  if (wasm2 !== void 0) return wasm2;
  if (typeof module !== "undefined") {
    if (Object.getPrototypeOf(module) === Object.prototype) {
      ({ module } = module);
    } else {
      console.warn("using deprecated parameters for `initSync()`; pass a single object instead");
    }
  }
  const imports = __wbg_get_imports2();
  if (!(module instanceof WebAssembly.Module)) {
    module = new WebAssembly.Module(module);
  }
  const instance = new WebAssembly.Instance(module, imports);
  return __wbg_finalize_init2(instance, module);
}
async function __wbg_init2(module_or_path) {
  if (wasm2 !== void 0) return wasm2;
  if (typeof module_or_path !== "undefined") {
    if (Object.getPrototypeOf(module_or_path) === Object.prototype) {
      ({ module_or_path } = module_or_path);
    } else {
      console.warn("using deprecated parameters for the initialization function; pass a single object instead");
    }
  }
  if (typeof module_or_path === "undefined") {
    module_or_path = new URL("rusto_rten_bg.wasm", import.meta.url);
  }
  const imports = __wbg_get_imports2();
  if (typeof module_or_path === "string" || typeof Request === "function" && module_or_path instanceof Request || typeof URL === "function" && module_or_path instanceof URL) {
    module_or_path = fetch(module_or_path);
  }
  const { instance, module } = await __wbg_load2(await module_or_path, imports);
  return __wbg_finalize_init2(instance, module);
}
var wasm2, heap2, cachedUint8ArrayMemory02, cachedTextDecoder2, MAX_SAFARI_DECODE_BYTES2, numBytesDecoded2, heap_next2, WASM_VECTOR_LEN2, cachedTextEncoder2, cachedDataViewMemory02, CLOSURE_DTORS2, cachedFloat32ArrayMemory02, cachedUint32ArrayMemory02, InferenceOutputFinalization2, InferenceOutput2, RtenModelFinalization2, RtenModel2, RtenOcrPipelineFinalization2, RtenOcrPipeline2, EXPECTED_RESPONSE_TYPES2, rusto_rten_default;
var init_rusto_rten = __esm({
  "node_modules/@rustors/web/dist/wasm/rusto_rten.js"() {
    heap2 = new Array(128).fill(void 0);
    heap2.push(void 0, null, true, false);
    cachedUint8ArrayMemory02 = null;
    cachedTextDecoder2 = new TextDecoder("utf-8", { ignoreBOM: true, fatal: true });
    cachedTextDecoder2.decode();
    MAX_SAFARI_DECODE_BYTES2 = 2146435072;
    numBytesDecoded2 = 0;
    heap_next2 = heap2.length;
    WASM_VECTOR_LEN2 = 0;
    cachedTextEncoder2 = new TextEncoder();
    if (!("encodeInto" in cachedTextEncoder2)) {
      cachedTextEncoder2.encodeInto = function(arg, view) {
        const buf = cachedTextEncoder2.encode(arg);
        view.set(buf);
        return {
          read: arg.length,
          written: buf.length
        };
      };
    }
    cachedDataViewMemory02 = null;
    CLOSURE_DTORS2 = typeof FinalizationRegistry === "undefined" ? { register: () => {
    }, unregister: () => {
    } } : new FinalizationRegistry((state) => state.dtor(state.a, state.b));
    cachedFloat32ArrayMemory02 = null;
    cachedUint32ArrayMemory02 = null;
    InferenceOutputFinalization2 = typeof FinalizationRegistry === "undefined" ? { register: () => {
    }, unregister: () => {
    } } : new FinalizationRegistry((ptr) => wasm2.__wbg_inferenceoutput_free(ptr >>> 0, 1));
    InferenceOutput2 = class _InferenceOutput {
      static __wrap(ptr) {
        ptr = ptr >>> 0;
        const obj = Object.create(_InferenceOutput.prototype);
        obj.__wbg_ptr = ptr;
        InferenceOutputFinalization2.register(obj, obj.__wbg_ptr, obj);
        return obj;
      }
      __destroy_into_raw() {
        const ptr = this.__wbg_ptr;
        this.__wbg_ptr = 0;
        InferenceOutputFinalization2.unregister(this);
        return ptr;
      }
      free() {
        const ptr = this.__destroy_into_raw();
        wasm2.__wbg_inferenceoutput_free(ptr, 0);
      }
      /**
       * @returns {Float32Array}
       */
      get data() {
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          wasm2.inferenceoutput_data(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          var v1 = getArrayF32FromWasm02(r0, r1).slice();
          wasm2.__wbindgen_export2(r0, r1 * 4, 4);
          return v1;
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @returns {Uint32Array}
       */
      get shape() {
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          wasm2.inferenceoutput_shape(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          var v1 = getArrayU32FromWasm02(r0, r1).slice();
          wasm2.__wbindgen_export2(r0, r1 * 4, 4);
          return v1;
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
        }
      }
    };
    if (Symbol.dispose) InferenceOutput2.prototype[Symbol.dispose] = InferenceOutput2.prototype.free;
    RtenModelFinalization2 = typeof FinalizationRegistry === "undefined" ? { register: () => {
    }, unregister: () => {
    } } : new FinalizationRegistry((ptr) => wasm2.__wbg_rtenmodel_free(ptr >>> 0, 1));
    RtenModel2 = class {
      __destroy_into_raw() {
        const ptr = this.__wbg_ptr;
        this.__wbg_ptr = 0;
        RtenModelFinalization2.unregister(this);
        return ptr;
      }
      free() {
        const ptr = this.__destroy_into_raw();
        wasm2.__wbg_rtenmodel_free(ptr, 0);
      }
      /**
       * @returns {Uint32Array}
       */
      outputIds() {
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          wasm2.rtenmodel_outputIds(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          var v1 = getArrayU32FromWasm02(r0, r1).slice();
          wasm2.__wbindgen_export2(r0, r1 * 4, 4);
          return v1;
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {number} input_id
       * @param {Uint32Array} input_shape
       * @param {Float32Array} input_data
       * @param {number} output_id
       * @returns {InferenceOutput}
       */
      runWithIds(input_id, input_shape, input_data, output_id) {
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray32ToWasm02(input_shape, wasm2.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN2;
          const ptr1 = passArrayF32ToWasm02(input_data, wasm2.__wbindgen_export3);
          const len1 = WASM_VECTOR_LEN2;
          wasm2.rtenmodel_runWithIds(retptr, this.__wbg_ptr, input_id, ptr0, len0, ptr1, len1, output_id);
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory02().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject2(r1);
          }
          return InferenceOutput2.__wrap(r0);
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {Uint8Array} model_data
       */
      constructor(model_data) {
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm02(model_data, wasm2.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN2;
          wasm2.rtenmodel_new(retptr, ptr0, len0);
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory02().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject2(r1);
          }
          this.__wbg_ptr = r0 >>> 0;
          RtenModelFinalization2.register(this, this.__wbg_ptr, this);
          return this;
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {Uint32Array} input_shape
       * @param {Float32Array} input_data
       * @returns {InferenceOutput}
       */
      run(input_shape, input_data) {
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray32ToWasm02(input_shape, wasm2.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN2;
          const ptr1 = passArrayF32ToWasm02(input_data, wasm2.__wbindgen_export3);
          const len1 = WASM_VECTOR_LEN2;
          wasm2.rtenmodel_run(retptr, this.__wbg_ptr, ptr0, len0, ptr1, len1);
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory02().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject2(r1);
          }
          return InferenceOutput2.__wrap(r0);
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {string} name
       * @returns {number | undefined}
       */
      findNode(name) {
        const ptr0 = passStringToWasm02(name, wasm2.__wbindgen_export3, wasm2.__wbindgen_export4);
        const len0 = WASM_VECTOR_LEN2;
        const ret = wasm2.rtenmodel_findNode(this.__wbg_ptr, ptr0, len0);
        return ret === 4294967297 ? void 0 : ret;
      }
      /**
       * @returns {Uint32Array}
       */
      inputIds() {
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          wasm2.rtenmodel_inputIds(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          var v1 = getArrayU32FromWasm02(r0, r1).slice();
          wasm2.__wbindgen_export2(r0, r1 * 4, 4);
          return v1;
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {number} num_items
       * @param {Float32Array} feats_data
       * @returns {InferenceOutput}
       */
      runOrder(num_items, feats_data) {
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArrayF32ToWasm02(feats_data, wasm2.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN2;
          wasm2.rtenmodel_runOrder(retptr, this.__wbg_ptr, num_items, ptr0, len0);
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory02().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject2(r1);
          }
          return InferenceOutput2.__wrap(r0);
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
        }
      }
    };
    if (Symbol.dispose) RtenModel2.prototype[Symbol.dispose] = RtenModel2.prototype.free;
    RtenOcrPipelineFinalization2 = typeof FinalizationRegistry === "undefined" ? { register: () => {
    }, unregister: () => {
    } } : new FinalizationRegistry((ptr) => wasm2.__wbg_rtenocrpipeline_free(ptr >>> 0, 1));
    RtenOcrPipeline2 = class _RtenOcrPipeline {
      static __wrap(ptr) {
        ptr = ptr >>> 0;
        const obj = Object.create(_RtenOcrPipeline.prototype);
        obj.__wbg_ptr = ptr;
        RtenOcrPipelineFinalization2.register(obj, obj.__wbg_ptr, obj);
        return obj;
      }
      __destroy_into_raw() {
        const ptr = this.__wbg_ptr;
        this.__wbg_ptr = 0;
        RtenOcrPipelineFinalization2.unregister(this);
        return ptr;
      }
      free() {
        const ptr = this.__destroy_into_raw();
        wasm2.__wbg_rtenocrpipeline_free(ptr, 0);
      }
      /**
       * Run full OCR pipeline directly in WebAssembly accepting RGBA or RGB buffers with runtime options.
       * @param {Uint8Array} image_bytes
       * @param {number} width
       * @param {number} height
       * @param {number} channels
       * @param {number | null} [stride]
       * @param {string | null} [options_json]
       * @returns {string}
       */
      detectText(image_bytes, width, height, channels, stride, options_json) {
        let deferred4_0;
        let deferred4_1;
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm02(image_bytes, wasm2.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN2;
          var ptr1 = isLikeNone2(options_json) ? 0 : passStringToWasm02(options_json, wasm2.__wbindgen_export3, wasm2.__wbindgen_export4);
          var len1 = WASM_VECTOR_LEN2;
          wasm2.rtenocrpipeline_detectText(retptr, this.__wbg_ptr, ptr0, len0, width, height, channels, isLikeNone2(stride) ? 4294967297 : stride >>> 0, ptr1, len1);
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory02().getInt32(retptr + 4 * 2, true);
          var r3 = getDataViewMemory02().getInt32(retptr + 4 * 3, true);
          var ptr3 = r0;
          var len3 = r1;
          if (r3) {
            ptr3 = 0;
            len3 = 0;
            throw takeObject2(r2);
          }
          deferred4_0 = ptr3;
          deferred4_1 = len3;
          return getStringFromWasm02(ptr3, len3);
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
          wasm2.__wbindgen_export2(deferred4_0, deferred4_1, 1);
        }
      }
      /**
       * Run full OCR pipeline on raw RGB pixels directly in WebAssembly.
       * @param {Uint8Array} image_rgb
       * @param {number} width
       * @param {number} height
       * @param {number | null} [stride]
       * @param {string | null} [options_json]
       * @returns {string}
       */
      detectTextRgb(image_rgb, width, height, stride, options_json) {
        let deferred4_0;
        let deferred4_1;
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm02(image_rgb, wasm2.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN2;
          var ptr1 = isLikeNone2(options_json) ? 0 : passStringToWasm02(options_json, wasm2.__wbindgen_export3, wasm2.__wbindgen_export4);
          var len1 = WASM_VECTOR_LEN2;
          wasm2.rtenocrpipeline_detectTextRgb(retptr, this.__wbg_ptr, ptr0, len0, width, height, isLikeNone2(stride) ? 4294967297 : stride >>> 0, ptr1, len1);
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory02().getInt32(retptr + 4 * 2, true);
          var r3 = getDataViewMemory02().getInt32(retptr + 4 * 3, true);
          var ptr3 = r0;
          var len3 = r1;
          if (r3) {
            ptr3 = 0;
            len3 = 0;
            throw takeObject2(r2);
          }
          deferred4_0 = ptr3;
          deferred4_1 = len3;
          return getStringFromWasm02(ptr3, len3);
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
          wasm2.__wbindgen_export2(deferred4_0, deferred4_1, 1);
        }
      }
      /**
       * @param {Uint8Array} det_data
       * @param {Uint8Array} rec_data
       * @param {string} dict_text
       * @param {Uint8Array | null} [layout_data]
       * @returns {RtenOcrPipeline}
       */
      static newWithModels(det_data, rec_data, dict_text, layout_data) {
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm02(det_data, wasm2.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN2;
          const ptr1 = passArray8ToWasm02(rec_data, wasm2.__wbindgen_export3);
          const len1 = WASM_VECTOR_LEN2;
          const ptr2 = passStringToWasm02(dict_text, wasm2.__wbindgen_export3, wasm2.__wbindgen_export4);
          const len2 = WASM_VECTOR_LEN2;
          var ptr3 = isLikeNone2(layout_data) ? 0 : passArray8ToWasm02(layout_data, wasm2.__wbindgen_export3);
          var len3 = WASM_VECTOR_LEN2;
          wasm2.rtenocrpipeline_newWithModels(retptr, ptr0, len0, ptr1, len1, ptr2, len2, ptr3, len3);
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory02().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject2(r1);
          }
          return _RtenOcrPipeline.__wrap(r0);
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {Uint8Array} layout_data
       */
      setLayoutModel(layout_data) {
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm02(layout_data, wasm2.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN2;
          wasm2.rtenocrpipeline_setLayoutModel(retptr, this.__wbg_ptr, ptr0, len0);
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          if (r1) {
            throw takeObject2(r0);
          }
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * Run full OCR pipeline directly in WebAssembly with calibrated image optimization
       * @param {Uint8Array} image_rgba
       * @param {number} width
       * @param {number} height
       * @param {number} det_thresh
       * @param {number} box_thresh
       * @param {number} unclip_ratio
       * @param {boolean} apply_calibration
       * @param {number | null} [max_side_len]
       * @param {number | null} [descreen_strength]
       * @returns {string}
       */
      detectAndRecognize(image_rgba, width, height, det_thresh, box_thresh, unclip_ratio, apply_calibration, max_side_len, descreen_strength) {
        let deferred3_0;
        let deferred3_1;
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm02(image_rgba, wasm2.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN2;
          wasm2.rtenocrpipeline_detectAndRecognize(retptr, this.__wbg_ptr, ptr0, len0, width, height, det_thresh, box_thresh, unclip_ratio, apply_calibration, isLikeNone2(max_side_len) ? 4294967297 : max_side_len >>> 0, isLikeNone2(descreen_strength) ? 4294967297 : Math.fround(descreen_strength));
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory02().getInt32(retptr + 4 * 2, true);
          var r3 = getDataViewMemory02().getInt32(retptr + 4 * 3, true);
          var ptr2 = r0;
          var len2 = r1;
          if (r3) {
            ptr2 = 0;
            len2 = 0;
            throw takeObject2(r2);
          }
          deferred3_0 = ptr2;
          deferred3_1 = len2;
          return getStringFromWasm02(ptr2, len2);
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
          wasm2.__wbindgen_export2(deferred3_0, deferred3_1, 1);
        }
      }
      /**
       * @param {Uint8Array} det_data
       * @param {Uint8Array} rec_data
       * @param {string} dict_text
       */
      constructor(det_data, rec_data, dict_text) {
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm02(det_data, wasm2.__wbindgen_export3);
          const len0 = WASM_VECTOR_LEN2;
          const ptr1 = passArray8ToWasm02(rec_data, wasm2.__wbindgen_export3);
          const len1 = WASM_VECTOR_LEN2;
          const ptr2 = passStringToWasm02(dict_text, wasm2.__wbindgen_export3, wasm2.__wbindgen_export4);
          const len2 = WASM_VECTOR_LEN2;
          wasm2.rtenocrpipeline_new(retptr, ptr0, len0, ptr1, len1, ptr2, len2);
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory02().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject2(r1);
          }
          this.__wbg_ptr = r0 >>> 0;
          RtenOcrPipelineFinalization2.register(this, this.__wbg_ptr, this);
          return this;
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * Returns the engine library version string.
       * @returns {string}
       */
      version() {
        let deferred1_0;
        let deferred1_1;
        try {
          const retptr = wasm2.__wbindgen_add_to_stack_pointer(-16);
          wasm2.rtenocrpipeline_version(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory02().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory02().getInt32(retptr + 4 * 1, true);
          deferred1_0 = r0;
          deferred1_1 = r1;
          return getStringFromWasm02(r0, r1);
        } finally {
          wasm2.__wbindgen_add_to_stack_pointer(16);
          wasm2.__wbindgen_export2(deferred1_0, deferred1_1, 1);
        }
      }
      /**
       * Returns whether the pipeline is initialized and ready.
       * @returns {boolean}
       */
      isReady() {
        const ret = wasm2.rtenocrpipeline_isReady(this.__wbg_ptr);
        return ret !== 0;
      }
    };
    if (Symbol.dispose) RtenOcrPipeline2.prototype[Symbol.dispose] = RtenOcrPipeline2.prototype.free;
    EXPECTED_RESPONSE_TYPES2 = /* @__PURE__ */ new Set(["basic", "cors", "default"]);
    rusto_rten_default = __wbg_init2;
  }
});

// node_modules/@rustors/web/dist/wasm/rusto_webgpu.js
var rusto_webgpu_exports = {};
__export(rusto_webgpu_exports, {
  InferenceOutput: () => InferenceOutput3,
  RtenModel: () => RtenModel3,
  RtenOcrPipeline: () => RtenOcrPipeline3,
  default: () => rusto_webgpu_default,
  engineBackend: () => engineBackend3,
  initSync: () => initSync3,
  initWebGpu: () => initWebGpu3,
  isReady: () => isReady3,
  version: () => version3
});
function getObject3(idx) {
  return heap3[idx];
}
function addHeapObject3(obj) {
  if (heap_next3 === heap3.length) heap3.push(heap3.length + 1);
  const idx = heap_next3;
  heap_next3 = heap3[idx];
  heap3[idx] = obj;
  return idx;
}
function debugString(val) {
  const type = typeof val;
  if (type == "number" || type == "boolean" || val == null) {
    return `${val}`;
  }
  if (type == "string") {
    return `"${val}"`;
  }
  if (type == "symbol") {
    const description = val.description;
    if (description == null) {
      return "Symbol";
    } else {
      return `Symbol(${description})`;
    }
  }
  if (type == "function") {
    const name = val.name;
    if (typeof name == "string" && name.length > 0) {
      return `Function(${name})`;
    } else {
      return "Function";
    }
  }
  if (Array.isArray(val)) {
    const length = val.length;
    let debug = "[";
    if (length > 0) {
      debug += debugString(val[0]);
    }
    for (let i = 1; i < length; i++) {
      debug += ", " + debugString(val[i]);
    }
    debug += "]";
    return debug;
  }
  const builtInMatches = /\[object ([^\]]+)\]/.exec(toString.call(val));
  let className;
  if (builtInMatches && builtInMatches.length > 1) {
    className = builtInMatches[1];
  } else {
    return toString.call(val);
  }
  if (className == "Object") {
    try {
      return "Object(" + JSON.stringify(val) + ")";
    } catch (_) {
      return "Object";
    }
  }
  if (val instanceof Error) {
    return `${val.name}: ${val.message}
${val.stack}`;
  }
  return className;
}
function getUint8ArrayMemory03() {
  if (cachedUint8ArrayMemory03 === null || cachedUint8ArrayMemory03.byteLength === 0) {
    cachedUint8ArrayMemory03 = new Uint8Array(wasm3.memory.buffer);
  }
  return cachedUint8ArrayMemory03;
}
function passStringToWasm03(arg, malloc, realloc) {
  if (realloc === void 0) {
    const buf = cachedTextEncoder3.encode(arg);
    const ptr2 = malloc(buf.length, 1) >>> 0;
    getUint8ArrayMemory03().subarray(ptr2, ptr2 + buf.length).set(buf);
    WASM_VECTOR_LEN3 = buf.length;
    return ptr2;
  }
  let len = arg.length;
  let ptr = malloc(len, 1) >>> 0;
  const mem = getUint8ArrayMemory03();
  let offset = 0;
  for (; offset < len; offset++) {
    const code = arg.charCodeAt(offset);
    if (code > 127) break;
    mem[ptr + offset] = code;
  }
  if (offset !== len) {
    if (offset !== 0) {
      arg = arg.slice(offset);
    }
    ptr = realloc(ptr, len, len = offset + arg.length * 3, 1) >>> 0;
    const view = getUint8ArrayMemory03().subarray(ptr + offset, ptr + len);
    const ret = cachedTextEncoder3.encodeInto(arg, view);
    offset += ret.written;
    ptr = realloc(ptr, len, offset, 1) >>> 0;
  }
  WASM_VECTOR_LEN3 = offset;
  return ptr;
}
function getDataViewMemory03() {
  if (cachedDataViewMemory03 === null || cachedDataViewMemory03.buffer.detached === true || cachedDataViewMemory03.buffer.detached === void 0 && cachedDataViewMemory03.buffer !== wasm3.memory.buffer) {
    cachedDataViewMemory03 = new DataView(wasm3.memory.buffer);
  }
  return cachedDataViewMemory03;
}
function decodeText3(ptr, len) {
  numBytesDecoded3 += len;
  if (numBytesDecoded3 >= MAX_SAFARI_DECODE_BYTES3) {
    cachedTextDecoder3 = new TextDecoder("utf-8", { ignoreBOM: true, fatal: true });
    cachedTextDecoder3.decode();
    numBytesDecoded3 = len;
  }
  return cachedTextDecoder3.decode(getUint8ArrayMemory03().subarray(ptr, ptr + len));
}
function getStringFromWasm03(ptr, len) {
  ptr = ptr >>> 0;
  return decodeText3(ptr, len);
}
function handleError3(f, args) {
  try {
    return f.apply(this, args);
  } catch (e) {
    wasm3.__wbindgen_export3(addHeapObject3(e));
  }
}
function getArrayU8FromWasm0(ptr, len) {
  ptr = ptr >>> 0;
  return getUint8ArrayMemory03().subarray(ptr / 1, ptr / 1 + len);
}
function getUint32ArrayMemory03() {
  if (cachedUint32ArrayMemory03 === null || cachedUint32ArrayMemory03.byteLength === 0) {
    cachedUint32ArrayMemory03 = new Uint32Array(wasm3.memory.buffer);
  }
  return cachedUint32ArrayMemory03;
}
function getArrayU32FromWasm03(ptr, len) {
  ptr = ptr >>> 0;
  return getUint32ArrayMemory03().subarray(ptr / 4, ptr / 4 + len);
}
function isLikeNone3(x) {
  return x === void 0 || x === null;
}
function makeMutClosure3(arg0, arg1, dtor, f) {
  const state = { a: arg0, b: arg1, cnt: 1, dtor };
  const real = (...args) => {
    state.cnt++;
    const a = state.a;
    state.a = 0;
    try {
      return f(a, state.b, ...args);
    } finally {
      state.a = a;
      real._wbg_cb_unref();
    }
  };
  real._wbg_cb_unref = () => {
    if (--state.cnt === 0) {
      state.dtor(state.a, state.b);
      state.a = 0;
      CLOSURE_DTORS3.unregister(state);
    }
  };
  CLOSURE_DTORS3.register(real, state, state);
  return real;
}
function dropObject3(idx) {
  if (idx < 132) return;
  heap3[idx] = heap_next3;
  heap_next3 = idx;
}
function takeObject3(idx) {
  const ret = getObject3(idx);
  dropObject3(idx);
  return ret;
}
function version3() {
  let deferred1_0;
  let deferred1_1;
  try {
    const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
    wasm3.version(retptr);
    var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
    var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
    deferred1_0 = r0;
    deferred1_1 = r1;
    return getStringFromWasm03(r0, r1);
  } finally {
    wasm3.__wbindgen_add_to_stack_pointer(16);
    wasm3.__wbindgen_export4(deferred1_0, deferred1_1, 1);
  }
}
function isReady3() {
  const ret = wasm3.isReady();
  return ret !== 0;
}
function engineBackend3() {
  let deferred1_0;
  let deferred1_1;
  try {
    const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
    wasm3.engineBackend(retptr);
    var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
    var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
    deferred1_0 = r0;
    deferred1_1 = r1;
    return getStringFromWasm03(r0, r1);
  } finally {
    wasm3.__wbindgen_add_to_stack_pointer(16);
    wasm3.__wbindgen_export4(deferred1_0, deferred1_1, 1);
  }
}
function initWebGpu3() {
  const ret = wasm3.initWebGpu();
  return takeObject3(ret);
}
function passArray8ToWasm03(arg, malloc) {
  const ptr = malloc(arg.length * 1, 1) >>> 0;
  getUint8ArrayMemory03().set(arg, ptr / 1);
  WASM_VECTOR_LEN3 = arg.length;
  return ptr;
}
function getFloat32ArrayMemory03() {
  if (cachedFloat32ArrayMemory03 === null || cachedFloat32ArrayMemory03.byteLength === 0) {
    cachedFloat32ArrayMemory03 = new Float32Array(wasm3.memory.buffer);
  }
  return cachedFloat32ArrayMemory03;
}
function getArrayF32FromWasm03(ptr, len) {
  ptr = ptr >>> 0;
  return getFloat32ArrayMemory03().subarray(ptr / 4, ptr / 4 + len);
}
function passArray32ToWasm03(arg, malloc) {
  const ptr = malloc(arg.length * 4, 4) >>> 0;
  getUint32ArrayMemory03().set(arg, ptr / 4);
  WASM_VECTOR_LEN3 = arg.length;
  return ptr;
}
function passArrayF32ToWasm03(arg, malloc) {
  const ptr = malloc(arg.length * 4, 4) >>> 0;
  getFloat32ArrayMemory03().set(arg, ptr / 4);
  WASM_VECTOR_LEN3 = arg.length;
  return ptr;
}
function __wasm_bindgen_func_elem_782(arg0, arg1, arg2) {
  wasm3.__wasm_bindgen_func_elem_782(arg0, arg1, addHeapObject3(arg2));
}
function __wasm_bindgen_func_elem_1400(arg0, arg1, arg2, arg3) {
  wasm3.__wasm_bindgen_func_elem_1400(arg0, arg1, addHeapObject3(arg2), addHeapObject3(arg3));
}
async function __wbg_load3(module, imports) {
  if (typeof Response === "function" && module instanceof Response) {
    if (typeof WebAssembly.instantiateStreaming === "function") {
      try {
        return await WebAssembly.instantiateStreaming(module, imports);
      } catch (e) {
        const validResponse = module.ok && EXPECTED_RESPONSE_TYPES3.has(module.type);
        if (validResponse && module.headers.get("Content-Type") !== "application/wasm") {
          console.warn("`WebAssembly.instantiateStreaming` failed because your server does not serve Wasm with `application/wasm` MIME type. Falling back to `WebAssembly.instantiate` which is slower. Original error:\n", e);
        } else {
          throw e;
        }
      }
    }
    const bytes = await module.arrayBuffer();
    return await WebAssembly.instantiate(bytes, imports);
  } else {
    const instance = await WebAssembly.instantiate(module, imports);
    if (instance instanceof WebAssembly.Instance) {
      return { instance, module };
    } else {
      return instance;
    }
  }
}
function __wbg_get_imports3() {
  const imports = {};
  imports.wbg = {};
  imports.wbg.__wbg_Window_2b9b35492d4b2d63 = function(arg0) {
    const ret = getObject3(arg0).Window;
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_WorkerGlobalScope_b4fb13f0ba6527ab = function(arg0) {
    const ret = getObject3(arg0).WorkerGlobalScope;
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg___wbindgen_debug_string_df47ffb5e35e6763 = function(arg0, arg1) {
    const ret = debugString(getObject3(arg1));
    const ptr1 = passStringToWasm03(ret, wasm3.__wbindgen_export, wasm3.__wbindgen_export2);
    const len1 = WASM_VECTOR_LEN3;
    getDataViewMemory03().setInt32(arg0 + 4 * 1, len1, true);
    getDataViewMemory03().setInt32(arg0 + 4 * 0, ptr1, true);
  };
  imports.wbg.__wbg___wbindgen_is_function_ee8a6c5833c90377 = function(arg0) {
    const ret = typeof getObject3(arg0) === "function";
    return ret;
  };
  imports.wbg.__wbg___wbindgen_is_null_5e69f72e906cc57c = function(arg0) {
    const ret = getObject3(arg0) === null;
    return ret;
  };
  imports.wbg.__wbg___wbindgen_is_undefined_2d472862bd29a478 = function(arg0) {
    const ret = getObject3(arg0) === void 0;
    return ret;
  };
  imports.wbg.__wbg___wbindgen_throw_b855445ff6a94295 = function(arg0, arg1) {
    throw new Error(getStringFromWasm03(arg0, arg1));
  };
  imports.wbg.__wbg__wbg_cb_unref_2454a539ea5790d9 = function(arg0) {
    getObject3(arg0)._wbg_cb_unref();
  };
  imports.wbg.__wbg_beginComputePass_2061bb5db1032a35 = function(arg0, arg1) {
    const ret = getObject3(arg0).beginComputePass(getObject3(arg1));
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_buffer_ccc4520b36d3ccf4 = function(arg0) {
    const ret = getObject3(arg0).buffer;
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_call_525440f72fbfc0ea = function() {
    return handleError3(function(arg0, arg1, arg2) {
      const ret = getObject3(arg0).call(getObject3(arg1), getObject3(arg2));
      return addHeapObject3(ret);
    }, arguments);
  };
  imports.wbg.__wbg_call_e762c39fa8ea36bf = function() {
    return handleError3(function(arg0, arg1) {
      const ret = getObject3(arg0).call(getObject3(arg1));
      return addHeapObject3(ret);
    }, arguments);
  };
  imports.wbg.__wbg_copyBufferToBuffer_e5b6f95a75ade65d = function() {
    return handleError3(function(arg0, arg1, arg2, arg3, arg4, arg5) {
      getObject3(arg0).copyBufferToBuffer(getObject3(arg1), arg2, getObject3(arg3), arg4, arg5);
    }, arguments);
  };
  imports.wbg.__wbg_createBindGroupLayout_b87a1f26ed22bd5d = function() {
    return handleError3(function(arg0, arg1) {
      const ret = getObject3(arg0).createBindGroupLayout(getObject3(arg1));
      return addHeapObject3(ret);
    }, arguments);
  };
  imports.wbg.__wbg_createBindGroup_dfdadbbcf4dcae54 = function(arg0, arg1) {
    const ret = getObject3(arg0).createBindGroup(getObject3(arg1));
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_createBuffer_fb1752eab5cb2a7f = function() {
    return handleError3(function(arg0, arg1) {
      const ret = getObject3(arg0).createBuffer(getObject3(arg1));
      return addHeapObject3(ret);
    }, arguments);
  };
  imports.wbg.__wbg_createCommandEncoder_92b1c283a0372974 = function(arg0, arg1) {
    const ret = getObject3(arg0).createCommandEncoder(getObject3(arg1));
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_createComputePipeline_4cdc84e4d346bd71 = function(arg0, arg1) {
    const ret = getObject3(arg0).createComputePipeline(getObject3(arg1));
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_createPipelineLayout_c97169a1a177450e = function(arg0, arg1) {
    const ret = getObject3(arg0).createPipelineLayout(getObject3(arg1));
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_createShaderModule_159013272c1b4c4c = function(arg0, arg1) {
    const ret = getObject3(arg0).createShaderModule(getObject3(arg1));
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_dispatchWorkgroups_89c6778d0518442a = function(arg0, arg1, arg2, arg3) {
    getObject3(arg0).dispatchWorkgroups(arg1 >>> 0, arg2 >>> 0, arg3 >>> 0);
  };
  imports.wbg.__wbg_end_56b2d6d0610f9131 = function(arg0) {
    getObject3(arg0).end();
  };
  imports.wbg.__wbg_error_7534b8e9a36f1ab4 = function(arg0, arg1) {
    let deferred0_0;
    let deferred0_1;
    try {
      deferred0_0 = arg0;
      deferred0_1 = arg1;
      console.error(getStringFromWasm03(arg0, arg1));
    } finally {
      wasm3.__wbindgen_export4(deferred0_0, deferred0_1, 1);
    }
  };
  imports.wbg.__wbg_finish_ac8e8f8408208d93 = function(arg0) {
    const ret = getObject3(arg0).finish();
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_finish_b79779da004ef346 = function(arg0, arg1) {
    const ret = getObject3(arg0).finish(getObject3(arg1));
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_getMappedRange_86d4a434bceeb7fc = function() {
    return handleError3(function(arg0, arg1, arg2) {
      const ret = getObject3(arg0).getMappedRange(arg1, arg2);
      return addHeapObject3(ret);
    }, arguments);
  };
  imports.wbg.__wbg_get_efcb449f58ec27c2 = function() {
    return handleError3(function(arg0, arg1) {
      const ret = Reflect.get(getObject3(arg0), getObject3(arg1));
      return addHeapObject3(ret);
    }, arguments);
  };
  imports.wbg.__wbg_gpu_051bdce6489ddf6a = function(arg0) {
    const ret = getObject3(arg0).gpu;
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_instanceof_GpuAdapter_aff4b0f95a6c1c3e = function(arg0) {
    let result;
    try {
      result = getObject3(arg0) instanceof GPUAdapter;
    } catch (_) {
      result = false;
    }
    const ret = result;
    return ret;
  };
  imports.wbg.__wbg_label_c3a930571192f18e = function(arg0, arg1) {
    const ret = getObject3(arg1).label;
    const ptr1 = passStringToWasm03(ret, wasm3.__wbindgen_export, wasm3.__wbindgen_export2);
    const len1 = WASM_VECTOR_LEN3;
    getDataViewMemory03().setInt32(arg0 + 4 * 1, len1, true);
    getDataViewMemory03().setInt32(arg0 + 4 * 0, ptr1, true);
  };
  imports.wbg.__wbg_length_69bca3cb64fc8748 = function(arg0) {
    const ret = getObject3(arg0).length;
    return ret;
  };
  imports.wbg.__wbg_mapAsync_0d9cf9d11808b275 = function(arg0, arg1, arg2, arg3) {
    const ret = getObject3(arg0).mapAsync(arg1 >>> 0, arg2, arg3);
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_navigator_971384882e8ea23a = function(arg0) {
    const ret = getObject3(arg0).navigator;
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_navigator_ae06f1666ea7c968 = function(arg0) {
    const ret = getObject3(arg0).navigator;
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_new_1acc0b6eea89d040 = function() {
    const ret = new Object();
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_new_3c3d849046688a66 = function(arg0, arg1) {
    try {
      var state0 = { a: arg0, b: arg1 };
      var cb0 = (arg02, arg12) => {
        const a = state0.a;
        state0.a = 0;
        try {
          return __wasm_bindgen_func_elem_1400(a, state0.b, arg02, arg12);
        } finally {
          state0.a = a;
        }
      };
      const ret = new Promise(cb0);
      return addHeapObject3(ret);
    } finally {
      state0.a = state0.b = 0;
    }
  };
  imports.wbg.__wbg_new_8a6f238a6ece86ea = function() {
    const ret = new Error();
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_new_e17d9f43105b08be = function() {
    const ret = new Array();
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_new_from_slice_92f4d78ca282a2d2 = function(arg0, arg1) {
    const ret = new Uint8Array(getArrayU8FromWasm0(arg0, arg1));
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_new_no_args_ee98eee5275000a4 = function(arg0, arg1) {
    const ret = new Function(getStringFromWasm03(arg0, arg1));
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_new_with_byte_offset_and_length_46e3e6a5e9f9e89b = function(arg0, arg1, arg2) {
    const ret = new Uint8Array(getObject3(arg0), arg1 >>> 0, arg2 >>> 0);
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_prototypesetcall_2a6620b6922694b2 = function(arg0, arg1, arg2) {
    Uint8Array.prototype.set.call(getArrayU8FromWasm0(arg0, arg1), getObject3(arg2));
  };
  imports.wbg.__wbg_push_df81a39d04db858c = function(arg0, arg1) {
    const ret = getObject3(arg0).push(getObject3(arg1));
    return ret;
  };
  imports.wbg.__wbg_queueMicrotask_34d692c25c47d05b = function(arg0) {
    const ret = getObject3(arg0).queueMicrotask;
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_queueMicrotask_9d76cacb20c84d58 = function(arg0) {
    queueMicrotask(getObject3(arg0));
  };
  imports.wbg.__wbg_queue_1f589e8194b004a6 = function(arg0) {
    const ret = getObject3(arg0).queue;
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_requestAdapter_51be7e8ee7d08b87 = function(arg0, arg1) {
    const ret = getObject3(arg0).requestAdapter(getObject3(arg1));
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_requestDevice_338f0085866d40a2 = function(arg0, arg1) {
    const ret = getObject3(arg0).requestDevice(getObject3(arg1));
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_resolve_caf97c30b83f7053 = function(arg0) {
    const ret = Promise.resolve(getObject3(arg0));
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_setBindGroup_43392eaf8ea524fa = function() {
    return handleError3(function(arg0, arg1, arg2, arg3, arg4, arg5, arg6) {
      getObject3(arg0).setBindGroup(arg1 >>> 0, getObject3(arg2), getArrayU32FromWasm03(arg3, arg4), arg5, arg6 >>> 0);
    }, arguments);
  };
  imports.wbg.__wbg_setBindGroup_b90f6f79c7be4f96 = function(arg0, arg1, arg2) {
    getObject3(arg0).setBindGroup(arg1 >>> 0, getObject3(arg2));
  };
  imports.wbg.__wbg_setPipeline_e7c896fa93c7f292 = function(arg0, arg1) {
    getObject3(arg0).setPipeline(getObject3(arg1));
  };
  imports.wbg.__wbg_set_46a5ad2992412cb5 = function(arg0, arg1, arg2) {
    getObject3(arg0).set(getObject3(arg1), arg2 >>> 0);
  };
  imports.wbg.__wbg_set_access_c17e0a436ed1d78e = function(arg0, arg1) {
    getObject3(arg0).access = __wbindgen_enum_GpuStorageTextureAccess[arg1];
  };
  imports.wbg.__wbg_set_beginning_of_pass_write_index_90fab5f12cddf335 = function(arg0, arg1) {
    getObject3(arg0).beginningOfPassWriteIndex = arg1 >>> 0;
  };
  imports.wbg.__wbg_set_bind_group_layouts_9eff5e187a1db39e = function(arg0, arg1) {
    getObject3(arg0).bindGroupLayouts = getObject3(arg1);
  };
  imports.wbg.__wbg_set_binding_3ada8a83c514d419 = function(arg0, arg1) {
    getObject3(arg0).binding = arg1 >>> 0;
  };
  imports.wbg.__wbg_set_binding_9a389db987313ca9 = function(arg0, arg1) {
    getObject3(arg0).binding = arg1 >>> 0;
  };
  imports.wbg.__wbg_set_buffer_581ee8422928bd0d = function(arg0, arg1) {
    getObject3(arg0).buffer = getObject3(arg1);
  };
  imports.wbg.__wbg_set_buffer_ac25c198252221bd = function(arg0, arg1) {
    getObject3(arg0).buffer = getObject3(arg1);
  };
  imports.wbg.__wbg_set_c2abbebe8b9ebee1 = function() {
    return handleError3(function(arg0, arg1, arg2) {
      const ret = Reflect.set(getObject3(arg0), getObject3(arg1), getObject3(arg2));
      return ret;
    }, arguments);
  };
  imports.wbg.__wbg_set_code_1d146372551ab97f = function(arg0, arg1, arg2) {
    getObject3(arg0).code = getStringFromWasm03(arg1, arg2);
  };
  imports.wbg.__wbg_set_compute_edb2d4dd43759577 = function(arg0, arg1) {
    getObject3(arg0).compute = getObject3(arg1);
  };
  imports.wbg.__wbg_set_end_of_pass_write_index_bd98b6c885176c21 = function(arg0, arg1) {
    getObject3(arg0).endOfPassWriteIndex = arg1 >>> 0;
  };
  imports.wbg.__wbg_set_entries_136baaaafb25087f = function(arg0, arg1) {
    getObject3(arg0).entries = getObject3(arg1);
  };
  imports.wbg.__wbg_set_entries_7c41d594195ebe78 = function(arg0, arg1) {
    getObject3(arg0).entries = getObject3(arg1);
  };
  imports.wbg.__wbg_set_entry_point_6f3d3792022065f4 = function(arg0, arg1, arg2) {
    getObject3(arg0).entryPoint = getStringFromWasm03(arg1, arg2);
  };
  imports.wbg.__wbg_set_format_6ac892268eeef402 = function(arg0, arg1) {
    getObject3(arg0).format = __wbindgen_enum_GpuTextureFormat[arg1];
  };
  imports.wbg.__wbg_set_has_dynamic_offset_9dc29179158975e4 = function(arg0, arg1) {
    getObject3(arg0).hasDynamicOffset = arg1 !== 0;
  };
  imports.wbg.__wbg_set_label_21544401e31cd317 = function(arg0, arg1, arg2) {
    getObject3(arg0).label = getStringFromWasm03(arg1, arg2);
  };
  imports.wbg.__wbg_set_label_2312a64e22934a2b = function(arg0, arg1, arg2) {
    getObject3(arg0).label = getStringFromWasm03(arg1, arg2);
  };
  imports.wbg.__wbg_set_label_2ed86217d97ea3d5 = function(arg0, arg1, arg2) {
    getObject3(arg0).label = getStringFromWasm03(arg1, arg2);
  };
  imports.wbg.__wbg_set_label_4e4cb7e7f8cc2b59 = function(arg0, arg1, arg2) {
    getObject3(arg0).label = getStringFromWasm03(arg1, arg2);
  };
  imports.wbg.__wbg_set_label_81dd67dee9cd4287 = function(arg0, arg1, arg2) {
    getObject3(arg0).label = getStringFromWasm03(arg1, arg2);
  };
  imports.wbg.__wbg_set_label_8f9ebe053f8da7a0 = function(arg0, arg1, arg2) {
    getObject3(arg0).label = getStringFromWasm03(arg1, arg2);
  };
  imports.wbg.__wbg_set_label_a96e4bdaec7882ee = function(arg0, arg1, arg2) {
    getObject3(arg0).label = getStringFromWasm03(arg1, arg2);
  };
  imports.wbg.__wbg_set_label_bfbd23fc748f8f94 = function(arg0, arg1, arg2) {
    getObject3(arg0).label = getStringFromWasm03(arg1, arg2);
  };
  imports.wbg.__wbg_set_label_d400966bd7759b26 = function(arg0, arg1, arg2) {
    getObject3(arg0).label = getStringFromWasm03(arg1, arg2);
  };
  imports.wbg.__wbg_set_label_ecb2c1eab1d46433 = function(arg0, arg1, arg2) {
    getObject3(arg0).label = getStringFromWasm03(arg1, arg2);
  };
  imports.wbg.__wbg_set_layout_0770a97fe3411616 = function(arg0, arg1) {
    getObject3(arg0).layout = getObject3(arg1);
  };
  imports.wbg.__wbg_set_layout_640caab7a290275b = function(arg0, arg1) {
    getObject3(arg0).layout = getObject3(arg1);
  };
  imports.wbg.__wbg_set_mapped_at_creation_e0c884a30f64323b = function(arg0, arg1) {
    getObject3(arg0).mappedAtCreation = arg1 !== 0;
  };
  imports.wbg.__wbg_set_min_binding_size_4a9f4d0d9ee579af = function(arg0, arg1) {
    getObject3(arg0).minBindingSize = arg1;
  };
  imports.wbg.__wbg_set_module_3b5d2caf4d494fba = function(arg0, arg1) {
    getObject3(arg0).module = getObject3(arg1);
  };
  imports.wbg.__wbg_set_multisampled_f2de771b3ad62ff3 = function(arg0, arg1) {
    getObject3(arg0).multisampled = arg1 !== 0;
  };
  imports.wbg.__wbg_set_offset_a675629849c5f3b4 = function(arg0, arg1) {
    getObject3(arg0).offset = arg1;
  };
  imports.wbg.__wbg_set_power_preference_f4cead100f48bab0 = function(arg0, arg1) {
    getObject3(arg0).powerPreference = __wbindgen_enum_GpuPowerPreference[arg1];
  };
  imports.wbg.__wbg_set_query_set_9921033bb33d882c = function(arg0, arg1) {
    getObject3(arg0).querySet = getObject3(arg1);
  };
  imports.wbg.__wbg_set_required_features_e9ee2e22feba0db3 = function(arg0, arg1) {
    getObject3(arg0).requiredFeatures = getObject3(arg1);
  };
  imports.wbg.__wbg_set_resource_5a4cc69a127b394e = function(arg0, arg1) {
    getObject3(arg0).resource = getObject3(arg1);
  };
  imports.wbg.__wbg_set_sample_type_89fd8e71274ee6c2 = function(arg0, arg1) {
    getObject3(arg0).sampleType = __wbindgen_enum_GpuTextureSampleType[arg1];
  };
  imports.wbg.__wbg_set_sampler_ab33334fb83c5a17 = function(arg0, arg1) {
    getObject3(arg0).sampler = getObject3(arg1);
  };
  imports.wbg.__wbg_set_size_a877ed6f434871bd = function(arg0, arg1) {
    getObject3(arg0).size = arg1;
  };
  imports.wbg.__wbg_set_size_b2cab7e432ec25dc = function(arg0, arg1) {
    getObject3(arg0).size = arg1;
  };
  imports.wbg.__wbg_set_storage_texture_0634dd6c87ac1132 = function(arg0, arg1) {
    getObject3(arg0).storageTexture = getObject3(arg1);
  };
  imports.wbg.__wbg_set_texture_9dc3759e93cfbb84 = function(arg0, arg1) {
    getObject3(arg0).texture = getObject3(arg1);
  };
  imports.wbg.__wbg_set_timestamp_writes_be461aab39b4e744 = function(arg0, arg1) {
    getObject3(arg0).timestampWrites = getObject3(arg1);
  };
  imports.wbg.__wbg_set_type_4ff365ea9ad896aa = function(arg0, arg1) {
    getObject3(arg0).type = __wbindgen_enum_GpuBufferBindingType[arg1];
  };
  imports.wbg.__wbg_set_type_b4b2fc6fbad39aeb = function(arg0, arg1) {
    getObject3(arg0).type = __wbindgen_enum_GpuSamplerBindingType[arg1];
  };
  imports.wbg.__wbg_set_usage_a102e6844c6a65de = function(arg0, arg1) {
    getObject3(arg0).usage = arg1 >>> 0;
  };
  imports.wbg.__wbg_set_view_dimension_c6aedf84f79e2593 = function(arg0, arg1) {
    getObject3(arg0).viewDimension = __wbindgen_enum_GpuTextureViewDimension[arg1];
  };
  imports.wbg.__wbg_set_view_dimension_ccb64a21a1495106 = function(arg0, arg1) {
    getObject3(arg0).viewDimension = __wbindgen_enum_GpuTextureViewDimension[arg1];
  };
  imports.wbg.__wbg_set_visibility_3445d21752d17ded = function(arg0, arg1) {
    getObject3(arg0).visibility = arg1 >>> 0;
  };
  imports.wbg.__wbg_stack_0ed75d68575b0f3c = function(arg0, arg1) {
    const ret = getObject3(arg1).stack;
    const ptr1 = passStringToWasm03(ret, wasm3.__wbindgen_export, wasm3.__wbindgen_export2);
    const len1 = WASM_VECTOR_LEN3;
    getDataViewMemory03().setInt32(arg0 + 4 * 1, len1, true);
    getDataViewMemory03().setInt32(arg0 + 4 * 0, ptr1, true);
  };
  imports.wbg.__wbg_static_accessor_GLOBAL_89e1d9ac6a1b250e = function() {
    const ret = typeof global === "undefined" ? null : global;
    return isLikeNone3(ret) ? 0 : addHeapObject3(ret);
  };
  imports.wbg.__wbg_static_accessor_GLOBAL_THIS_8b530f326a9e48ac = function() {
    const ret = typeof globalThis === "undefined" ? null : globalThis;
    return isLikeNone3(ret) ? 0 : addHeapObject3(ret);
  };
  imports.wbg.__wbg_static_accessor_SELF_6fdf4b64710cc91b = function() {
    const ret = typeof self === "undefined" ? null : self;
    return isLikeNone3(ret) ? 0 : addHeapObject3(ret);
  };
  imports.wbg.__wbg_static_accessor_WINDOW_b45bfc5a37f6cfa2 = function() {
    const ret = typeof window === "undefined" ? null : window;
    return isLikeNone3(ret) ? 0 : addHeapObject3(ret);
  };
  imports.wbg.__wbg_submit_522f9e0b9d7e22fd = function(arg0, arg1) {
    getObject3(arg0).submit(getObject3(arg1));
  };
  imports.wbg.__wbg_then_4f46f6544e6b4a28 = function(arg0, arg1) {
    const ret = getObject3(arg0).then(getObject3(arg1));
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_then_70d05cf780a18d77 = function(arg0, arg1, arg2) {
    const ret = getObject3(arg0).then(getObject3(arg1), getObject3(arg2));
    return addHeapObject3(ret);
  };
  imports.wbg.__wbg_unmap_a7fc4fb3238304a4 = function(arg0) {
    getObject3(arg0).unmap();
  };
  imports.wbg.__wbg_writeBuffer_b3540dd159ff60f1 = function() {
    return handleError3(function(arg0, arg1, arg2, arg3, arg4, arg5) {
      getObject3(arg0).writeBuffer(getObject3(arg1), arg2, getObject3(arg3), arg4, arg5);
    }, arguments);
  };
  imports.wbg.__wbindgen_cast_2241b6af4c4b2941 = function(arg0, arg1) {
    const ret = getStringFromWasm03(arg0, arg1);
    return addHeapObject3(ret);
  };
  imports.wbg.__wbindgen_cast_322a469a0a167f2d = function(arg0, arg1) {
    const ret = makeMutClosure3(arg0, arg1, wasm3.__wasm_bindgen_func_elem_775, __wasm_bindgen_func_elem_782);
    return addHeapObject3(ret);
  };
  imports.wbg.__wbindgen_cast_cb9088102bce6b30 = function(arg0, arg1) {
    const ret = getArrayU8FromWasm0(arg0, arg1);
    return addHeapObject3(ret);
  };
  imports.wbg.__wbindgen_cast_d6cd19b81560fd6e = function(arg0) {
    const ret = arg0;
    return addHeapObject3(ret);
  };
  imports.wbg.__wbindgen_object_clone_ref = function(arg0) {
    const ret = getObject3(arg0);
    return addHeapObject3(ret);
  };
  imports.wbg.__wbindgen_object_drop_ref = function(arg0) {
    takeObject3(arg0);
  };
  return imports;
}
function __wbg_finalize_init3(instance, module) {
  wasm3 = instance.exports;
  __wbg_init3.__wbindgen_wasm_module = module;
  cachedDataViewMemory03 = null;
  cachedFloat32ArrayMemory03 = null;
  cachedUint32ArrayMemory03 = null;
  cachedUint8ArrayMemory03 = null;
  return wasm3;
}
function initSync3(module) {
  if (wasm3 !== void 0) return wasm3;
  if (typeof module !== "undefined") {
    if (Object.getPrototypeOf(module) === Object.prototype) {
      ({ module } = module);
    } else {
      console.warn("using deprecated parameters for `initSync()`; pass a single object instead");
    }
  }
  const imports = __wbg_get_imports3();
  if (!(module instanceof WebAssembly.Module)) {
    module = new WebAssembly.Module(module);
  }
  const instance = new WebAssembly.Instance(module, imports);
  return __wbg_finalize_init3(instance, module);
}
async function __wbg_init3(module_or_path) {
  if (wasm3 !== void 0) return wasm3;
  if (typeof module_or_path !== "undefined") {
    if (Object.getPrototypeOf(module_or_path) === Object.prototype) {
      ({ module_or_path } = module_or_path);
    } else {
      console.warn("using deprecated parameters for the initialization function; pass a single object instead");
    }
  }
  if (typeof module_or_path === "undefined") {
    module_or_path = new URL("rusto_webgpu_bg.wasm", import.meta.url);
  }
  const imports = __wbg_get_imports3();
  if (typeof module_or_path === "string" || typeof Request === "function" && module_or_path instanceof Request || typeof URL === "function" && module_or_path instanceof URL) {
    module_or_path = fetch(module_or_path);
  }
  const { instance, module } = await __wbg_load3(await module_or_path, imports);
  return __wbg_finalize_init3(instance, module);
}
var wasm3, heap3, heap_next3, WASM_VECTOR_LEN3, cachedUint8ArrayMemory03, cachedTextEncoder3, cachedDataViewMemory03, cachedTextDecoder3, MAX_SAFARI_DECODE_BYTES3, numBytesDecoded3, cachedUint32ArrayMemory03, CLOSURE_DTORS3, cachedFloat32ArrayMemory03, __wbindgen_enum_GpuBufferBindingType, __wbindgen_enum_GpuPowerPreference, __wbindgen_enum_GpuSamplerBindingType, __wbindgen_enum_GpuStorageTextureAccess, __wbindgen_enum_GpuTextureFormat, __wbindgen_enum_GpuTextureSampleType, __wbindgen_enum_GpuTextureViewDimension, InferenceOutputFinalization3, InferenceOutput3, RtenModelFinalization3, RtenModel3, RtenOcrPipelineFinalization3, RtenOcrPipeline3, EXPECTED_RESPONSE_TYPES3, rusto_webgpu_default;
var init_rusto_webgpu = __esm({
  "node_modules/@rustors/web/dist/wasm/rusto_webgpu.js"() {
    heap3 = new Array(128).fill(void 0);
    heap3.push(void 0, null, true, false);
    heap_next3 = heap3.length;
    WASM_VECTOR_LEN3 = 0;
    cachedUint8ArrayMemory03 = null;
    cachedTextEncoder3 = new TextEncoder();
    if (!("encodeInto" in cachedTextEncoder3)) {
      cachedTextEncoder3.encodeInto = function(arg, view) {
        const buf = cachedTextEncoder3.encode(arg);
        view.set(buf);
        return {
          read: arg.length,
          written: buf.length
        };
      };
    }
    cachedDataViewMemory03 = null;
    cachedTextDecoder3 = new TextDecoder("utf-8", { ignoreBOM: true, fatal: true });
    cachedTextDecoder3.decode();
    MAX_SAFARI_DECODE_BYTES3 = 2146435072;
    numBytesDecoded3 = 0;
    cachedUint32ArrayMemory03 = null;
    CLOSURE_DTORS3 = typeof FinalizationRegistry === "undefined" ? { register: () => {
    }, unregister: () => {
    } } : new FinalizationRegistry((state) => state.dtor(state.a, state.b));
    cachedFloat32ArrayMemory03 = null;
    __wbindgen_enum_GpuBufferBindingType = ["uniform", "storage", "read-only-storage"];
    __wbindgen_enum_GpuPowerPreference = ["low-power", "high-performance"];
    __wbindgen_enum_GpuSamplerBindingType = ["filtering", "non-filtering", "comparison"];
    __wbindgen_enum_GpuStorageTextureAccess = ["write-only", "read-only", "read-write"];
    __wbindgen_enum_GpuTextureFormat = ["r8unorm", "r8snorm", "r8uint", "r8sint", "r16uint", "r16sint", "r16float", "rg8unorm", "rg8snorm", "rg8uint", "rg8sint", "r32uint", "r32sint", "r32float", "rg16uint", "rg16sint", "rg16float", "rgba8unorm", "rgba8unorm-srgb", "rgba8snorm", "rgba8uint", "rgba8sint", "bgra8unorm", "bgra8unorm-srgb", "rgb9e5ufloat", "rgb10a2uint", "rgb10a2unorm", "rg11b10ufloat", "rg32uint", "rg32sint", "rg32float", "rgba16uint", "rgba16sint", "rgba16float", "rgba32uint", "rgba32sint", "rgba32float", "stencil8", "depth16unorm", "depth24plus", "depth24plus-stencil8", "depth32float", "depth32float-stencil8", "bc1-rgba-unorm", "bc1-rgba-unorm-srgb", "bc2-rgba-unorm", "bc2-rgba-unorm-srgb", "bc3-rgba-unorm", "bc3-rgba-unorm-srgb", "bc4-r-unorm", "bc4-r-snorm", "bc5-rg-unorm", "bc5-rg-snorm", "bc6h-rgb-ufloat", "bc6h-rgb-float", "bc7-rgba-unorm", "bc7-rgba-unorm-srgb", "etc2-rgb8unorm", "etc2-rgb8unorm-srgb", "etc2-rgb8a1unorm", "etc2-rgb8a1unorm-srgb", "etc2-rgba8unorm", "etc2-rgba8unorm-srgb", "eac-r11unorm", "eac-r11snorm", "eac-rg11unorm", "eac-rg11snorm", "astc-4x4-unorm", "astc-4x4-unorm-srgb", "astc-5x4-unorm", "astc-5x4-unorm-srgb", "astc-5x5-unorm", "astc-5x5-unorm-srgb", "astc-6x5-unorm", "astc-6x5-unorm-srgb", "astc-6x6-unorm", "astc-6x6-unorm-srgb", "astc-8x5-unorm", "astc-8x5-unorm-srgb", "astc-8x6-unorm", "astc-8x6-unorm-srgb", "astc-8x8-unorm", "astc-8x8-unorm-srgb", "astc-10x5-unorm", "astc-10x5-unorm-srgb", "astc-10x6-unorm", "astc-10x6-unorm-srgb", "astc-10x8-unorm", "astc-10x8-unorm-srgb", "astc-10x10-unorm", "astc-10x10-unorm-srgb", "astc-12x10-unorm", "astc-12x10-unorm-srgb", "astc-12x12-unorm", "astc-12x12-unorm-srgb"];
    __wbindgen_enum_GpuTextureSampleType = ["float", "unfilterable-float", "depth", "sint", "uint"];
    __wbindgen_enum_GpuTextureViewDimension = ["1d", "2d", "2d-array", "cube", "cube-array", "3d"];
    InferenceOutputFinalization3 = typeof FinalizationRegistry === "undefined" ? { register: () => {
    }, unregister: () => {
    } } : new FinalizationRegistry((ptr) => wasm3.__wbg_inferenceoutput_free(ptr >>> 0, 1));
    InferenceOutput3 = class _InferenceOutput {
      static __wrap(ptr) {
        ptr = ptr >>> 0;
        const obj = Object.create(_InferenceOutput.prototype);
        obj.__wbg_ptr = ptr;
        InferenceOutputFinalization3.register(obj, obj.__wbg_ptr, obj);
        return obj;
      }
      __destroy_into_raw() {
        const ptr = this.__wbg_ptr;
        this.__wbg_ptr = 0;
        InferenceOutputFinalization3.unregister(this);
        return ptr;
      }
      free() {
        const ptr = this.__destroy_into_raw();
        wasm3.__wbg_inferenceoutput_free(ptr, 0);
      }
      /**
       * @returns {Float32Array}
       */
      get data() {
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          wasm3.inferenceoutput_data(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          var v1 = getArrayF32FromWasm03(r0, r1).slice();
          wasm3.__wbindgen_export4(r0, r1 * 4, 4);
          return v1;
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @returns {Uint32Array}
       */
      get shape() {
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          wasm3.inferenceoutput_shape(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          var v1 = getArrayU32FromWasm03(r0, r1).slice();
          wasm3.__wbindgen_export4(r0, r1 * 4, 4);
          return v1;
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
        }
      }
    };
    if (Symbol.dispose) InferenceOutput3.prototype[Symbol.dispose] = InferenceOutput3.prototype.free;
    RtenModelFinalization3 = typeof FinalizationRegistry === "undefined" ? { register: () => {
    }, unregister: () => {
    } } : new FinalizationRegistry((ptr) => wasm3.__wbg_rtenmodel_free(ptr >>> 0, 1));
    RtenModel3 = class {
      __destroy_into_raw() {
        const ptr = this.__wbg_ptr;
        this.__wbg_ptr = 0;
        RtenModelFinalization3.unregister(this);
        return ptr;
      }
      free() {
        const ptr = this.__destroy_into_raw();
        wasm3.__wbg_rtenmodel_free(ptr, 0);
      }
      /**
       * @returns {Uint32Array}
       */
      outputIds() {
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          wasm3.rtenmodel_outputIds(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          var v1 = getArrayU32FromWasm03(r0, r1).slice();
          wasm3.__wbindgen_export4(r0, r1 * 4, 4);
          return v1;
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {number} input_id
       * @param {Uint32Array} input_shape
       * @param {Float32Array} input_data
       * @param {number} output_id
       * @returns {InferenceOutput}
       */
      runWithIds(input_id, input_shape, input_data, output_id) {
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray32ToWasm03(input_shape, wasm3.__wbindgen_export);
          const len0 = WASM_VECTOR_LEN3;
          const ptr1 = passArrayF32ToWasm03(input_data, wasm3.__wbindgen_export);
          const len1 = WASM_VECTOR_LEN3;
          wasm3.rtenmodel_runWithIds(retptr, this.__wbg_ptr, input_id, ptr0, len0, ptr1, len1, output_id);
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory03().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject3(r1);
          }
          return InferenceOutput3.__wrap(r0);
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {Uint8Array} model_data
       */
      constructor(model_data) {
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm03(model_data, wasm3.__wbindgen_export);
          const len0 = WASM_VECTOR_LEN3;
          wasm3.rtenmodel_new(retptr, ptr0, len0);
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory03().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject3(r1);
          }
          this.__wbg_ptr = r0 >>> 0;
          RtenModelFinalization3.register(this, this.__wbg_ptr, this);
          return this;
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {Uint32Array} input_shape
       * @param {Float32Array} input_data
       * @returns {InferenceOutput}
       */
      run(input_shape, input_data) {
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray32ToWasm03(input_shape, wasm3.__wbindgen_export);
          const len0 = WASM_VECTOR_LEN3;
          const ptr1 = passArrayF32ToWasm03(input_data, wasm3.__wbindgen_export);
          const len1 = WASM_VECTOR_LEN3;
          wasm3.rtenmodel_run(retptr, this.__wbg_ptr, ptr0, len0, ptr1, len1);
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory03().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject3(r1);
          }
          return InferenceOutput3.__wrap(r0);
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {string} name
       * @returns {number | undefined}
       */
      findNode(name) {
        const ptr0 = passStringToWasm03(name, wasm3.__wbindgen_export, wasm3.__wbindgen_export2);
        const len0 = WASM_VECTOR_LEN3;
        const ret = wasm3.rtenmodel_findNode(this.__wbg_ptr, ptr0, len0);
        return ret === 4294967297 ? void 0 : ret;
      }
      /**
       * @returns {Uint32Array}
       */
      inputIds() {
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          wasm3.rtenmodel_inputIds(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          var v1 = getArrayU32FromWasm03(r0, r1).slice();
          wasm3.__wbindgen_export4(r0, r1 * 4, 4);
          return v1;
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {number} num_items
       * @param {Float32Array} feats_data
       * @returns {InferenceOutput}
       */
      runOrder(num_items, feats_data) {
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArrayF32ToWasm03(feats_data, wasm3.__wbindgen_export);
          const len0 = WASM_VECTOR_LEN3;
          wasm3.rtenmodel_runOrder(retptr, this.__wbg_ptr, num_items, ptr0, len0);
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory03().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject3(r1);
          }
          return InferenceOutput3.__wrap(r0);
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
        }
      }
    };
    if (Symbol.dispose) RtenModel3.prototype[Symbol.dispose] = RtenModel3.prototype.free;
    RtenOcrPipelineFinalization3 = typeof FinalizationRegistry === "undefined" ? { register: () => {
    }, unregister: () => {
    } } : new FinalizationRegistry((ptr) => wasm3.__wbg_rtenocrpipeline_free(ptr >>> 0, 1));
    RtenOcrPipeline3 = class _RtenOcrPipeline {
      static __wrap(ptr) {
        ptr = ptr >>> 0;
        const obj = Object.create(_RtenOcrPipeline.prototype);
        obj.__wbg_ptr = ptr;
        RtenOcrPipelineFinalization3.register(obj, obj.__wbg_ptr, obj);
        return obj;
      }
      __destroy_into_raw() {
        const ptr = this.__wbg_ptr;
        this.__wbg_ptr = 0;
        RtenOcrPipelineFinalization3.unregister(this);
        return ptr;
      }
      free() {
        const ptr = this.__destroy_into_raw();
        wasm3.__wbg_rtenocrpipeline_free(ptr, 0);
      }
      /**
       * Run full OCR pipeline directly in WebAssembly accepting RGBA or RGB buffers with runtime options.
       * @param {Uint8Array} image_bytes
       * @param {number} width
       * @param {number} height
       * @param {number} channels
       * @param {number | null} [stride]
       * @param {string | null} [options_json]
       * @returns {string}
       */
      detectText(image_bytes, width, height, channels, stride, options_json) {
        let deferred4_0;
        let deferred4_1;
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm03(image_bytes, wasm3.__wbindgen_export);
          const len0 = WASM_VECTOR_LEN3;
          var ptr1 = isLikeNone3(options_json) ? 0 : passStringToWasm03(options_json, wasm3.__wbindgen_export, wasm3.__wbindgen_export2);
          var len1 = WASM_VECTOR_LEN3;
          wasm3.rtenocrpipeline_detectText(retptr, this.__wbg_ptr, ptr0, len0, width, height, channels, isLikeNone3(stride) ? 4294967297 : stride >>> 0, ptr1, len1);
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory03().getInt32(retptr + 4 * 2, true);
          var r3 = getDataViewMemory03().getInt32(retptr + 4 * 3, true);
          var ptr3 = r0;
          var len3 = r1;
          if (r3) {
            ptr3 = 0;
            len3 = 0;
            throw takeObject3(r2);
          }
          deferred4_0 = ptr3;
          deferred4_1 = len3;
          return getStringFromWasm03(ptr3, len3);
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
          wasm3.__wbindgen_export4(deferred4_0, deferred4_1, 1);
        }
      }
      /**
       * Run full OCR pipeline on raw RGB pixels directly in WebAssembly.
       * @param {Uint8Array} image_rgb
       * @param {number} width
       * @param {number} height
       * @param {number | null} [stride]
       * @param {string | null} [options_json]
       * @returns {string}
       */
      detectTextRgb(image_rgb, width, height, stride, options_json) {
        let deferred4_0;
        let deferred4_1;
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm03(image_rgb, wasm3.__wbindgen_export);
          const len0 = WASM_VECTOR_LEN3;
          var ptr1 = isLikeNone3(options_json) ? 0 : passStringToWasm03(options_json, wasm3.__wbindgen_export, wasm3.__wbindgen_export2);
          var len1 = WASM_VECTOR_LEN3;
          wasm3.rtenocrpipeline_detectTextRgb(retptr, this.__wbg_ptr, ptr0, len0, width, height, isLikeNone3(stride) ? 4294967297 : stride >>> 0, ptr1, len1);
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory03().getInt32(retptr + 4 * 2, true);
          var r3 = getDataViewMemory03().getInt32(retptr + 4 * 3, true);
          var ptr3 = r0;
          var len3 = r1;
          if (r3) {
            ptr3 = 0;
            len3 = 0;
            throw takeObject3(r2);
          }
          deferred4_0 = ptr3;
          deferred4_1 = len3;
          return getStringFromWasm03(ptr3, len3);
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
          wasm3.__wbindgen_export4(deferred4_0, deferred4_1, 1);
        }
      }
      /**
       * @param {Uint8Array} det_data
       * @param {Uint8Array} rec_data
       * @param {string} dict_text
       * @param {Uint8Array | null} [layout_data]
       * @returns {RtenOcrPipeline}
       */
      static newWithModels(det_data, rec_data, dict_text, layout_data) {
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm03(det_data, wasm3.__wbindgen_export);
          const len0 = WASM_VECTOR_LEN3;
          const ptr1 = passArray8ToWasm03(rec_data, wasm3.__wbindgen_export);
          const len1 = WASM_VECTOR_LEN3;
          const ptr2 = passStringToWasm03(dict_text, wasm3.__wbindgen_export, wasm3.__wbindgen_export2);
          const len2 = WASM_VECTOR_LEN3;
          var ptr3 = isLikeNone3(layout_data) ? 0 : passArray8ToWasm03(layout_data, wasm3.__wbindgen_export);
          var len3 = WASM_VECTOR_LEN3;
          wasm3.rtenocrpipeline_newWithModels(retptr, ptr0, len0, ptr1, len1, ptr2, len2, ptr3, len3);
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory03().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject3(r1);
          }
          return _RtenOcrPipeline.__wrap(r0);
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * @param {Uint8Array} layout_data
       */
      setLayoutModel(layout_data) {
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm03(layout_data, wasm3.__wbindgen_export);
          const len0 = WASM_VECTOR_LEN3;
          wasm3.rtenocrpipeline_setLayoutModel(retptr, this.__wbg_ptr, ptr0, len0);
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          if (r1) {
            throw takeObject3(r0);
          }
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * Run full OCR pipeline directly in WebAssembly with calibrated image optimization
       * @param {Uint8Array} image_rgba
       * @param {number} width
       * @param {number} height
       * @param {number} det_thresh
       * @param {number} box_thresh
       * @param {number} unclip_ratio
       * @param {boolean} apply_calibration
       * @param {number | null} [max_side_len]
       * @param {number | null} [descreen_strength]
       * @returns {string}
       */
      detectAndRecognize(image_rgba, width, height, det_thresh, box_thresh, unclip_ratio, apply_calibration, max_side_len, descreen_strength) {
        let deferred3_0;
        let deferred3_1;
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm03(image_rgba, wasm3.__wbindgen_export);
          const len0 = WASM_VECTOR_LEN3;
          wasm3.rtenocrpipeline_detectAndRecognize(retptr, this.__wbg_ptr, ptr0, len0, width, height, det_thresh, box_thresh, unclip_ratio, apply_calibration, isLikeNone3(max_side_len) ? 4294967297 : max_side_len >>> 0, isLikeNone3(descreen_strength) ? 4294967297 : Math.fround(descreen_strength));
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory03().getInt32(retptr + 4 * 2, true);
          var r3 = getDataViewMemory03().getInt32(retptr + 4 * 3, true);
          var ptr2 = r0;
          var len2 = r1;
          if (r3) {
            ptr2 = 0;
            len2 = 0;
            throw takeObject3(r2);
          }
          deferred3_0 = ptr2;
          deferred3_1 = len2;
          return getStringFromWasm03(ptr2, len2);
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
          wasm3.__wbindgen_export4(deferred3_0, deferred3_1, 1);
        }
      }
      /**
       * @param {Uint8Array} det_data
       * @param {Uint8Array} rec_data
       * @param {string} dict_text
       */
      constructor(det_data, rec_data, dict_text) {
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          const ptr0 = passArray8ToWasm03(det_data, wasm3.__wbindgen_export);
          const len0 = WASM_VECTOR_LEN3;
          const ptr1 = passArray8ToWasm03(rec_data, wasm3.__wbindgen_export);
          const len1 = WASM_VECTOR_LEN3;
          const ptr2 = passStringToWasm03(dict_text, wasm3.__wbindgen_export, wasm3.__wbindgen_export2);
          const len2 = WASM_VECTOR_LEN3;
          wasm3.rtenocrpipeline_new(retptr, ptr0, len0, ptr1, len1, ptr2, len2);
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          var r2 = getDataViewMemory03().getInt32(retptr + 4 * 2, true);
          if (r2) {
            throw takeObject3(r1);
          }
          this.__wbg_ptr = r0 >>> 0;
          RtenOcrPipelineFinalization3.register(this, this.__wbg_ptr, this);
          return this;
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
        }
      }
      /**
       * Returns the engine library version string.
       * @returns {string}
       */
      version() {
        let deferred1_0;
        let deferred1_1;
        try {
          const retptr = wasm3.__wbindgen_add_to_stack_pointer(-16);
          wasm3.rtenocrpipeline_version(retptr, this.__wbg_ptr);
          var r0 = getDataViewMemory03().getInt32(retptr + 4 * 0, true);
          var r1 = getDataViewMemory03().getInt32(retptr + 4 * 1, true);
          deferred1_0 = r0;
          deferred1_1 = r1;
          return getStringFromWasm03(r0, r1);
        } finally {
          wasm3.__wbindgen_add_to_stack_pointer(16);
          wasm3.__wbindgen_export4(deferred1_0, deferred1_1, 1);
        }
      }
      /**
       * Returns whether the pipeline is initialized and ready.
       * @returns {boolean}
       */
      isReady() {
        const ret = wasm3.rtenocrpipeline_isReady(this.__wbg_ptr);
        return ret !== 0;
      }
    };
    if (Symbol.dispose) RtenOcrPipeline3.prototype[Symbol.dispose] = RtenOcrPipeline3.prototype.free;
    EXPECTED_RESPONSE_TYPES3 = /* @__PURE__ */ new Set(["basic", "cors", "default"]);
    rusto_webgpu_default = __wbg_init3;
  }
});

// node_modules/@rustors/web/dist/engine/wasmLoader.js
var require_wasmLoader = __commonJS({
  "node_modules/@rustors/web/dist/engine/wasmLoader.js"(exports) {
    "use strict";
    var __createBinding = exports && exports.__createBinding || (Object.create ? function(o, m, k, k2) {
      if (k2 === void 0) k2 = k;
      var desc = Object.getOwnPropertyDescriptor(m, k);
      if (!desc || ("get" in desc ? !m.__esModule : desc.writable || desc.configurable)) {
        desc = { enumerable: true, get: function() {
          return m[k];
        } };
      }
      Object.defineProperty(o, k2, desc);
    } : function(o, m, k, k2) {
      if (k2 === void 0) k2 = k;
      o[k2] = m[k];
    });
    var __setModuleDefault = exports && exports.__setModuleDefault || (Object.create ? function(o, v) {
      Object.defineProperty(o, "default", { enumerable: true, value: v });
    } : function(o, v) {
      o["default"] = v;
    });
    var __importStar = exports && exports.__importStar || /* @__PURE__ */ function() {
      var ownKeys = function(o) {
        ownKeys = Object.getOwnPropertyNames || function(o2) {
          var ar = [];
          for (var k in o2) if (Object.prototype.hasOwnProperty.call(o2, k)) ar[ar.length] = k;
          return ar;
        };
        return ownKeys(o);
      };
      return function(mod) {
        if (mod && mod.__esModule) return mod;
        var result = {};
        if (mod != null) {
          for (var k = ownKeys(mod), i = 0; i < k.length; i++) if (k[i] !== "default") __createBinding(result, mod, k[i]);
        }
        __setModuleDefault(result, mod);
        return result;
      };
    }();
    Object.defineProperty(exports, "__esModule", { value: true });
    exports.RtenModel = exports.RtenOcrPipeline = void 0;
    exports.initWasmRuntime = initWasmRuntime;
    exports.isWasmRuntimeInitialized = isWasmRuntimeInitialized;
    exports.getActiveEngineBackend = getActiveEngineBackend;
    exports.resolveBinaryBuffer = resolveBinaryBuffer;
    exports.resolveTextContent = resolveTextContent;
    exports.loadModelAssets = loadModelAssets;
    var rusto_nn_js_1 = __importStar((init_rusto_nn(), __toCommonJS(rusto_nn_exports)));
    var rusto_rten_js_1 = __importStar((init_rusto_rten(), __toCommonJS(rusto_rten_exports)));
    var rusto_webgpu_js_1 = __importStar((init_rusto_webgpu(), __toCommonJS(rusto_webgpu_exports)));
    var activeBackend = "rusto-nn";
    var activePipelineClass = rusto_nn_js_1.RtenOcrPipeline;
    var activeModelClass = rusto_nn_js_1.RtenModel;
    var initializedBackends = /* @__PURE__ */ new Set();
    async function initWasmRuntime(wasmSource, backend = "rusto-nn") {
      activeBackend = backend;
      if (backend === "rusto-webgpu") {
        if (!initializedBackends.has("rusto-webgpu")) {
          if (wasmSource) {
            await (0, rusto_webgpu_js_1.default)(wasmSource);
          } else {
            await (0, rusto_webgpu_js_1.default)();
          }
          const hasWebGpuInBrowser = typeof navigator !== "undefined" && "gpu" in navigator && Boolean(navigator.gpu);
          if (hasWebGpuInBrowser) {
            try {
              await (0, rusto_webgpu_js_1.initWebGpu)();
            } catch (err) {
              console.warn("WebGPU compute initialization failed; falling back to CPU execution:", err);
            }
          }
          initializedBackends.add("rusto-webgpu");
        }
        activePipelineClass = rusto_webgpu_js_1.RtenOcrPipeline;
        activeModelClass = rusto_webgpu_js_1.RtenModel;
        return;
      }
      if (backend === "rusto-rten") {
        if (!initializedBackends.has("rusto-rten")) {
          if (wasmSource) {
            await (0, rusto_rten_js_1.default)(wasmSource);
          } else {
            await (0, rusto_rten_js_1.default)();
          }
          initializedBackends.add("rusto-rten");
        }
        activePipelineClass = rusto_rten_js_1.RtenOcrPipeline;
        activeModelClass = rusto_rten_js_1.RtenModel;
        return;
      }
      if (!initializedBackends.has("rusto-nn")) {
        if (wasmSource) {
          await (0, rusto_nn_js_1.default)(wasmSource);
        } else {
          await (0, rusto_nn_js_1.default)();
        }
        initializedBackends.add("rusto-nn");
      }
      activePipelineClass = rusto_nn_js_1.RtenOcrPipeline;
      activeModelClass = rusto_nn_js_1.RtenModel;
    }
    function isWasmRuntimeInitialized() {
      return initializedBackends.has(activeBackend);
    }
    function getActiveEngineBackend() {
      if (activeBackend === "rusto-webgpu") {
        return typeof rusto_webgpu_js_1.engineBackend === "function" ? (0, rusto_webgpu_js_1.engineBackend)() : "rusto-webgpu";
      }
      if (activeBackend === "rusto-rten") {
        return typeof rusto_rten_js_1.engineBackend === "function" ? (0, rusto_rten_js_1.engineBackend)() : "rusto-rten";
      }
      return typeof rusto_nn_js_1.engineBackend === "function" ? (0, rusto_nn_js_1.engineBackend)() : "rusto-nn";
    }
    var RtenOcrPipeline4 = class {
      constructor(detection, recognition, dictionary, layout) {
        if (!activePipelineClass) {
          throw new Error("WebAssembly runtime not initialized. Call initialize() first.");
        }
        if (typeof activePipelineClass.newWithModels === "function" && layout) {
          this._inner = activePipelineClass.newWithModels(detection, recognition, dictionary, layout);
        } else {
          this._inner = new activePipelineClass(detection, recognition, dictionary);
          if (layout && typeof this._inner.setLayoutModel === "function") {
            this._inner.setLayoutModel(layout);
          }
        }
      }
      setLayoutModel(layout_data) {
        if (this._inner && typeof this._inner.setLayoutModel === "function") {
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
        return this._inner ? this._inner.version() : "";
      }
      free() {
        if (this._inner && typeof this._inner.free === "function") {
          this._inner.free();
        }
      }
    };
    exports.RtenOcrPipeline = RtenOcrPipeline4;
    var RtenModel4 = class {
      constructor(model_data) {
        if (!activeModelClass) {
          throw new Error("WebAssembly runtime not initialized. Call initialize() first.");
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
        if (this._inner && typeof this._inner.free === "function") {
          this._inner.free();
        }
      }
    };
    exports.RtenModel = RtenModel4;
    var disposeSymbol = Symbol.dispose;
    if (disposeSymbol) {
      RtenOcrPipeline4.prototype[disposeSymbol] = function() {
        this.free();
      };
      RtenModel4.prototype[disposeSymbol] = function() {
        this.free();
      };
    }
    async function resolveBinaryBuffer(input, assetName) {
      if (!input)
        return void 0;
      if (input instanceof Uint8Array) {
        return input;
      }
      if (input instanceof ArrayBuffer) {
        return new Uint8Array(input);
      }
      if (typeof input === "string") {
        if (typeof fetch !== "function") {
          throw new Error(`fetch is unavailable to load asset [${assetName}] from "${input}".`);
        }
        const response = await fetch(input);
        if (!response.ok) {
          throw new Error(`Failed to load [${assetName}] from "${input}": ${response.statusText}`);
        }
        const arrayBuffer = await response.arrayBuffer();
        return new Uint8Array(arrayBuffer);
      }
      return void 0;
    }
    async function resolveTextContent(input, _assetName) {
      if (!input)
        return void 0;
      if (input instanceof Uint8Array || input instanceof ArrayBuffer) {
        const decoder = new TextDecoder("utf-8");
        return decoder.decode(input);
      }
      if (typeof input === "string") {
        if (input.includes("\n")) {
          return input;
        }
        if (typeof fetch === "function") {
          try {
            const res = await fetch(input);
            if (res.ok) {
              return await res.text();
            }
          } catch {
          }
        }
        return input;
      }
      return void 0;
    }
    async function loadModelAssets(modelsConfig) {
      if (!modelsConfig) {
        return {};
      }
      const [det, rec, dict, cls, orient, layout] = await Promise.all([
        resolveBinaryBuffer(modelsConfig.detection, "detection"),
        resolveBinaryBuffer(modelsConfig.recognition, "recognition"),
        resolveTextContent(modelsConfig.dictionary, "dictionary"),
        resolveBinaryBuffer(modelsConfig.classification, "classification"),
        resolveBinaryBuffer(modelsConfig.orientation, "orientation"),
        resolveBinaryBuffer(modelsConfig.layout, "layout")
      ]);
      return {
        detection: det,
        recognition: rec,
        dictionary: dict,
        classification: cls,
        orientation: orient,
        layout
      };
    }
  }
});

// node_modules/@rustors/web/dist/engine/workerBridge.js
var require_workerBridge = __commonJS({
  "node_modules/@rustors/web/dist/engine/workerBridge.js"(exports) {
    "use strict";
    Object.defineProperty(exports, "__esModule", { value: true });
    exports.OcrWorkerBridge = void 0;
    var OcrWorkerBridge = class {
      constructor(workerInstance) {
        this.worker = null;
        this.messageCounter = 0;
        this.pendingRequests = /* @__PURE__ */ new Map();
        if (workerInstance) {
          this.attachWorker(workerInstance);
        }
      }
      isAvailable() {
        return this.worker !== null;
      }
      attachWorker(worker) {
        this.worker = worker;
        this.worker.onmessage = (event) => {
          const { id, type, results, error } = event.data;
          const pending = this.pendingRequests.get(id);
          if (!pending)
            return;
          this.pendingRequests.delete(id);
          if (type === "ERROR") {
            pending.reject(new Error(error || "Unknown Web Worker error occurred."));
          } else {
            pending.resolve(results);
          }
        };
        this.worker.onerror = (err) => {
          for (const [, { reject }] of this.pendingRequests) {
            reject(new Error(`Worker execution error: ${err.message}`));
          }
          this.pendingRequests.clear();
        };
      }
      async initialize(config) {
        if (!this.worker && typeof Worker !== "undefined") {
          try {
            if (config.workerUrl) {
              const w = new Worker(config.workerUrl, { type: "module" });
              this.attachWorker(w);
            }
          } catch (e) {
            console.warn("Worker instantiation failed; will execute on main thread:", e);
            return;
          }
        }
        if (!this.worker)
          return;
        const id = ++this.messageCounter;
        return new Promise((resolve, reject) => {
          this.pendingRequests.set(id, { resolve, reject });
          this.worker.postMessage({ id, type: "INIT", config });
        });
      }
      async detect(image, options) {
        if (!this.worker) {
          throw new Error("Worker is not running.");
        }
        const id = ++this.messageCounter;
        return new Promise((resolve, reject) => {
          this.pendingRequests.set(id, { resolve, reject });
          this.worker.postMessage({ id, type: "DETECT", image, options });
        });
      }
      async detectRgb(pixels, width, height, stride, options) {
        if (!this.worker) {
          throw new Error("Worker is not running.");
        }
        const id = ++this.messageCounter;
        const rgb = { pixels, width, height, stride };
        return new Promise((resolve, reject) => {
          this.pendingRequests.set(id, { resolve, reject });
          this.worker.postMessage({ id, type: "DETECT_RGB", rgb, options });
        });
      }
      terminate() {
        if (this.worker) {
          this.worker.terminate();
          this.worker = null;
        }
        for (const [, { reject }] of this.pendingRequests) {
          reject(new Error("Worker was terminated."));
        }
        this.pendingRequests.clear();
      }
    };
    exports.OcrWorkerBridge = OcrWorkerBridge;
  }
});

// node_modules/@rustors/web/dist/engine/webEngine.js
var require_webEngine = __commonJS({
  "node_modules/@rustors/web/dist/engine/webEngine.js"(exports) {
    "use strict";
    Object.defineProperty(exports, "__esModule", { value: true });
    exports.WebOcrEngine = exports.DetectTextBuilder = void 0;
    var imageUtils_js_1 = require_imageUtils();
    var wasmLoader_js_1 = require_wasmLoader();
    var workerBridge_js_1 = require_workerBridge();
    var DetectTextBuilder = class {
      constructor(engine, source = null) {
        this._source = null;
        this._rgbSource = null;
        this._options = {};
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
        this._options.output = "lines";
        return this;
      }
      /** Set output format to word-level results. */
      asWords() {
        this._options.output = "words";
        return this;
      }
      /** Set output format to 2D spatial text layout. */
      asSpatial() {
        this._options.output = "spatial";
        return this;
      }
      /** Set output format to TSV (tab-separated values). */
      asTsv() {
        this._options.output = "tsv";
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
        if (source !== void 0) {
          return this._engine.executeDetectText(source, this._options);
        }
        if (this._rgbSource !== null) {
          return this._engine.executeDetectTextRgb(this._rgbSource.pixels, this._rgbSource.width, this._rgbSource.height, this._rgbSource.stride, this._options);
        }
        if (this._source !== null) {
          return this._engine.executeDetectText(this._source, this._options);
        }
        throw new Error("Image source or RGB buffer must be provided to detectText() or run()");
      }
    };
    exports.DetectTextBuilder = DetectTextBuilder;
    var WebOcrEngine = class {
      constructor() {
        this.initialized = false;
        this.currentConfig = {};
        this.loadedModels = {};
        this.pipeline = null;
        this.workerBridge = new workerBridge_js_1.OcrWorkerBridge();
      }
      /**
       * Initializes the Web OCR engine with RTen WebAssembly runtime and models.
       */
      async initialize(config = {}) {
        this.currentConfig = { ...config };
        const backend = config.backend || (config.webgpu ? "rusto-webgpu" : "rusto-nn");
        await (0, wasmLoader_js_1.initWasmRuntime)(config.wasmUrl, backend);
        if (config.models) {
          this.loadedModels = await (0, wasmLoader_js_1.loadModelAssets)(config.models);
        }
        if (this.loadedModels.detection && this.loadedModels.recognition && this.loadedModels.dictionary) {
          this.pipeline = new wasmLoader_js_1.RtenOcrPipeline(this.loadedModels.detection, this.loadedModels.recognition, this.loadedModels.dictionary, this.loadedModels.layout);
        }
        if (config.worker && typeof Worker !== "undefined") {
          try {
            await this.workerBridge.initialize(config);
          } catch (err) {
            console.warn("Worker initialization failed; falling back to main-thread RTen engine:", err);
          }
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
        return "0.4.1";
      }
      /**
       * Returns the active inference engine backend identifier ('rusto-nn' | 'rusto-rten' | 'rusto-webgpu').
       */
      backend() {
        return this.currentConfig.backend || (this.currentConfig.webgpu ? "rusto-webgpu" : "rusto-nn");
      }
      /**
       * Downloads or pre-fetches model asset URLs for a specific pipeline ahead of time.
       */
      async downloadModel(model = "ppocrv6-tiny", _lang, _cacheDir) {
        const ext = model.includes("fp16") ? "mnn" : "rten";
        const dict = model.startsWith("indra") ? "meta.json" : "dict.txt";
        return [
          `https://huggingface.co/byrizki/rusto-models/resolve/main/${model}/det.${ext}`,
          `https://huggingface.co/byrizki/rusto-models/resolve/main/${model}/rec.${ext}`,
          `https://huggingface.co/byrizki/rusto-models/resolve/main/${model}/${dict}`
        ];
      }
      detectText(source, options) {
        if (arguments.length === 0) {
          return new DetectTextBuilder(this);
        }
        if (arguments.length === 1 || options === void 0) {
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
          throw new Error("Rusto Web engine is not initialized. Call initialize() before calling detectText().");
        }
        const rawImage = await (0, imageUtils_js_1.extractImageData)(source);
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
          throw new Error("Rusto Web engine is not initialized. Call initialize() before calling detectText().");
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
          return options.output === "spatial" ? "" : [];
        }
        await new Promise((resolve) => {
          if (typeof setTimeout === "function") {
            setTimeout(resolve, 0);
          } else {
            resolve();
          }
        });
        const pixelBytes = pixels instanceof Uint8Array ? pixels : pixels instanceof Uint8ClampedArray ? new Uint8Array(pixels.buffer, pixels.byteOffset, pixels.byteLength) : new Uint8Array(pixels);
        const optionsJson = options ? JSON.stringify(options) : null;
        const jsonStr = this.pipeline.detectText(pixelBytes, width, height, channels, stride ?? null, optionsJson);
        try {
          const parsed = JSON.parse(jsonStr);
          return parsed;
        } catch {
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
    };
    exports.WebOcrEngine = WebOcrEngine;
  }
});

// node_modules/@rustors/web/dist/types/source.js
var require_source = __commonJS({
  "node_modules/@rustors/web/dist/types/source.js"(exports) {
    "use strict";
    Object.defineProperty(exports, "__esModule", { value: true });
  }
});

// node_modules/@rustors/web/dist/types/options.js
var require_options = __commonJS({
  "node_modules/@rustors/web/dist/types/options.js"(exports) {
    "use strict";
    Object.defineProperty(exports, "__esModule", { value: true });
  }
});

// node_modules/@rustors/web/dist/types/config.js
var require_config = __commonJS({
  "node_modules/@rustors/web/dist/types/config.js"(exports) {
    "use strict";
    Object.defineProperty(exports, "__esModule", { value: true });
  }
});

// node_modules/@rustors/web/dist/types/results.js
var require_results = __commonJS({
  "node_modules/@rustors/web/dist/types/results.js"(exports) {
    "use strict";
    Object.defineProperty(exports, "__esModule", { value: true });
  }
});

// node_modules/@rustors/web/dist/types/index.js
var require_types = __commonJS({
  "node_modules/@rustors/web/dist/types/index.js"(exports) {
    "use strict";
    var __createBinding = exports && exports.__createBinding || (Object.create ? function(o, m, k, k2) {
      if (k2 === void 0) k2 = k;
      var desc = Object.getOwnPropertyDescriptor(m, k);
      if (!desc || ("get" in desc ? !m.__esModule : desc.writable || desc.configurable)) {
        desc = { enumerable: true, get: function() {
          return m[k];
        } };
      }
      Object.defineProperty(o, k2, desc);
    } : function(o, m, k, k2) {
      if (k2 === void 0) k2 = k;
      o[k2] = m[k];
    });
    var __exportStar = exports && exports.__exportStar || function(m, exports2) {
      for (var p in m) if (p !== "default" && !Object.prototype.hasOwnProperty.call(exports2, p)) __createBinding(exports2, m, p);
    };
    Object.defineProperty(exports, "__esModule", { value: true });
    __exportStar(require_source(), exports);
    __exportStar(require_options(), exports);
    __exportStar(require_config(), exports);
    __exportStar(require_results(), exports);
  }
});

// node_modules/@rustors/web/dist/index.js
var require_index = __commonJS({
  "node_modules/@rustors/web/dist/index.js"(exports) {
    var __createBinding = exports && exports.__createBinding || (Object.create ? function(o, m, k, k2) {
      if (k2 === void 0) k2 = k;
      var desc = Object.getOwnPropertyDescriptor(m, k);
      if (!desc || ("get" in desc ? !m.__esModule : desc.writable || desc.configurable)) {
        desc = { enumerable: true, get: function() {
          return m[k];
        } };
      }
      Object.defineProperty(o, k2, desc);
    } : function(o, m, k, k2) {
      if (k2 === void 0) k2 = k;
      o[k2] = m[k];
    });
    var __exportStar = exports && exports.__exportStar || function(m, exports2) {
      for (var p in m) if (p !== "default" && !Object.prototype.hasOwnProperty.call(exports2, p)) __createBinding(exports2, m, p);
    };
    Object.defineProperty(exports, "__esModule", { value: true });
    exports.DetectTextBuilder = exports.WebOcrEngine = void 0;
    exports.initialize = initialize;
    exports.isReady = isReady4;
    exports.isInitialized = isInitialized;
    exports.version = version4;
    exports.engineBackend = engineBackend4;
    exports.downloadModel = downloadModel;
    exports.detectText = detectText;
    exports.detectTextRgb = detectTextRgb;
    exports.close = close;
    var webEngine_js_1 = require_webEngine();
    var defaultEngine = new webEngine_js_1.WebOcrEngine();
    function initialize(config) {
      return defaultEngine.initialize(config);
    }
    function isReady4() {
      return defaultEngine.isReady();
    }
    function isInitialized() {
      return isReady4();
    }
    function version4() {
      return defaultEngine.version();
    }
    function engineBackend4() {
      return defaultEngine.backend();
    }
    function downloadModel(model, lang, cacheDir) {
      return defaultEngine.downloadModel(model, lang, cacheDir);
    }
    function detectText(source, options) {
      if (arguments.length === 0) {
        return defaultEngine.detectText();
      }
      if (arguments.length === 1 || options === void 0) {
        return defaultEngine.detectText(source);
      }
      return defaultEngine.executeDetectText(source, options);
    }
    function detectTextRgb(pixels, width, height, stride, options) {
      return defaultEngine.detectTextRgb(pixels, width, height, stride, options);
    }
    function close() {
      defaultEngine.close();
    }
    var webEngine_js_2 = require_webEngine();
    Object.defineProperty(exports, "WebOcrEngine", { enumerable: true, get: function() {
      return webEngine_js_2.WebOcrEngine;
    } });
    Object.defineProperty(exports, "DetectTextBuilder", { enumerable: true, get: function() {
      return webEngine_js_2.DetectTextBuilder;
    } });
    __exportStar(require_types(), exports);
    __exportStar(require_imageUtils(), exports);
  }
});
export default require_index();
