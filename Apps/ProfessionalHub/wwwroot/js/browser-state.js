// Browser runtime state is stored in the same record YAML vault as app records.
window.professionalHub = window.professionalHub || {};
window.professionalHub.browserState = {
    files: {
        // Read-only compatibility sources used once to migrate old collection files.
        tasks: "background-tasks.yaml",
        missed: "missed-reminder-history.yaml",
        vaultMedia: "vault-media.yaml",
        preferences: "browser-preferences.yaml",
        weather: "weather-preferences.yaml",
        notifications: "notification-deduplication.yaml"
    },
    _cache: new Map(), _loading: new Map(), _lastError: "", _generation: 0,
    resetCache() { this._generation++; this._cache.clear(); this._loading.clear(); this._lastError = ""; },
    _clone(value) { return value == null ? value : JSON.parse(JSON.stringify(value)); },
    async initialize(name) { if (name) await this._load(name); return { loaded: true, error: this._lastError }; },
    async _load(name) {
        if (this._cache.has(name)) return;
        if (this._loading.has(name)) return this._loading.get(name);
        const file=this.files[name];if(!file)throw new Error(`Unknown browser state key '${name}'.`);
        const generation=this._generation;
        const pending=(async()=>{try{const value=await this.readYaml(file);if(generation===this._generation)this._cache.set(name,value);}catch(error){if(generation===this._generation){this._lastError ||= error?.message||String(error);this._cache.set(name,this._default(name));}}finally{if(generation===this._generation)this._loading.delete(name);}})();
        this._loading.set(name,pending);return pending;
    },
    _default(name) { return name === "tasks" || name === "missed" || name === "vaultMedia" ? [] : {}; },
    async readYaml(file, skipFeatureCheck = false) {
        const raw = await window.professionalHub.sessionFolder.readYaml(file, skipFeatureCheck);
        return raw ? JSON.parse(raw) : this._default(Object.keys(this.files).find(key => this.files[key] === file) || "other");
    },
    async writeYaml(file, value) {
        await window.professionalHub.sessionFolder.writeYaml(file, JSON.stringify(value), true);
        const verify = await this.readYaml(file, true);
        if (this._stable(verify) !== this._stable(value)) throw new Error(`YAML verification failed for ${file}.`);
        return verify;
    },
    _stable(value) { if (Array.isArray(value)) return `[${value.map(x => this._stable(x)).join(",")}]`; if (value && typeof value === "object") return `{${Object.keys(value).sort().map(k => `${JSON.stringify(k)}:${this._stable(value[k])}`).join(",")}}`; return JSON.stringify(value); },
    async get(name) { await this._load(name); return this._clone(this._cache.get(name) ?? this._default(name)); },
    async set(name, value) { await this._load(name);const clean = this._clone(value); this._cache.set(name, clean); try { await this.writeYaml(this.files[name], clean); this._lastError = ""; return true; } catch (error) { this._lastError = error?.message || String(error); window.dispatchEvent(new CustomEvent("ph-browser-state-error", { detail: this._lastError })); throw error; } },
    async update(name, updater) { const value = await this.get(name); const next = await updater(value); await this.set(name, next === undefined ? value : next); return this._clone(this._cache.get(name)); }
};
