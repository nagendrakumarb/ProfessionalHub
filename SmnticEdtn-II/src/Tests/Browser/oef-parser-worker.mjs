import assert from "node:assert/strict";
import { createServer } from "node:http";
import { readFile, stat } from "node:fs/promises";
import { extname, resolve, sep } from "node:path";
import { chromium } from "playwright";

const publishRoot = resolve(process.cwd(), "publish-output/wwwroot");
await stat(resolve(publishRoot, "_framework/dotnet.js"));
await stat(resolve(publishRoot, "js/oef-parser.worker.js"));
await stat(resolve(publishRoot, "exams/Dp-420.oef"));

const contentTypes = {
  ".html": "text/html; charset=utf-8",
  ".js": "text/javascript; charset=utf-8",
  ".json": "application/json; charset=utf-8",
  ".wasm": "application/wasm",
  ".dll": "application/octet-stream",
  ".dat": "application/octet-stream",
  ".blat": "application/octet-stream",
  ".pdb": "application/octet-stream"
};

const server = createServer(async (request, response) => {
  try {
    const pathname = decodeURIComponent(new URL(request.url, "http://localhost").pathname);
    if (pathname === "/__oef_worker_test") {
      response.writeHead(200, { "content-type": "text/html; charset=utf-8" });
      response.end("<!doctype html><html><head><meta charset='utf-8'></head><body><main>OEF worker acceptance test</main></body></html>");
      return;
    }

    const target = resolve(publishRoot, `.${pathname === "/" ? "/index.html" : pathname}`);
    if (target !== publishRoot && !target.startsWith(publishRoot + sep)) {
      response.writeHead(403).end();
      return;
    }

    const payload = await readFile(target);
    response.writeHead(200, {
      "content-type": contentTypes[extname(target).toLowerCase()] ?? "application/octet-stream",
      "cache-control": "no-store"
    });
    response.end(payload);
  } catch {
    response.writeHead(404).end("Not found");
  }
});

await new Promise(resolveListen => server.listen(0, "127.0.0.1", resolveListen));
const address = server.address();
const browser = await chromium.launch({ headless: true });
const page = await browser.newPage();

try {
  await page.goto(`http://127.0.0.1:${address.port}/__oef_worker_test`);
  const result = await page.evaluate(async () => {
    const source = await fetch("/exams/Dp-420.oef");
    if (!source.ok) throw new Error(`Could not fetch OEF fixture: HTTP ${source.status}`);
    const bytes = new Uint8Array(await source.arrayBuffer());
    let binary = "";
    for (let offset = 0; offset < bytes.length; offset += 0x8000) {
      binary += String.fromCharCode(...bytes.subarray(offset, offset + 0x8000));
    }
    const base64 = btoa(binary);

    let heartbeat = 0;
    const heartbeatTimer = setInterval(() => heartbeat++, 10);
    const worker = new Worker("/js/oef-parser.worker.js", { type: "module" });

    try {
      const parsed = await new Promise((resolve, reject) => {
        const timeout = setTimeout(() => reject(new Error("OEF worker did not respond within 90 seconds.")), 90000);
        worker.addEventListener("message", event => {
          clearTimeout(timeout);
          if (event.data?.error) reject(new Error(event.data.error));
          else resolve(event.data?.json);
        }, { once: true });
        worker.addEventListener("error", event => {
          clearTimeout(timeout);
          reject(new Error(event.message || "OEF worker failed to start."));
        }, { once: true });
        worker.postMessage({ requestId: 1, base64 });
      });

      return { json: parsed, heartbeat, bytes: bytes.length };
    } finally {
      clearInterval(heartbeatTimer);
      worker.terminate();
    }
  });

  assert.ok(result.json, "The worker should return serialized exam data.");
  const exam = JSON.parse(result.json);
  assert.ok(exam.Properties?.Title, "The worker should parse the OEF exam properties.");
  assert.ok(Array.isArray(exam.Sections) && exam.Sections.length > 0, "The worker should return exam sections.");
  assert.ok(result.heartbeat > 0, "The browser main thread must continue processing heartbeat ticks while OEF parsing runs in the worker.");
  console.log(`PASS: worker parsed Dp-420.oef (${result.bytes} bytes, ${exam.Sections.length} sections); main-thread heartbeat remained responsive (${result.heartbeat} ticks).`);
} finally {
  await page.close();
  await browser.close();
  await new Promise(resolveClose => server.close(resolveClose));
}
