let worker;
let nextId = 0;
const pending = new Map();

function getWorker() {
    if (worker) return worker;
    worker = new Worker(new URL("./oef-parser.worker.js", import.meta.url), { type: "module" });
    worker.addEventListener("message", event => {
        const message = event.data ?? {};
        const request = pending.get(message.requestId);
        if (!request) return;
        pending.delete(message.requestId);
        if (message.error) request.reject(new Error(message.error));
        else request.resolve(message.json);
    });
    worker.addEventListener("error", event => {
        const error = new Error(event.message || "The OEF parsing worker failed.");
        for (const request of pending.values()) request.reject(error);
        pending.clear();
        worker?.terminate();
        worker = undefined;
    });
    return worker;
}

export function parseOef(sourceBytes) {
    const id = ++nextId;
    return new Promise((resolve, reject) => {
        pending.set(id, { resolve, reject });
        try {
            const bytes = sourceBytes instanceof Uint8Array ? sourceBytes : new Uint8Array(sourceBytes);
            const transferable = bytes.slice();
            getWorker().postMessage({ requestId: id, bytes: transferable }, [transferable.buffer]);
        } catch (error) {
            pending.delete(id);
            reject(error);
        }
    });
}

export async function sha256Hex(sourceBytes) {
    const bytes = sourceBytes instanceof Uint8Array ? sourceBytes : new Uint8Array(sourceBytes);
    const digest = await crypto.subtle.digest("SHA-256", bytes);
    return Array.from(new Uint8Array(digest), value => value.toString(16).padStart(2, "0")).join("").toUpperCase();
}

export function terminate() {
    worker?.terminate();
    worker = undefined;
    for (const request of pending.values()) request.reject(new Error("OEF parsing was cancelled."));
    pending.clear();
}
