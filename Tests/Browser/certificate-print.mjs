import assert from "node:assert/strict";
import { createServer } from "node:http";
import { readFile } from "node:fs/promises";
import { resolve } from "node:path";
import { chromium } from "playwright";

const storageScript = await readFile(
  resolve(process.cwd(), "src/Apps/WebApp/wwwroot/js/openexam-storage.js")
);
const server = createServer((request, response) => {
  if (request.url === "/openexam-storage.js") {
    response.writeHead(200, { "content-type": "text/javascript; charset=utf-8" });
    response.end(storageScript);
    return;
  }

  response.writeHead(200, { "content-type": "text/html; charset=utf-8" });
  response.end(`<!doctype html>
<html><head><meta charset="utf-8"></head><body>
<button id="print">Print certificate</button>
<script type="module">
  import { printCertificate } from "/openexam-storage.js";
  window.runCertificatePrint = () => printCertificate(window.certificate);
  document.querySelector("#print").addEventListener("click", () => window.runCertificatePrint());
</script>
</body></html>`);
});

await new Promise(resolveListen => server.listen(0, "127.0.0.1", resolveListen));
const address = server.address();
const baseUrl = `http://127.0.0.1:${address.port}/`;
const browser = await chromium.launch({ headless: true });
const context = await browser.newContext({ viewport: { width: 1280, height: 900 } });
await context.addInitScript(() => {
  window.print = () => { window.__certificatePrintCalled = true; };
});
await context.route("https://broken.test/**", route => route.abort());

const certificate = {
  candidateName: "Alexandra Candidate With A Deliberately Long Name For Layout Verification",
  examTitle: "Professional Certification Examination — Advanced Browser and Application Engineering",
  examVersion: 4,
  completedUtc: "2026-12-13T10:00:00Z",
  percent: 86.5,
  earnedMarks: 173,
  maximumMarks: 200,
  passMarkPercent: 70,
  certificateNumber: "PH-20261213-0123456789ABCDEF0123456789ABCDEF",
  examCode: "PH-ADV-420",
  attemptId: "attempt-0123456789ABCDEF0123456789ABCDEF",
  photoDataUrl: "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/Wk8AAAAASUVORK5CYII="
};

async function openCertificate(data) {
  const page = await context.newPage();
  await page.goto(baseUrl);
  await page.evaluate(value => { window.certificate = value; }, data);
  const popupPromise = page.waitForEvent("popup");
  await page.click("#print");
  const popup = await popupPromise;
  await popup.waitForLoadState("domcontentloaded");
  await popup.waitForSelector(".certificate");
  await popup.waitForFunction(() => window.__certificatePrintCalled === true, null, { timeout: 8000 });
  return { page, popup };
}

try {
  // Full candidate photo, long names, result fields and A4 landscape print output.
  const { page, popup } = await openCertificate(certificate);
  const photo = await popup.locator(".candidate img").evaluate(image => ({
    present: true,
    loaded: image.complete && image.naturalWidth > 0,
    width: image.naturalWidth
  }));
  assert.equal(photo.loaded, true, "Candidate photograph should load.");
  assert.equal(await popup.locator(".candidate-name").textContent(), certificate.candidateName);
  assert.equal(await popup.locator(".exam-title").textContent(), certificate.examTitle);
  assert.equal(await popup.locator(".metric-value").first().textContent(), "86.5%");
  assert.equal(await popup.locator(".metric-value").nth(1).textContent(), "173 / 200");
  assert.equal(await popup.locator(".metric-value").nth(2).textContent(), "70%");
  assert.equal(await popup.locator(".metric-value").nth(3).textContent(), certificate.certificateNumber);
  assert.match(await popup.locator(".disclaimer").textContent(), /not a third-party certification/i);

  await popup.emulateMedia({ media: "print" });
  const layout = await popup.evaluate(() => {
    const root = document.querySelector(".certificate").getBoundingClientRect();
    const selectors = [".brand", ".kicker", "h1", ".candidate", ".completion", ".exam-title",
      ".exam-meta", ".metrics", ".bottom", ".footer", ".disclaimer"];
    return selectors.map(selector => {
      const element = document.querySelector(selector);
      const rect = element.getBoundingClientRect();
      return { selector, left: rect.left, right: rect.right, top: rect.top, bottom: rect.bottom,
        rootLeft: root.left, rootRight: root.right, rootTop: root.top, rootBottom: root.bottom };
    });
  });
  for (const item of layout) {
    assert.ok(item.left >= item.rootLeft - 1, `${item.selector} clips past the left certificate edge.`);
    assert.ok(item.right <= item.rootRight + 1, `${item.selector} clips past the right certificate edge.`);
    assert.ok(item.top >= item.rootTop - 1, `${item.selector} clips past the top certificate edge.`);
    assert.ok(item.bottom <= item.rootBottom + 1, `${item.selector} clips past the bottom certificate edge.`);
  }

  const pdf = await popup.pdf({ format: "A4", landscape: true, printBackground: true, preferCSSPageSize: true });
  assert.ok(pdf.length > 5000, "A4 certificate PDF should contain rendered content.");
  assert.equal(pdf.subarray(0, 5).toString("ascii"), "%PDF-", "Browser should produce a valid PDF.");
  const pdfPageCount = (pdf.toString("latin1").match(/\/Type\s*\/Page\b/g) ?? []).length;
  assert.equal(pdfPageCount, 1, "Certificate must fit on one A4 landscape page.");
  console.log("PASS: candidate portrait, result values, long text, A4 landscape layout and one-page PDF.");

  await popup.close();
  await page.close();

  // A missing portrait must show initials without leaving a broken image.
  const noPhoto = { ...certificate, photoDataUrl: "" };
  const missing = await openCertificate(noPhoto);
  assert.equal(await missing.popup.locator(".candidate img").count(), 0);
  assert.equal(await missing.popup.locator(".candidate-photo-fallback").textContent(), "AC");
  await missing.popup.close();
  await missing.page.close();
  console.log("PASS: missing portrait falls back to candidate initials.");

  // A broken HTTPS portrait must also fall back to initials.
  const broken = await openCertificate({ ...certificate, photoDataUrl: "https://broken.test/missing.jpg" });
  await broken.popup.waitForFunction(() => {
    const fallback = document.querySelector(".candidate-photo-fallback");
    return fallback && !fallback.hidden;
  });
  assert.equal(await broken.popup.locator(".candidate-photo-fallback").textContent(), "AC");
  await broken.popup.close();
  await broken.page.close();
  console.log("PASS: broken portrait falls back to candidate initials.");

  // Candidate-supplied markup must remain text, not executable certificate HTML.
  const hostileName = '<img src=x onerror="window.__certificateXss=true">';
  const safe = await openCertificate({ ...certificate, photoDataUrl: "", candidateName: hostileName });
  assert.equal(await safe.popup.locator(".candidate-name").textContent(), hostileName);
  assert.equal(await safe.popup.locator(".candidate-name img").count(), 0);
  assert.equal(await safe.popup.evaluate(() => window.__certificateXss === true), false);
  await safe.popup.close();
  await safe.page.close();
  console.log("PASS: candidate text is HTML-escaped.");
} finally {
  await context.close();
  await browser.close();
  await new Promise(resolveClose => server.close(resolveClose));
}
