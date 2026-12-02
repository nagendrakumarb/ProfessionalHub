// Personal configuration is represented as YAML files under Configuration in the selected provider.
// JSON strings are used only as the interop payload from Blazor; the storage layer writes YAML.
window.professionalHub = window.professionalHub || {};
window.professionalHub.secureStore = {
    fileFor(name) {
        const normalized = String(name || "").toLowerCase().replace(/[^a-z0-9-]/g, "-");
        return ({ "job-providers":"provider-configuration.yaml", "publishing":"publishing-configuration.yaml" })[normalized] || `${normalized}.yaml`;
    },
    async read(name) { return window.professionalHub.sessionFolder.readYaml(this.fileFor(name)); },
    async write(name, text) { await window.professionalHub.sessionFolder.writeYaml(this.fileFor(name), text); return true; },
    async remove(name) {
        const fileName = this.fileFor(name);
        const directory = await window.professionalHub.sessionFolder.getDirectoryForFile(fileName, false);
        if (!directory) return true;
        try { await directory.removeEntry(fileName); } catch (error) { if (error?.name !== "NotFoundError") throw error; }
        return true;
    },
    async readSearchOptions() { return this.read("job-search-settings"); },
    async writeSearchOptions(json) { return this.write("job-search-settings", json); },
    async readResumePreferences() { return this.read("resume-preferences"); },
    async writeResumePreferences(json) { return this.write("resume-preferences", json); },
    async readJobCacheSettings() { return this.read("job-cache-settings"); },
    async writeJobCacheSettings(json) { return this.write("job-cache-settings", json); },
    async loadJobCache(searchKey, retentionDays) {
        const all = JSON.parse(await window.professionalHub.sessionFolder.readYaml("job-search-cache.yaml") || "{}");
        const entry = all[searchKey];
        if (!entry) return null;
        const age = Date.now() - Date.parse(entry.fetchedAtUtc || "");
        const days = Math.max(1, Math.min(90, Number(retentionDays) || 1));
        if (!Number.isFinite(age) || age > days * 86400000) {
            delete all[searchKey];
            await window.professionalHub.sessionFolder.writeYaml("job-search-cache.yaml", JSON.stringify(all));
            return null;
        }
        return JSON.stringify(entry);
    },
    async saveJobCache(searchKey, jobs, retentionDays) {
        const all = JSON.parse(await window.professionalHub.sessionFolder.readYaml("job-search-cache.yaml") || "{}");
        all[searchKey] = { fetchedAtUtc:new Date().toISOString(), retentionDays, jobs };
        await window.professionalHub.sessionFolder.writeYaml("job-search-cache.yaml", JSON.stringify(all));
        return true;
    }
};
