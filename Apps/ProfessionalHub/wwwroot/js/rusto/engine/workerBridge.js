export class OcrWorkerBridge {
    worker = null;
    messageCounter = 0;
    pendingRequests = new Map();
    constructor(workerInstance) {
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
            if (type === 'ERROR') {
                pending.reject(new Error(error || 'Unknown Web Worker error occurred.'));
            }
            else {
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
        if (!this.worker && typeof Worker !== 'undefined') {
            try {
                if (config.workerUrl) {
                    const w = new Worker(config.workerUrl, { type: 'module' });
                    this.attachWorker(w);
                }
            }
            catch (e) {
                console.warn('Worker instantiation failed; will execute on main thread:', e);
                return;
            }
        }
        if (!this.worker)
            return;
        const id = ++this.messageCounter;
        return new Promise((resolve, reject) => {
            this.pendingRequests.set(id, { resolve, reject });
            this.worker.postMessage({ id, type: 'INIT', config });
        });
    }
    async detect(image, options) {
        if (!this.worker) {
            throw new Error('Worker is not running.');
        }
        const id = ++this.messageCounter;
        return new Promise((resolve, reject) => {
            this.pendingRequests.set(id, { resolve, reject });
            this.worker.postMessage({ id, type: 'DETECT', image, options });
        });
    }
    async detectRgb(pixels, width, height, stride, options) {
        if (!this.worker) {
            throw new Error('Worker is not running.');
        }
        const id = ++this.messageCounter;
        const rgb = { pixels, width, height, stride };
        return new Promise((resolve, reject) => {
            this.pendingRequests.set(id, { resolve, reject });
            this.worker.postMessage({ id, type: 'DETECT_RGB', rgb, options });
        });
    }
    terminate() {
        if (this.worker) {
            this.worker.terminate();
            this.worker = null;
        }
        for (const [, { reject }] of this.pendingRequests) {
            reject(new Error('Worker was terminated.'));
        }
        this.pendingRequests.clear();
    }
}
