import assert from "node:assert/strict";
import { createServer } from "node:http";
import { readFile } from "node:fs/promises";
import { resolve } from "node:path";
import { chromium } from "playwright";

const appRoot = resolve(process.cwd(), "src/Apps/WebApp");
const schedulerRoute = await readFile(resolve(appRoot, "Pages/Scheduler.razor"), "utf8");
const navMenu = await readFile(resolve(appRoot, "Layout/NavMenu.razor"), "utf8");
assert.match(schedulerRoute, /NavigateTo\("\/task-center",\s*replace:\s*true\)/, "The legacy Scheduler URL should redirect to the single Task Center.");
assert.match(navMenu, /href="\/task-center"/, "Task Center should remain discoverable in navigation.");
assert.doesNotMatch(navMenu, /href="\/scheduler"/, "Navigation must not expose a duplicate Scheduler screen.");

const script = await readFile(resolve(process.cwd(), "src/Apps/WebApp/wwwroot/js/professionalhub.js"));
const server = createServer((request, response) => {
  if (request.url === "/professionalhub.js") {
    response.writeHead(200, { "content-type": "text/javascript; charset=utf-8" });
    response.end(script);
    return;
  }
  response.writeHead(200, { "content-type": "text/html; charset=utf-8" });
  response.end(`<!doctype html><html><head><meta charset="utf-8"></head><body>
    <script>
      const records = [
        { id: "done", status: "Completed", updatedUtc: new Date().toISOString() },
        { id: "failed", status: "Failed", updatedUtc: new Date().toISOString() },
        { id: "queued", status: "Queued", updatedUtc: new Date().toISOString() },
        { id: "pending", status: "Pending", updatedUtc: new Date().toISOString() },
        { id: "running-current", status: "Running", runtimeId: "CURRENT_RUNTIME", updatedUtc: new Date().toISOString() },
        { id: "running-old", status: "Running", runtimeId: "OLD_RUNTIME", updatedUtc: new Date().toISOString() }
      ];
      window.__records = records;
      window.professionalHub = {
        browserState: {
          async get(key) {
            if (key === "preferences") return { taskRetentionDays: 7, taskViewerPageSize: 20 };
            if (key === "tasks") return [];
            return {};
          },
          async set() {},
          async update(key, updater) { const current = await this.get(key); window.__preferences = updater(current); }
        },
        sessionFolder: {
          async readCanonicalCollectionPage(_file, offset, limit, cutoff) {
            window.__lastPageRequest = { offset, limit, cutoff };
            const eligible = cutoff ? records.filter(x => Date.parse(x.updatedUtc) >= Date.parse(cutoff) || ["Queued", "Pending", "Running"].includes(x.status)) : records.slice();
            return { items: eligible.slice(offset, offset + limit), total: eligible.length, hasMore: offset + limit < eligible.length };
          },
          async readCanonicalCollectionItem(_file, id) { return records.find(x => x.id === id) || null; },
          async writeCanonicalCollectionItem(_file, item) { const i = records.findIndex(x => x.id === item.id); if (i >= 0) records[i] = item; else records.unshift(item); },
          async deleteCanonicalCollectionItem(_file, id) { const i = records.findIndex(x => x.id === id); if (i >= 0) records.splice(i, 1); }
        }
      };
    </script>
    <script src="/professionalhub.js"></script>
  </body></html>`);
});

await new Promise(resolveListen => server.listen(0, "127.0.0.1", resolveListen));
const address = server.address();
const browser = await chromium.launch({ headless: true });
const page = await browser.newPage();

try {
  await page.goto(`http://127.0.0.1:${address.port}/`);
  const result = await page.evaluate(async () => {
    const tasks = window.professionalHub.tasks;
    const configuredPageSize = await tasks.pageSize();
    const firstPage = await tasks.listPage(0, 3);
    const staleRunning = await tasks.listPage(0, 20);
    tasks.runtimeId = "CURRENT_RUNTIME";
    const cleared = await tasks.clearHistory();
    return {
      configuredPageSize,
      requestedPage: window.__lastPageRequest,
      firstPageHasMore: firstPage.hasMore,
      firstPageCount: firstPage.items.length,
      staleRunningStatus: staleRunning.items.find(x => x.id === "running-old")?.status,
      cleared: cleared.deleted,
      remaining: window.__records.map(x => x.id).sort()
    };
  });

  assert.equal(result.configuredPageSize, 20, "Task Center should honor the saved initial page size.");
  assert.equal(result.firstPageCount, 3);
  assert.equal(result.firstPageHasMore, true, "Older task records should remain available through paging.");
  assert.equal(result.staleRunningStatus, "Interrupted", "Tasks from a closed browser runtime must be presented as interrupted.");
  assert.equal(result.cleared, 3, "Completed, failed and stale-running history should be cleared.");
  assert.deepEqual(result.remaining, ["pending", "queued", "running-current"].sort(), "Active tasks must be preserved when clearing history.");
  console.log("PASS: task page-size preference, paging, interrupted-task recovery and safe history clearing.");
} finally {
  await page.close();
  await browser.close();
  await new Promise(resolveClose => server.close(resolveClose));
}
