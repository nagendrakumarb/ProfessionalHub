import assert from "node:assert/strict";
import { createServer } from "node:http";
import { readFile, readdir } from "node:fs/promises";
import { join, resolve } from "node:path";
import { chromium } from "playwright";

const appRoot = resolve(process.cwd(), "src/Apps/WebApp");
const appShell = await readFile(resolve(appRoot, "wwwroot/index.html"), "utf8");
assert.doesNotMatch(appShell, /advertising-loader\\.js/i, "The Blazor application shell must not load the AdSense adapter.");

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
  assert.doesNotMatch(source, /data-ph-ad-slot/i, file + " must not expose an AdSense placement in the interactive application.");
}

const loader = await readFile(resolve(process.cwd(), "src/Dependencies/ProfessionalHub/ProfessionalHub.Advertising/wwwroot/js/advertising-loader.js"), "utf8");
const disabledConfig = {
  enabled: false,
  provider: "GoogleAdSense",
  siteApproved: false,
  verificationMode: true,
  publisherId: "ca-pub-1234567890123456",
  ads: { dashboard: "123", learning: "", practice: "" }
};
let publishedConfig = disabledConfig;
let configStatus = 200;

const server = createServer((request, response) => {
  if (request.url === "/advertising-loader.js") {
    response.writeHead(200, { "content-type": "text/javascript" });
    response.end(loader);
    return;
  }
  if (request.url === "/_content/ProfessionalHub.Advertising/advertising-config.json") {
    response.writeHead(configStatus, { "content-type": "application/json" });
    response.end(configStatus === 200 ? JSON.stringify(publishedConfig) : "");
    return;
  }
  response.writeHead(200, { "content-type": "text/html; charset=utf-8" });
  response.end('<!doctype html><html><head><meta charset="utf-8"></head><body>' +
    '<div id="dashboard-slot" data-ph-ad-slot="dashboard"></div>' +
    '<script src="/advertising-loader.js"></script></body></html>');
});
await new Promise(resolveListen => server.listen(0, "127.0.0.1", resolveListen));
const address = server.address();
const browser = await chromium.launch({ headless: true });

async function openWith(config, status = 200) {
  publishedConfig = config;
  configStatus = status;
  const context = await browser.newContext();
  const page = await context.newPage();
  await page.goto("http://127.0.0.1:" + address.port + "/");
  await page.waitForFunction(() => window.professionalHubAdvertising && window.professionalHubAdvertising.status());
  const result = await page.evaluate(() => window.professionalHubAdvertising.status());
  return { context, page, result };
}

try {
  const verificationOnly = await openWith(disabledConfig);
  assert.equal(verificationOnly.result.valid, true, "A valid published configuration should load.");
  assert.equal(verificationOnly.result.enabled, false, "Verification-only configuration must never enable ad placements.");
  assert.equal(verificationOnly.result.verificationMode, true);
  assert.equal(await verificationOnly.page.locator("#dashboard-slot ins").count(), 0);
  assert.equal(await verificationOnly.page.locator("#dashboard-slot").isHidden(), true);
  assert.equal(await verificationOnly.page.locator("script[data-ph-advertising-provider]").count(), 0, "Disabled configuration must not load the Google script.");
  assert.equal(await verificationOnly.page.locator("meta[name=google-adsense-account]").getAttribute("content"), "ca-pub-1234567890123456");
  await verificationOnly.context.close();
  console.log("PASS: verification-only settings publish ownership metadata without loading ad placements.");

  const invalid = await openWith({ ...disabledConfig, provider: "UnknownProvider" });
  assert.equal(invalid.result.valid, false, "Invalid settings must be rejected.");
  assert.equal(invalid.result.enabled, false, "Invalid settings must fail closed.");
  assert.equal(await invalid.page.locator("#dashboard-slot ins").count(), 0);
  assert.equal(await invalid.page.locator("script[data-ph-advertising-provider]").count(), 0);
  await invalid.context.close();
  console.log("PASS: invalid advertising settings are rejected and no provider script is loaded.");

  const missing = await openWith(null, 404);
  assert.equal(missing.result.valid, false, "Missing settings must remain disabled.");
  assert.equal(missing.result.enabled, false);
  assert.equal(await missing.page.locator("script[data-ph-advertising-provider]").count(), 0);
  await missing.context.close();
  console.log("PASS: absent advertising settings leave advertising unplugged.");
} finally {
  await browser.close();
  await new Promise(resolveClose => server.close(resolveClose));
}
