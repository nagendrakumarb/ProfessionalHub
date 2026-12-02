// Durable browser runtime state uses the selected local-folder/Google-Drive YAML source.
// The folder handle remains in IndexedDB as access metadata; feature values do not.
window.professionalHub = window.professionalHub || {};
window.professionalHub.browserState = {
    files: {
        tasks: "background-tasks.yaml",
        missed: "missed-reminder-history.yaml",
        preferences: "browser-preferences.yaml",
        weather: "weather-preferences.yaml",
        notifications: "notification-deduplication.yaml",
        vaultMedia: "vault-media.yaml",
        migration: "browser-storage-migration.yaml",
        recovery: "browser-storage-recovery.yaml",
        other: "browser-storage-other.yaml"
    },
    _cache: new Map(), _loaded: false, _loading: null, _lastError: "", _generation: 0,
    resetCache() { this._generation++; this._cache.clear(); this._loaded = false; this._loading = null; this._lastError = ""; },
    _authKey: key => ["professionalhub.auth.remembered-identity", "professionalhub.google.automatic-sign-in"].includes(key),
    _clone: value => value == null ? value : JSON.parse(JSON.stringify(value)),
    async initialize() {
        if (this._loaded) return { loaded: true, error: this._lastError };
        if (this._loading) return this._loading;
        const generation = this._generation;
        this._loading = (async () => {
            try {
                const status = await window.professionalHub.sessionFolder.status();
                if (!status.mapped || !status.permissionGranted) return { loaded: false, needsDataSource: true };
                let migration;
                try { migration = await this.migrate(); }
                catch (error) { migration = { complete: false, preserved: true, message: error?.message || String(error) }; }
                if (!migration.complete) this._lastError = migration.message || "Browser data migration is waiting for a connected data source.";
                for (const [name, file] of Object.entries(this.files)) {
                    if (name === "migration" || name === "recovery") continue;
                    try { const value = await this.readYaml(file); if (generation === this._generation) this._cache.set(name, value); }
                    catch (error) { if (generation === this._generation) { this._lastError ||= error?.message || String(error); this._cache.set(name, this._default(name)); } }
                }
                if (generation === this._generation) this._loaded = true;
                return { loaded: true, migration, error: this._lastError };
            } finally { if (generation === this._generation) this._loading = null; }
        })();
        return this._loading;
    },
    _default(name) { return name === "tasks" || name === "missed" || name === "vaultMedia" ? [] : {}; },
    async readYaml(file, skipFeatureCheck = false) {
        const raw = await window.professionalHub.sessionFolder.readYaml(file, skipFeatureCheck);
        return raw ? JSON.parse(raw) : this._default(Object.keys(this.files).find(key => this.files[key] === file) || "other");
    },
    async writeYaml(file, value) { await window.professionalHub.sessionFolder.writeYaml(file, JSON.stringify(value), true); const verify = await this.readYaml(file, true); if (this._stable(verify) !== this._stable(value)) throw new Error(`YAML verification failed for ${file}.`); return verify; },
    _stable(value) { if (Array.isArray(value)) return `[${value.map(x => this._stable(x)).join(",")}]`; if (value && typeof value === "object") return `{${Object.keys(value).sort().map(k => `${JSON.stringify(k)}:${this._stable(value[k])}`).join(",")}}`; return JSON.stringify(value); },
    async get(name) { await this.initialize(); return this._clone(this._cache.get(name) ?? this._default(name)); },
    async set(name, value) { await this.initialize(); const clean = this._clone(value); this._cache.set(name, clean); try { await this.writeYaml(this.files[name], clean); this._lastError = ""; return true; } catch (error) { this._lastError = error?.message || String(error); window.dispatchEvent(new CustomEvent("ph-browser-state-error", { detail: this._lastError })); throw error; } },
    async update(name, updater) { const value = await this.get(name); const next = await updater(value); await this.set(name, next === undefined ? value : next); return this._clone(this._cache.get(name)); },
    async status() { let manifest = null; try { const state = await window.professionalHub.sessionFolder.status(); if (state.mapped && state.permissionGranted) manifest = await this.readYaml(this.files.migration); } catch { } return { ready: this._loaded, error: this._lastError, migration: manifest }; },
    async _readLegacyMedia() {
        if (!("indexedDB" in window)) return [];
        const db = await new Promise((resolve, reject) => { const request = indexedDB.open("professionalhub-vault-media", 1); let created = false; request.onupgradeneeded = () => { created = true; }; request.onsuccess = () => { if (created) { const db = request.result; db.close(); indexedDB.deleteDatabase("professionalhub-vault-media"); resolve(null); } else resolve(request.result); }; request.onerror = () => reject(request.error); });
        if (!db) return [];
        try {
            const rows = await new Promise((resolve, reject) => { const req = db.transaction("media", "readonly").objectStore("media").getAll(); req.onsuccess = () => resolve(req.result || []); req.onerror = () => reject(req.error); });
            const toBase64 = async blob => { if (!blob) return ""; const bytes = new Uint8Array(await blob.arrayBuffer()); let binary = ""; for (let i = 0; i < bytes.length; i += 0x8000) binary += String.fromCharCode(...bytes.subarray(i, i + 0x8000)); return btoa(binary); };
            return await Promise.all(rows.map(async row => { const value = { ...row }; if (row.blob instanceof Blob) { value.blobBase64 = await toBase64(row.blob); delete value.blob; } return value; }));
        } finally { db.close(); }
    },
    async _legacySnapshot() {
        const authKeys = [], local = {};
        for (let i = 0; i < localStorage.length; i++) { const key = localStorage.key(i); if (!key) continue; if (this._authKey(key)) authKeys.push(key); else local[key] = localStorage.getItem(key); }
        return { capturedUtc: new Date().toISOString(), localStorage: local, vaultMedia: await this._readLegacyMedia(), preservedSignInKeys: authKeys.sort() };
    },
    _asJson(raw, fallback) { try { return raw == null ? fallback : JSON.parse(raw); } catch { return fallback; } },
    async _digest(value) { const bytes = new TextEncoder().encode(this._stable(value)); const hash = new Uint8Array(await crypto.subtle.digest("SHA-256", bytes)); return [...hash].map(x => x.toString(16).padStart(2, "0")).join(""); },
    _mergeById(prior, incoming, key) { const map = new Map((Array.isArray(prior) ? prior : []).map(x => [x[key], x])); for (const item of incoming || []) if (!map.has(item[key])) map.set(item[key], item); return [...map.values()]; },
    async migrate() {
        const sf = window.professionalHub.sessionFolder;
        let progressStep = 0;
        const report = (action, file) => {
            progressStep++;
            const percent = Math.min(97, 93 + progressStep * 0.2);
            sf.reportProgress?.(`${action}: ${file}…`, percent);
        };
        const read = async file => { report("Loading saved data", file); return this.readYaml(file); };
        const write = async (file, value) => { report("Saving and verifying", file); return this.writeYaml(file, value); };
        const status = await sf.status();
        if (!status.mapped || !status.permissionGranted) return { complete: false, needsDataSource: true, message: "Connect your local folder or Google Drive to migrate browser data." };
        const manifestFile = this.files.migration;
        report("Checking saved data", "browser-storage-migration.yaml");
        const already = await this.readYaml(manifestFile).catch(() => null);
        if (already?.status === "verified" && already.version === 1) return { complete: true, alreadyMigrated: true, manifest: already };
        report("Checking browser recovery sources", "localStorage and IndexedDB");
        const snapshot = await this._legacySnapshot();
        const legacy = snapshot.localStorage;
        const tasksKey = "ph.background-tasks.v1", missedKey = "ph.reminder-history.v1";
        const oldTasks = this._asJson(legacy[tasksKey], []), oldMissed = this._asJson(legacy[missedKey], []);
        const prefKeys = ["ph.background-tasks.retention-days", "ph.reminder-history.retention-days", "ph.reminder-history.cue-days", "ph.reminder-history.cue-gap-days", "ph.reminder-history.cue-last-shown", "ph.connectivity.policy", "ph.connectivity.mode"];
        const preferences = Object.fromEntries(prefKeys.filter(k => legacy[k] !== undefined).map(k => [k, this._asJson(legacy[k], legacy[k])]));
        const weather = { region: legacy["ph.weather.region"] || "", location: legacy["ph.weather.location"] || "", cache: this._asJson(legacy["ph.weather.cache"], null) };
        const notificationKeys = Object.fromEntries(Object.entries(legacy).filter(([key]) => key.startsWith("ph.vault.alert:") || key.startsWith("ph.stock.alert:") || key === "ph.scheduler.lastRunUtc"));
        const known = new Set([tasksKey, missedKey, ...prefKeys, "ph.weather.region", "ph.weather.location", "ph.weather.cache", ...Object.keys(notificationKeys)]);
        const other = Object.fromEntries(Object.entries(legacy).filter(([key]) => !known.has(key)));
        const destinations = {};
        try {
            // First write and verify a complete recovery copy. It remains available after migration.
            await write(this.files.recovery, snapshot);
            let tasks = await read(this.files.tasks);
            tasks = this._mergeById(tasks, oldTasks, "id");
            let missed = await read(this.files.missed);
            missed = this._mergeById(missed, oldMissed.map(x => ({ ...x, occurrenceId: x.occurrenceId || `${x.id}:${x.scheduledLocal}` })), "occurrenceId");
            const currentPreferences = await read(this.files.preferences);
            for (const [key, value] of Object.entries(preferences)) if (currentPreferences[key] === undefined) currentPreferences[key] = value;
            const currentWeather = await read(this.files.weather);
            for (const [key, value] of Object.entries(weather)) if (currentWeather[key] === undefined || currentWeather[key] === null || currentWeather[key] === "") currentWeather[key] = value;
            const currentNotifications = await read(this.files.notifications);
            for (const [key, value] of Object.entries(notificationKeys)) if (currentNotifications[key] === undefined) currentNotifications[key] = value;
            let media = await read(this.files.vaultMedia);
            media = this._mergeById(media, snapshot.vaultMedia, "key");
            const otherPrior = await read(this.files.other);
            for (const [key, value] of Object.entries(other)) if (otherPrior[key] === undefined) otherPrior[key] = value;
            const targets = { tasks, missed, preferences: currentPreferences, weather: currentWeather, notifications: currentNotifications, vaultMedia: media, other: otherPrior };
            const sourceDigests = { localStorage: await this._digest(snapshot.localStorage), vaultMedia: await this._digest(snapshot.vaultMedia) };
            for (const [name, value] of Object.entries(targets)) { await write(this.files[name], value); destinations[this.files[name]] = await this._digest(value); }
            const recoveryRead = await read(this.files.recovery);
            if (await this._digest(recoveryRead) !== await this._digest(snapshot)) throw new Error("The recovery copy did not match the browser data; original browser records were kept.");
            const completed = { version: 1, status: "verified", completedUtc: new Date().toISOString(), localStorageEntries: Object.keys(snapshot.localStorage).length, vaultMediaEntries: snapshot.vaultMedia.length, sourceDigests, targetDigests: destinations, recoveryFile: this.files.recovery, preservedSignInKeys: snapshot.preservedSignInKeys };
            await write(manifestFile, completed);
            const verifyManifest = await read(manifestFile);
            if (await this._digest(verifyManifest) !== await this._digest(completed)) throw new Error("The migration manifest could not be verified; original browser data was kept.");
            // Delete only after every destination file, the recovery copy, and manifest verified.
            report("Finishing browser-state migration", "verified browser recovery copy");
            for (const key of Object.keys(snapshot.localStorage)) localStorage.removeItem(key);
            await new Promise(resolve => { const req = indexedDB.deleteDatabase("professionalhub-vault-media"); req.onsuccess = req.onerror = req.onblocked = () => resolve(); });
            this._loaded = false; this._cache.clear();
            return { complete: true, alreadyMigrated: false, manifest: completed };
        } catch (error) {
            this._lastError = error?.message || String(error);
            return { complete: false, message: this._lastError, preserved: true };
        }
    }
};
