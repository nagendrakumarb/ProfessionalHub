// Browser-side settings bridge over the same versioned module-record provider used by .NET CRUD.
window.professionalHub = window.professionalHub || {};
window.professionalHub.secureStore = {
    locations: {
        "job-providers": ["Settings", "JobProviders", "current"],
        "publishing": ["Communications", "PublishingConfiguration", "current"],
        "job-search-settings": ["Career", "JobSearchSettings", "current"],
        "resume-preferences": ["Career", "ResumePreferences", "current"],
        "job-cache-settings": ["Career", "JobCacheSettings", "current"],
        "job-search-cache": ["Career", "JobSearchCache", "current"]
    },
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
    locationFor(name) {
        const key = String(name || "").toLowerCase().replace(/[^a-z0-9-]/g, "-");
        return this.locations[key] || null;
    },
    pathFor(name) {
        const location = this.locationFor(name);
        if (!location) throw new Error(`No module record is registered for '${name}'.`);
        const [module, entity, id] = location;
        return `${module}/${entity}/${window.professionalHub.sessionFolder.recordIdSegment(id)}.yaml`;
    },
    parseRecord(name, saved) {
        if (!saved) return null;
        const [module, entity, id] = this.locationFor(name);
        const payload = window.professionalHub.sessionFolder.parseRecordDocument(saved.yaml);
        const metadata = payload?.recordMetadata;
        if (!metadata || metadata.moduleName !== module || metadata.entityFolder !== entity
            || String(metadata.entityId) !== String(id)
            || !Object.prototype.hasOwnProperty.call(payload, "record"))
            throw new Error(`Stored settings record '${name}' has invalid module identity metadata.`);
        return payload.record;
    },
    async read(name) {
        const fileName = this.fileFor(name);
        if (!this.locationFor(name)) return null;
        if (!(await window.professionalHub.sessionFolder.isFeatureEnabled(fileName))) return null;
        const saved = await window.professionalHub.sessionFolder.readYamlRecord(this.pathFor(name));
        const record = this.parseRecord(name, saved);
        return record == null ? null : JSON.stringify(record);
    },
    async write(name, text) {
        const fileName = this.fileFor(name);
        const location = this.locationFor(name);
        if (!location) throw new Error(`No module record is registered for '${name}'.`);
        if (!(await window.professionalHub.sessionFolder.isFeatureEnabled(fileName)))
            throw new Error("This feature is turned off. Enable it in Data Source Settings and apply your choices.");
        const record = typeof text === "string" ? JSON.parse(text || "null") : text;
        if (record == null || typeof record !== "object" || Array.isArray(record))
            throw new Error("Module settings must be a JSON object.");
        const [module, entity, id] = location;
        const path = this.pathFor(name);
        const current = await window.professionalHub.sessionFolder.readYamlRecord(path);
        if (current) this.parseRecord(name, current);
        const yaml = window.professionalHub.sessionFolder.serializeRecordDocument({
            recordMetadata: { moduleName: module, entityFolder: entity, entityId: id, lastModifiedUtc: new Date().toISOString() },
            record
        });
        const saved = await window.professionalHub.sessionFolder.writeYamlRecord(path, yaml, current?.versionToken ?? null, record);
        if (!saved?.success)
            throw new Error(saved?.conflictDetected
                ? `Settings '${name}' changed in another window. Reload before saving.`
                : `Could not save settings '${name}'.`);
        return true;
    },
    async remove(name) {
        if (!this.locationFor(name)) return true;
        const path = this.pathFor(name);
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
