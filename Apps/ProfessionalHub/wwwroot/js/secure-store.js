// Provider and publishing settings use the shared per-record YAML envelope.
// Other browser-managed search preferences/cache helpers retain their existing
// feature-specific state adapters until their owning services migrate.
window.professionalHub = window.professionalHub || {};
window.professionalHub.secureStore = {
    fileFor(name) {
        const normalized = String(name || "").toLowerCase().replace(/[^a-z0-9-]/g, "-");
        return ({ "job-providers":"provider-configuration.yaml", "publishing":"publishing-configuration.yaml" })[normalized] || `${normalized}.yaml`;
    },
    isModuleRecord(name) {
        const normalized = String(name || "").toLowerCase();
        return normalized === "job-providers" || normalized === "publishing";
    },
    async read(name) {
        const payload = await window.professionalHub.sessionFolder.readYaml(this.fileFor(name));
        if (!this.isModuleRecord(name) || !payload) return payload;
        try {
            const record = JSON.parse(payload);
            return typeof record?.jsonPayload === "string" ? record.jsonPayload : payload;
        } catch { return payload; }
    },
    async write(name, text) {
        const value = this.isModuleRecord(name) ? { jsonPayload: String(text ?? "") } : text;
        await window.professionalHub.sessionFolder.writeYaml(this.fileFor(name), JSON.stringify(value));
        return true;
    },
    async remove(name) {
        if (this.isModuleRecord(name)) {
            const fileName = this.fileFor(name);
            const config = window.professionalHub.sessionFolder.canonicalStates[fileName];
            if (!config) return true;
            const [module, entity, id] = config;
            const path = `${module}/${entity}/${window.professionalHub.sessionFolder.canonicalIdSegment(id)}.yaml`;
            const current = await window.professionalHub.sessionFolder.readYamlRecord(path);
            if (current) await window.professionalHub.sessionFolder.deleteYamlRecord(path, current.versionToken);
            return true;
        }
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
