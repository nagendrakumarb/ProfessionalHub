let worker;
let nextId = 0;
const pending = new Map();
const PARSE_TIMEOUT_MS = 90000;

function rejectAll(error) {
    for (const request of pending.values()) {
        clearTimeout(request.timer);
        request.reject(error);
    }
    pending.clear();
}

function resetWorker(error) {
    worker?.terminate();
    worker = undefined;
    rejectAll(error);
}

function getWorker() {
    if (worker) return worker;
    const instance = new Worker(new URL("./oef-parser.worker.js", import.meta.url), { type: "module" });
    worker = instance;
    instance.addEventListener("message", event => {
        const message = event.data ?? {};
        const request = pending.get(message.requestId);
        if (!request) return;
        pending.delete(message.requestId);
        clearTimeout(request.timer);
        if (message.error) request.reject(new Error(message.error));
        else if (message.ready === true) request.resolve(true);
        else if (typeof message.json !== "string" || !message.json)
            request.reject(new Error("The OEF worker returned an empty parsing result."));
        else request.resolve(message.json);
    });
    const fail = event => {
        const reason = event?.message || "The OEF parsing worker failed to initialize or crashed.";
        if (event?.preventDefault) event.preventDefault();
        if (worker === instance) resetWorker(new Error(reason));
    };
    instance.addEventListener("error", fail);
    instance.addEventListener("messageerror", () => {
        if (worker === instance) resetWorker(new Error("The OEF parsing worker returned an unreadable message."));
    });
    return instance;
}

export function warmup() {
    const id = ++nextId;
    return new Promise((resolve, reject) => {
        const timer = setTimeout(() => {
            if (!pending.has(id)) return;
            pending.delete(id);
            reject(new Error("OEF parser warm-up timed out."));
        }, PARSE_TIMEOUT_MS);
        pending.set(id, { resolve, reject, timer });
        try {
            getWorker().postMessage({ requestId: id, warmup: true });
        } catch (error) {
            clearTimeout(timer);
            pending.delete(id);
            reject(error);
        }
    });
}

export function parseOef(sourceBytes) {
    const id = ++nextId;
    return new Promise((resolve, reject) => {
        const timer = setTimeout(() => {
            if (!pending.has(id)) return;
            if (worker) resetWorker(new Error("OEF parsing timed out after 90 seconds. The worker was stopped; retry the exam."));
            else {
                pending.delete(id);
                reject(new Error("OEF parsing timed out after 90 seconds."));
            }
        }, PARSE_TIMEOUT_MS);
        pending.set(id, { resolve, reject, timer });
        try {
            const bytes = sourceBytes instanceof Uint8Array ? sourceBytes : new Uint8Array(sourceBytes);
            if (!bytes.length) throw new Error("The downloaded OEF file is empty.");
            const transferable = bytes.slice();
            getWorker().postMessage({ requestId: id, bytes: transferable }, [transferable.buffer]);
        } catch (error) {
            const request = pending.get(id);
            if (request) clearTimeout(request.timer);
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
    resetWorker(new Error("OEF parsing was cancelled."));
}
