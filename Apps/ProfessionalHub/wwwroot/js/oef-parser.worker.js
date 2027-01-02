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

        // Pass the transferable bytes directly to .NET. The old base64 conversion
        // created a large intermediate string and then decoded it back into a byte[].
        const json = parseOef(bytes);
        self.postMessage({ requestId, json });
    } catch (error) {
        self.postMessage({ requestId, error: error?.message ?? String(error) });
    }
});
