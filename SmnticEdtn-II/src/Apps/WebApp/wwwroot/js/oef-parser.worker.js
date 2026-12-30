import { dotnet } from "../_framework/dotnet.js";

let exportsPromise;

async function getParser() {
    if (!exportsPromise) {
        exportsPromise = (async () => {
            const { getAssemblyExports, getConfig } = await dotnet.create();
            const config = getConfig();
            const assemblyExports = await getAssemblyExports(config.mainAssemblyName);
            if (!assemblyExports.OefParserWorker?.ParseOef) {
                throw new Error("The OEF parser worker method was not found in the application assembly.");
            }
            return assemblyExports.OefParserWorker.ParseOef;
        })();
    }
    return exportsPromise;
}

function toBase64(sourceBytes) {
    const bytes = sourceBytes instanceof Uint8Array ? sourceBytes : new Uint8Array(sourceBytes);
    let binary = "";
    const chunkSize = 0x8000;
    for (let offset = 0; offset < bytes.length; offset += chunkSize) {
        binary += String.fromCharCode(...bytes.subarray(offset, Math.min(offset + chunkSize, bytes.length)));
    }
    return btoa(binary);
}

self.addEventListener("message", async event => {
    const { requestId, bytes, warmup } = event.data ?? {};
    try {
        const parseOef = await getParser();
        if (warmup) {
            self.postMessage({ requestId, ready: true });
            return;
        }
        if (!(bytes instanceof Uint8Array) || bytes.length === 0)
            throw new Error("The downloaded OEF file is empty or invalid.");
        const json = parseOef(toBase64(bytes));
        self.postMessage({ requestId, json });
    } catch (error) {
        self.postMessage({ requestId, error: error?.message ?? String(error) });
    }
});
