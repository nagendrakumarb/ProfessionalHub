import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import test from "node:test";
import vm from "node:vm";

const scriptUrl = new URL("../../Apps/WebApp/wwwroot/js/session-folder.js", import.meta.url);

async function createSessionFolder() {
    class FakeBroadcastChannel {
        onmessage = null;
        posted = [];
        constructor(name) { this.name = name; }
        postMessage(message) { this.posted.push(message); }
    }
    const context = vm.createContext({
        window: { professionalHub: {} },
        BroadcastChannel: FakeBroadcastChannel,
        crypto: { randomUUID: () => "reminder-subscription" }
    });
    vm.runInContext(await readFile(scriptUrl, "utf8"), context, { filename: "session-folder.js" });
    return context.window.professionalHub.sessionFolder;
}

test("canonical reminder writes refresh subscribed Reminders screens in this tab", async () => {
    const session = await createSessionFolder();
    const calls = [];
    const listener = { invokeMethodAsync: async (method, path) => calls.push([method, path]) };
    const subscriptionId = session.subscribeCanonicalChanges(listener);

    session.invalidateCanonicalMetadata("Reminders/Sticky/new-reminder.yaml");
    await Promise.resolve();

    assert.deepEqual(calls, [["OnCanonicalChanged", "Reminders/Sticky/new-reminder.yaml"]]);
    assert.equal(session.unsubscribeCanonicalChanges(subscriptionId), true);
    session.invalidateCanonicalMetadata("Reminders/Sticky/another.yaml");
    await Promise.resolve();
    assert.equal(calls.length, 1);
});

test("canonical changes from another tab reach the same refresh subscriber", async () => {
    const session = await createSessionFolder();
    const calls = [];
    session.subscribeCanonicalChanges({ invokeMethodAsync: async (method, path) => calls.push([method, path]) });

    session.canonicalChangeChannel.onmessage({ data: { relativePath: "Reminders/Sticky/remote.yaml" } });
    await Promise.resolve();

    assert.deepEqual(calls, [["OnCanonicalChanged", "Reminders/Sticky/remote.yaml"]]);
});