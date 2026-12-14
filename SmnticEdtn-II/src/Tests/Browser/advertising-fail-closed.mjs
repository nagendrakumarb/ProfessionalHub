import assert from "node:assert/strict";
import { createServer } from "node:http";
import { readFile, readdir } from "node:fs/promises";
import { join, resolve } from "node:path";
import { webcrypto } from "node:crypto";
import { chromium } from "playwright";

const appRoot = resolve(process.cwd(), "src/Apps/WebApp");
const appShell = await readFile(resolve(appRoot, "wwwroot/index.html"), "utf8");
assert.doesNotMatch(appShell, /advertising-loader\.js/i, "The Blazor application shell must not load the AdSense adapter.");
async function collectRazorFiles(directory) {
  const files = [];
  for (const entry of await readdir(directory, { withFileTypes: true })) {
    const fullPath = join(directory, entry.name);
    if (entry.isDirectory()) files.push(...await collectRazorFiles(fullPath));
    else if (entry.isFile() && entry.name.endsWith(".razor")) files.push(fullPath);
  }
  return files;
}
const razorFiles = await collectRazorFiles(resolve(appRoot, "Pages"));
for (const file of razorFiles) {
  const source = await readFile(file, "utf8");
  assert.doesNotMatch(source, /data-ph-ad-slot/i, `${file} must not expose an AdSense placement in the interactive application.`);
}

const loader = await readFile(resolve(process.cwd(), "src/Dependencies/ProfessionalHub/ProfessionalHub.Advertising/wwwroot/js/advertising-loader.js"), "utf8");
const { publicKey, privateKey } = await webcrypto.subtle.generateKey({
  name: "RSA-PSS", modulusLength: 2048, publicExponent: new Uint8Array([1, 0, 1]), hash: "SHA-256"
}, true, ["sign", "verify"]);
const publicDer = Buffer.from(await webcrypto.subtle.exportKey("spki", publicKey));
const publicPem = `-----BEGIN PUBLIC KEY-----\n${publicDer.toString("base64").match(/.{1,64}/g).join("\n")}\n-----END PUBLIC KEY-----`;

async function signedEnvelope(payload) {
  const bytes = new TextEncoder().encode(JSON.stringify(payload));
  const signature = await webcrypto.subtle.sign({ name: "RSA-PSS", saltLength: 32 }, privateKey, bytes);
  return { format: "OpenExamSuite.SignedConfiguration", version: 1, algorithm: "RSA-PSS-SHA256",
    payload: Buffer.from(bytes).toString("base64"), signature: Buffer.from(signature).toString("base64") };
}

const disabledConfig = { enabled: false, provider: "GoogleAdSense", siteApproved: false, verificationMode: true,
  publisherId: "ca-pub-1234567890123456", ads: { dashboard: "123", learning: "", practice: "" } };
const validEnvelope = await signedEnvelope(disabledConfig);
const tamperedEnvelope = { ...validEnvelope, signature: Buffer.from("tampered-signature").toString("base64") };

const server = createServer((request, response) => {
  if (request.url === "/advertising-loader.js") { response.writeHead(200, { "content-type": "text/javascript" }); response.end(loader); return; }
  response.writeHead(200, { "content-type": "text/html; charset=utf-8" });
  response.end(`<!doctype html><html><head><meta charset="utf-8"></head><body>
    <div id="dashboard-slot" data-ph-ad-slot="dashboard"></div>
    <script src="/advertising-loader.js"></script>
  </body></html>`);
});
await new Promise(resolveListen => server.listen(0, "127.0.0.1", resolveListen));
const address = server.address();
const browser = await chromium.launch({ headless: true });

async function openWith(envelope, status = 200) {
  const context = await browser.newContext();
  await context.addInitScript(({ envelope, status, publicPem }) => {
    window.__adEnvelope = envelope;
    window.__adStatus = status;
    window.__adPublicPem = publicPem;
    const nativeFetch = window.fetch.bind(window);
    window.fetch = async (input, init) => {
      const url = String(input);
      if (url.includes("advertising-config.signed.json"))
        return new Response(status === 200 ? JSON.stringify(window.__adEnvelope) : "", { status, headers: { "content-type": "application/json" } });
      if (url.includes("owner-public-key.pem"))
        return new Response(window.__adPublicPem, { status: 200 });
      return nativeFetch(input, init);
    };
  }, { envelope, status, publicPem });
  const page = await context.newPage();
  await page.goto(`http://127.0.0.1:${address.port}/`);
  await page.waitForFunction(() => window.professionalHubAdvertising && window.professionalHubAdvertising.status());
  const result = await page.evaluate(() => window.professionalHubAdvertising.status());
  return { context, page, result };
}

try {
  const disabled = await openWith(validEnvelope);
  assert.equal(disabled.result.verified, true, "The valid owner signature should verify.");
  assert.equal(disabled.result.enabled, false, "Verification-only configuration must never enable ad placements.");
  assert.equal(disabled.result.verificationMode, true);
  assert.equal(await disabled.page.locator("#dashboard-slot ins").count(), 0);
  assert.equal(await disabled.page.locator("#dashboard-slot").isHidden(), true);
  assert.equal(await disabled.page.locator("script[data-ph-advertising-provider]").count(), 0, "Disabled configuration must not load the Google script.");
  assert.equal(await disabled.page.locator("meta[name=google-adsense-account]").getAttribute("content"), "ca-pub-1234567890123456", "Verification mode may publish the ownership meta tag without loading ads.");
  await disabled.context.close();
  console.log("PASS: signed verification-only configuration publishes ownership metadata without loading ad placements.");

  const tampered = await openWith(tamperedEnvelope);
  assert.equal(tampered.result.verified, false, "A modified signature must fail verification.");
  assert.equal(tampered.result.enabled, false, "Invalid signatures must fail closed.");
  assert.equal(await tampered.page.locator("#dashboard-slot ins").count(), 0);
  assert.equal(await tampered.page.locator("script[data-ph-advertising-provider]").count(), 0);
  await tampered.context.close();
  console.log("PASS: tampered advertising configuration is rejected and no provider script is loaded.");

  const missing = await openWith(null, 404);
  assert.equal(missing.result.verified, false, "Missing signed configuration must remain disabled.");
  assert.equal(missing.result.enabled, false);
  assert.equal(await missing.page.locator("script[data-ph-advertising-provider]").count(), 0);
  await missing.context.close();
  console.log("PASS: absent signed configuration leaves advertising unplugged.");
} finally {
  await browser.close();
  await new Promise(resolveClose => server.close(resolveClose));
}
