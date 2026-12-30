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
    const { requestId, base64 } = event.data ?? {};
    try {
        const parseOef = await getParser();
        const json = parseOef(base64);
        self.postMessage({ requestId, json });
    } catch (error) {
        self.postMessage({ requestId, error: error?.message ?? String(error) });
    }
});
