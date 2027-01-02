// Browser-owned search preferences and cache are stored as module-owned records.
// All reads and writes use the same versioned YAML-record provider as C# CRUD.
window.professionalHub = window.professionalHub || {};
window.professionalHub.secureStore = {
    fileFor(name) {
        const normalized = String(name || "").toLowerCase().replace(/[^a-z0-9-]/g, "-");
        return ({
            "job-providers": "provider-configuration.yaml",
            "publishing": "publishing-configuration.yaml",
            "job-search-settings": "job-search-settings.yaml",
            "resume-preferences": "resume-preferences.yaml",
            "job-cache-settings": "job-cache-settings.yaml",
            "job-search-cache": "job-search-cache.yaml"
        })[normalized] || `${normalized}.yaml`;
    },
    isModuleRecord(name) {
        return Boolean(window.professionalHub.sessionFolder.canonicalStates[this.fileFor(name)]);
    },
    async read(name) {
        const fileName = this.fileFor(name);
        if (!this.isModuleRecord(name)) return null;
        if (!(await window.professionalHub.sessionFolder.isFeatureEnabled(fileName))) return null;
        const record = await window.professionalHub.sessionFolder.readCanonicalState(fileName);
        return record == null ? null : JSON.stringify(record);
    },
    async write(name, text) {
        const fileName = this.fileFor(name);
        if (!this.isModuleRecord(name))
            throw new Error(`No module-owned record is registered for '${name}'.`);
        if (!(await window.professionalHub.sessionFolder.isFeatureEnabled(fileName)))
            throw new Error("This feature is turned off. Enable it in Data Source Settings and apply your choices.");
        const record = typeof text === "string" ? JSON.parse(text || "null") : text;
        await window.professionalHub.sessionFolder.writeCanonicalState(fileName, record);
        return true;
    },
    async remove(name) {
        const fileName = this.fileFor(name);
        if (!this.isModuleRecord(name)) return true;
        if (!(await window.professionalHub.sessionFolder.isFeatureEnabled(fileName)))
            throw new Error("This feature is turned off in Data Source Settings.");
        const config = window.professionalHub.sessionFolder.canonicalStates[fileName];
        const [module, entity, id] = config;
        const path = `${module}/${entity}/${window.professionalHub.sessionFolder.canonicalIdSegment(id)}.yaml`;
        const current = await window.professionalHub.sessionFolder.readYamlRecord(path);
        if (current) await window.professionalHub.sessionFolder.deleteYamlRecord(path, current.versionToken);
        return true;
    },
    async readSearchOptions() { return this.read("job-search-settings"); },
    async writeSearchOptions(json) { return this.write("job-search-settings", json); },
    async readResumePreferences() { return this.read("resume-preferences"); },
    async writeResumePreferences(json) { return this.write("resume-preferences", json); },
    async readJobCacheSettings() { return this.read("job-cache-settings"); },
    async writeJobCacheSettings(json) { return this.write("job-cache-settings", json); },
    async mutateJobCache(mutator) {
        const operation = async () => {
            for (let attempt = 0; attempt < 5; attempt++) {
                const all = JSON.parse(await this.read("job-search-cache") || "{}");
                const result = mutator(all);
                try {
                    await this.write("job-search-cache", JSON.stringify(all));
                    return result;
                } catch (error) {
                    if (attempt === 4 || !/changed in another window|conflict|version/i.test(String(error?.message || error)))
                        throw error;
                }
            }
            throw new Error("Job cache changed repeatedly in another window. Retry the operation.");
        };
        return window.navigator?.locks?.request
            ? window.navigator.locks.request("ph-module-record:Career/JobSearchCache/current", { mode: "exclusive" }, operation)
            : operation();
    },
    async loadJobCache(searchKey, retentionDays) {
        return this.mutateJobCache(all => {
            const entry = all[searchKey];
            if (!entry) return null;
            const age = Date.now() - Date.parse(entry.fetchedAtUtc || "");
            const days = Math.max(1, Math.min(90, Number(retentionDays) || 1));
            if (!Number.isFinite(age) || age > days * 86400000) {
                delete all[searchKey];
                return null;
            }
            return JSON.stringify(entry);
        });
    },
    async saveJobCache(searchKey, jobs, retentionDays) {
        return this.mutateJobCache(all => {
            all[searchKey] = { fetchedAtUtc: new Date().toISOString(), retentionDays, jobs };
            return true;
        });
    }
};
