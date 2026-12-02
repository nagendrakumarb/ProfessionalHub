import { WebOcrEngine } from '../engine/webEngine.js';
let engine = null;
self.onmessage = async (event) => {
    const { id, type, config, image, rgb, options } = event.data;
    try {
        if (type === 'INIT') {
            engine = new WebOcrEngine();
            // In worker thread, run without nested worker
            await engine.initialize({ ...config, worker: false });
            const response = { id, type: 'INIT_SUCCESS' };
            self.postMessage(response);
        }
        else if (type === 'DETECT') {
            if (!engine || !engine.isInitialized()) {
                throw new Error('Worker OCR engine has not been initialized.');
            }
            if (!image) {
                throw new Error('Missing image data payload for text detection.');
            }
            // The main thread sends ImageData pixels (RGBA), not an encoded PNG/JPEG.
            // Do not pass these raw pixels through detectText({ bytes }), because that
            // API treats `bytes` as an encoded image and attempts createImageBitmap().
            // Convert RGBA to packed RGB and use the engine's raw-pixel API instead.
            const source = image.data instanceof Uint8Array
                ? image.data
                : new Uint8Array(image.data.buffer, image.data.byteOffset, image.data.byteLength);
            const expectedRgbaLength = image.width * image.height * 4;
            if (source.byteLength < expectedRgbaLength) {
                throw new Error(`Invalid RGBA image buffer: expected ${expectedRgbaLength} bytes, received ${source.byteLength}.`);
            }
            const rgbPixels = new Uint8Array(image.width * image.height * 3);
            for (let src = 0, dst = 0; dst < rgbPixels.length; src += 4, dst += 3) {
                rgbPixels[dst] = source[src];
                rgbPixels[dst + 1] = source[src + 1];
                rgbPixels[dst + 2] = source[src + 2];
            }
            const results = await engine.detectTextRgb(rgbPixels, image.width, image.height, image.width * 3, options);
            const response = { id, type: 'DETECT_SUCCESS', results };
            self.postMessage(response);
        }
        else if (type === 'DETECT_RGB') {
            if (!engine || !engine.isInitialized()) {
                throw new Error('Worker OCR engine has not been initialized.');
            }
            if (!rgb) {
                throw new Error('Missing RGB pixel buffer payload for text detection.');
            }
            const results = await engine.detectTextRgb(rgb.pixels, rgb.width, rgb.height, rgb.stride, options);
            const response = { id, type: 'DETECT_SUCCESS', results };
            self.postMessage(response);
        }
        else if (type === 'TERMINATE') {
            if (engine) {
                engine.close();
                engine = null;
            }
        }
    }
    catch (err) {
        const errorMsg = err instanceof Error ? err.message : String(err);
        const response = {
            id,
            type: 'ERROR',
            error: errorMsg,
        };
        self.postMessage(response);
    }
};
