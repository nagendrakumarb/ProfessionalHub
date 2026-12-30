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

export function parseOef(base64) {
    const id = ++nextId;
    return new Promise((resolve, reject) => {
        pending.set(id, { resolve, reject });
        try {
            getWorker().postMessage({ requestId: id, base64 });
        } catch (error) {
            pending.delete(id);
            reject(error);
        }
    });
}

export function terminate() {
    worker?.terminate();
    worker = undefined;
    for (const request of pending.values()) request.reject(new Error("OEF parsing was cancelled."));
    pending.clear();
}
