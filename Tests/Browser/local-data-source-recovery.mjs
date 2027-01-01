import assert from "node:assert/strict";
import { createServer } from "node:http";
import { readFile } from "node:fs/promises";
import { resolve } from "node:path";
import { chromium } from "playwright";

const sessionFolderScript = await readFile(
  resolve(process.cwd(), "src/Apps/WebApp/wwwroot/js/session-folder.js")
);
const server = createServer((request, response) => {
  if (request.url === "/session-folder.js") {
    response.writeHead(200, { "content-type": "text/javascript; charset=utf-8" });
    response.end(sessionFolderScript);
    return;
  }
  response.writeHead(200, { "content-type": "text/html; charset=utf-8" });
  response.end(`<!doctype html><html><head><meta charset="utf-8"></head><body>
<script src="/session-folder.js"></script></body></html>`);
});
await new Promise(resolveListen => server.listen(0, "127.0.0.1", resolveListen));
const address = server.address();
const browser = await chromium.launch({ headless: true });
const page = await browser.newPage();

try {
  await page.goto(`http://127.0.0.1:${address.port}/`);
  const result = await page.evaluate(async () => {
    const store = window.professionalHub.sessionFolder;
    const calls = { query: [], request: 0, picker: 0 };
    let permission = "prompt";
    let requestedPermission = "granted";
    const savedHandle = {
      name: "CandidateExamFolder",
      async queryPermission(options) { calls.query.push(options.mode); return permission; },
      async requestPermission(options) { calls.request++; calls.requestMode = options.mode; permission = requestedPermission; return permission; },
      async entries() { return { async next() { return { done: true }; } }; }
    };

    // Simulate the browser's persisted FileSystemDirectoryHandle record after a
    // page refresh. The application must reuse this exact handle.
    store.handleRecord = async (_accountId, mode) => mode === "readonly"
      ? { accountId: "candidate-subject-hash", provider: "local", localHandle: savedHandle, handle: savedHandle }
      : null;
    store.probeReadAccess = async handle => handle === savedHandle;
    window.showDirectoryPicker = async () => { calls.picker++; throw new Error("Unexpected folder picker"); };
    window.professionalHub.browserState = { resetCache() {} };

    const restored = await store.activate("candidate-subject-hash");
    const restoredState = {
      mapped: restored.mapped,
      provider: restored.provider,
      folderName: restored.folderName,
      permissionGranted: restored.permissionGranted,
      pickerCalls: calls.picker
    };

    // A restored read-only handle remains usable for reads without prompting.
    const readPermission = await store.hasPermission(false);
    const readCalls = { requests: calls.request };

    // A user-initiated write requests read/write access on the same handle.
    const writePermission = await store.hasPermission(true);
    const grantedState = {
      writePermission,
      permissionGranted: store.permissionGranted,
      requestCount: calls.request,
      requestMode: calls.requestMode,
      pickerCalls: calls.picker
    };

    // If the user declines, the saved mapping remains available for a later retry.
    permission = "prompt";
    requestedPermission = "denied";
    store.permissionGranted = false;
    const deniedWrite = await store.hasPermission(true);
    const deniedState = {
      deniedWrite,
      mapped: (await store.status()).mapped,
      provider: (await store.status()).provider,
      pickerCalls: calls.picker
    };

    return { restoredState, readPermission, readCalls, grantedState, deniedState, calls };
  });

  assert.deepEqual(result.restoredState, {
    mapped: true,
    provider: "local",
    folderName: "CandidateExamFolder",
    permissionGranted: false,
    pickerCalls: 0
  });
  assert.equal(result.readPermission, true, "Read access should not trigger a write-permission prompt.");
  assert.deepEqual(result.readCalls, { requests: 0 });
  assert.equal(result.grantedState.writePermission, true);
  assert.equal(result.grantedState.permissionGranted, true);
  assert.equal(result.grantedState.requestCount, 1);
  assert.equal(result.grantedState.requestMode, "readwrite");
  assert.equal(result.grantedState.pickerCalls, 0, "Permission recovery must not select a different folder.");
  assert.equal(result.deniedState.deniedWrite, false);
  assert.equal(result.deniedState.mapped, true, "Declining permission must not delete the saved folder mapping.");
  assert.equal(result.deniedState.provider, "local");
  assert.equal(result.deniedState.pickerCalls, 0);
  console.log("PASS: local Data Source handle restores after refresh; read access does not prompt; write permission can be restored without opening another folder picker; declining permission preserves the mapping.");
} finally {
  await page.close();
  await browser.close();
  await new Promise(resolveClose => server.close(resolveClose));
}
