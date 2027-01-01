import assert from "node:assert/strict";
import { createServer } from "node:http";
import { readFile } from "node:fs/promises";
import { resolve } from "node:path";
import { chromium } from "playwright";

const script = await readFile(resolve(process.cwd(), "src/Apps/WebApp/wwwroot/js/professionalhub.js"), "utf8");
const server = createServer((request, response) => {
  if (request.url === "/professionalhub.js") { response.writeHead(200, { "content-type": "text/javascript" }); response.end(script); return; }
  response.writeHead(200, { "content-type": "text/html; charset=utf-8" });
  response.end("<!doctype html><html><head></head><body><script src=\"/professionalhub.js\"></script></body></html>");
});
await new Promise(resolveListen => server.listen(0, "127.0.0.1", resolveListen));
const address = server.address();
const browser = await chromium.launch({ headless: true });
const page = await browser.newPage();

try {
  await page.addInitScript(() => {
    window.Worker = class { constructor() { throw new Error("Worker is unavailable in this browser profile."); } };
    window.Notification = class { static permission = "denied"; };
  });
  await page.goto(`http://127.0.0.1:${address.port}/`);
  const result = await page.evaluate(async () => {
    const now = new Date();
    const scheduledAtLocal = new Date(now.getFullYear(), now.getMonth(), now.getDate(), now.getHours(), now.getMinutes()).toISOString();
    const toasts = [];
    window.__reminderToasts = toasts;
    window.professionalHub.browserState = { async get() { return {}; } };
    window.professionalHub.toast.show = (message, type) => toasts.push({ message, type });
    const notes = [
      { id: "once-now", title: "One-time reminder", body: "Run the scheduled task", isScheduled: true, repeatMode: "once", scheduledAtLocal },
      { id: "recurring-now", title: "Recurring reminder", body: "Daily check", isScheduled: true, repeatMode: "daily", cron: "* * * * *" },
      { id: "outside-window", title: "Expired reminder", isScheduled: true, repeatMode: "daily", cron: "* * * * *", startDate: "9999-01-01", noExpiry: false }
    ];
    await window.professionalHub.reminders.configure(notes);
    const afterFirstConfigure = toasts.map(x => x.message);
    await window.professionalHub.reminders.configure(notes);
    const afterSecondConfigure = toasts.map(x => x.message);
    return { afterFirstConfigure, afterSecondConfigure, workerFallbackActive: !!window.professionalHub.reminders._timer };
  });

  assert.equal(result.workerFallbackActive, true, "The main-thread fallback should activate when Worker creation fails.");
  assert.equal(result.afterFirstConfigure.length, 2, "Both the due one-time reminder and recurring reminder should fire.");
  assert.ok(result.afterFirstConfigure.some(x => x.startsWith("One-time reminder:")), "One-time reminders must not be silently skipped in fallback mode.");
  assert.ok(result.afterFirstConfigure.some(x => x.startsWith("Recurring reminder:")));
  assert.ok(result.afterFirstConfigure.every(x => !x.startsWith("Expired reminder:")), "Reminders outside their date window must remain inactive.");
  assert.deepEqual(result.afterSecondConfigure, result.afterFirstConfigure, "A one-time reminder must not fire again after scheduler reconfiguration in the same page session.");
  console.log("PASS: worker-unavailable fallback fires one-time and recurring reminders once, while respecting date windows.");
} finally {
  await page.close();
  await browser.close();
  await new Promise(resolveClose => server.close(resolveClose));
}
