// Feature data stays in mapped-folder YAML. A FileSystemDirectoryHandle is kept
// separately in IndexedDB, keyed by the verified Google subject, so the same
// signed-in user can restore the mapping after refresh. The browser may require
// a user gesture to re-authorize access after refresh.
window.professionalHub = window.professionalHub || {};
window.professionalHub.sessionFolder = {
    handle: null,
    accountId: null,
    activated: false,
    activationTask: null,
    permissionGranted: false,
    provider: "",
    lastSavedUtc: null,
    featureConfigCache: null,
    featureConfigCacheExpiresAt: 0,
    featureConfigLoadTask: null,
    authorizationBridge: null,
    progressBridge: null,
    canonicalDrivePageTokens: new Map(),
    canonicalLocalMetadataCache: new Map(),
    canonicalChangeChannel: null,
    canonicalChangeListeners: new Map(),

    ensureCanonicalChangeChannel() {
        if (this.canonicalChangeChannel || typeof BroadcastChannel === "undefined") return;
        try {
            const channel = new BroadcastChannel("professionalhub-canonical-changes");
            channel.onmessage = event => this.dispatchCanonicalChange(String(event.data?.relativePath || ""));
            this.canonicalChangeChannel = channel;
        } catch { /* Cross-tab cache notifications are an optimization, not a storage dependency. */ }
    },

    dispatchCanonicalChange(relativePath) {
        const parts = String(relativePath || "").split("/").filter(Boolean);
        if (parts.length < 2) return;
        const prefix = parts.slice(0, 2).join("/");
        this.canonicalLocalMetadataCache.delete(prefix);
        for (const key of this.canonicalDrivePageTokens.keys())
            if (key.startsWith(`${prefix}|`)) this.canonicalDrivePageTokens.delete(key);
        for (const [subscriptionId, listener] of this.canonicalChangeListeners)
            listener.invokeMethodAsync("OnCanonicalChanged", relativePath).catch(() => this.canonicalChangeListeners.delete(subscriptionId));
    },

    subscribeCanonicalChanges(listener) {
        this.ensureCanonicalChangeChannel();
        const subscriptionId = globalThis.crypto?.randomUUID?.() || `${Date.now()}-${Math.random()}`;
        this.canonicalChangeListeners.set(subscriptionId, listener);
        return subscriptionId;
    },

    unsubscribeCanonicalChanges(subscriptionId) {
        return this.canonicalChangeListeners.delete(String(subscriptionId || ""));
    },

    focusGoogleDriveButton() {
        const section = document.getElementById("ph-google-drive-settings");
        const button = document.getElementById("ph-google-drive-connect");
        if (!section || !button) return false;
        section.scrollIntoView({ behavior: "smooth", block: "center" });
        section.classList.add("ph-drive-reconnect-target");
        window.setTimeout(() => section.classList.remove("ph-drive-reconnect-target"), 2600);
        window.setTimeout(() => {
            if (!button.disabled) button.focus({ preventScroll: true });
        }, 450);
        return true;
    },

    setAuthorizationBridge(bridge) { this.authorizationBridge = bridge; },
    setProgressBridge(bridge) {
        this.progressBridge = bridge;
        window.professionalHub.googleDrive?.setProgressReporter?.((message, percent) => this.reportProgress(message, percent));
    },
    reportProgress(message, percent) {
        this.progressBridge?.invokeMethodAsync("ReportDriveProgress", message, percent).catch(() => {});
    },
    notifyAuthorizationRequired() {
        this.authorizationBridge?.invokeMethodAsync("DriveAuthorizationRequired").catch(() => {});
    },
    notifyAuthorizationRestored() {
        this.authorizationBridge?.invokeMethodAsync("DriveAuthorizationRestored").catch(() => {});
    },

    async openHandleDb() {
        return new Promise((resolve, reject) => {
            const request = indexedDB.open("professionalhub-folder-access", 1);
            request.onupgradeneeded = () => request.result.createObjectStore("handles", { keyPath: "accountId" });
            request.onsuccess = () => resolve(request.result);
            request.onerror = () => reject(request.error);
        });
    },

    // Attempt drafts are ephemeral, device-local recovery data, not canonical feature
    // records. Keeping them in a dedicated IndexedDB store avoids serializing and
    // rewriting the candidate profile or touching the selected YAML/Drive provider
    // on every answer change. The published OEF remains the source of question media.
    async openAttemptDraftDb() {
        return new Promise((resolve, reject) => {
            const request = indexedDB.open("professionalhub-attempt-drafts", 1);
            request.onupgradeneeded = () => {
                if (!request.result.objectStoreNames.contains("drafts"))
                    request.result.createObjectStore("drafts", { keyPath: "ownerId" });
            };
            request.onsuccess = () => resolve(request.result);
            request.onerror = () => reject(request.error);
        });
    },
    async getAttemptDraft(ownerId) {
        if (!ownerId) return null;
        const db = await this.openAttemptDraftDb();
        try {
            return await new Promise((resolve, reject) => {
                const tx = db.transaction("drafts", "readonly");
                const store = tx.objectStore("drafts");
                const baseRequest = store.get(String(ownerId));
                const stateRequest = store.get(`state:${String(ownerId)}`);
                let baseRecord = null, stateRecord = null;
                baseRequest.onsuccess = () => { baseRecord = baseRequest.result ?? null; };
                stateRequest.onsuccess = () => { stateRecord = stateRequest.result ?? null; };
                tx.oncomplete = () => {
                    try {
                        if (!baseRecord?.json) { resolve(null); return; }
                        const base = JSON.parse(baseRecord.json);
                        if (stateRecord?.json) Object.assign(base, JSON.parse(stateRecord.json));
                        resolve(JSON.stringify(base));
                    } catch (error) { reject(error); }
                    finally { db.close(); }
                };
                tx.onerror = () => reject(tx.error);
                tx.onabort = () => reject(tx.error || new Error("Attempt draft read was aborted."));
            });
        } catch (error) { try { db.close(); } catch { } throw error; }
    },
    async hasAttemptDraftMigration(ownerId) {
        if (!ownerId) return false;
        const db = await this.openAttemptDraftDb();
        try {
            return await new Promise((resolve, reject) => {
                const tx = db.transaction("drafts", "readonly");
                const request = tx.objectStore("drafts").get(`migration:${String(ownerId)}`);
                request.onsuccess = () => resolve(request.result?.migrationComplete === true);
                request.onerror = () => reject(request.error);
                tx.oncomplete = () => db.close();
                tx.onerror = () => reject(tx.error);
            });
        } catch (error) { try { db.close(); } catch { } throw error; }
    },
    async markAttemptDraftMigrationComplete(ownerId) {
        if (!ownerId) return;
        const db = await this.openAttemptDraftDb();
        try {
            await new Promise((resolve, reject) => {
                const tx = db.transaction("drafts", "readwrite");
                tx.objectStore("drafts").put({
                    ownerId: `migration:${String(ownerId)}`,
                    migrationComplete: true,
                    savedUtc: new Date().toISOString()
                });
                tx.oncomplete = resolve;
                tx.onerror = () => reject(tx.error);
                tx.onabort = () => reject(tx.error || new Error("Attempt draft migration marker was aborted."));
            });
        } finally { try { db.close(); } catch { } }
    },
    async saveAttemptDraft(ownerId, json) {
        if (!ownerId || typeof json !== "string" || !json)
            throw new Error("A candidate identity and non-empty attempt draft are required.");
        const db = await this.openAttemptDraftDb();
        try {
            await new Promise((resolve, reject) => {
                const tx = db.transaction("drafts", "readwrite");
                const store = tx.objectStore("drafts");
                store.put({ ownerId: String(ownerId), json, savedUtc: new Date().toISOString() });
                // A newly written base belongs to a new attempt/resume cycle.
                // Discard the previous attempt's delta before its first state write.
                store.delete(`state:${String(ownerId)}`);
                tx.oncomplete = resolve;
                tx.onerror = () => reject(tx.error);
                tx.onabort = () => reject(tx.error || new Error("Attempt draft save was aborted."));
            });
        } finally { try { db.close(); } catch { } }
    },
    async saveAttemptDraftState(ownerId, json) {
        if (!ownerId || typeof json !== "string" || !json)
            throw new Error("A candidate identity and non-empty attempt state are required.");
        const db = await this.openAttemptDraftDb();
        try {
            await new Promise((resolve, reject) => {
                const tx = db.transaction("drafts", "readwrite");
                tx.objectStore("drafts").put({
                    ownerId: `state:${String(ownerId)}`,
                    json,
                    savedUtc: new Date().toISOString()
                });
                tx.oncomplete = resolve;
                tx.onerror = () => reject(tx.error);
                tx.onabort = () => reject(tx.error || new Error("Attempt state save was aborted."));
            });
        } finally { try { db.close(); } catch { } }
    },
    async deleteAttemptDraft(ownerId) {
        if (!ownerId) return;
        const db = await this.openAttemptDraftDb();
        try {
            await new Promise((resolve, reject) => {
                const tx = db.transaction("drafts", "readwrite");
                tx.objectStore("drafts").delete(String(ownerId));
                tx.objectStore("drafts").delete(`state:${String(ownerId)}`);
                tx.oncomplete = resolve;
                tx.onerror = () => reject(tx.error);
                tx.onabort = () => reject(tx.error || new Error("Attempt draft deletion was aborted."));
            });
        } finally { try { db.close(); } catch { } }
    },

    async handleRecord(accountId, mode, record) {
        const db = await this.openHandleDb();
        try {
            return await new Promise((resolve, reject) => {
                const tx = db.transaction("handles", mode);
                const store = tx.objectStore("handles");
                const request = mode === "readonly" ? store.get(accountId) : mode === "delete" ? store.delete(accountId) : store.put(record);
                request.onsuccess = () => resolve(request.result || null);
                request.onerror = () => reject(request.error);
                tx.oncomplete = () => db.close();
                tx.onerror = () => reject(tx.error);
            });
        } catch (error) { try { db?.close(); } catch { } throw error; }
    },

    async activate(accountId, googleClientId = "", signedInEmail = "") {
        if (!accountId) { this.clearActive(); return this.status(); }
        if (this.accountId === accountId && this.activationTask) return this.activationTask;
        if (this.accountId === accountId && this.activated) return this.status();
        this.handle = null;
        this.permissionGranted = false;
        this.provider = "";
        this.canonicalDrivePageTokens.clear();
        this.canonicalLocalMetadataCache.clear();
        this.invalidateFeatureConfig();
        window.professionalHub.googleDrive?.clear();
        this.accountId = accountId;
        this.activated = true;
        this.activationTask = (async () => {
            const record = await this.handleRecord(accountId, "readonly");
            if (this.accountId === accountId) {
                this.provider = record?.provider || (record?.handle ? "local" : "");
                if (this.provider === "local") {
                    this.handle = record?.localHandle || record?.handle || null;
                    // Restoring a handle must not open a picker or trigger a permission
                    // prompt during page initialization. Report write access only when
                    // the browser already grants read/write permission.
                    let permission = "prompt";
                    if (this.handle) {
                        try { permission = await this.handle.queryPermission({ mode: "readwrite" }); }
                        catch { permission = "prompt"; }
                    }
                    this.permissionGranted = permission === "granted"
                        && await this.probeReadAccess(this.handle);
                } else if (this.provider === "google-drive" && record?.driveFolderId) {
                    this.handle = await window.professionalHub.googleDrive.restore(googleClientId, accountId, record.driveFolderId, signedInEmail);
                    this.permissionGranted = !!window.professionalHub.googleDrive?.accessToken
                        && Date.now() < window.professionalHub.googleDrive.expiresAt;
                } else {
                    this.handle = null;
                    this.permissionGranted = false;
                }
            }
            window.professionalHub.browserState?.resetCache?.();
            return this.status();
        })();
        try { return await this.activationTask; }
        catch (error) { if (this.accountId === accountId) this.clearActive(); throw error; }
        finally { if (this.accountId === accountId) this.activationTask = null; }
    },

    async deleteAccountData() {
        if (!this.accountId || !this.handle || !this.permissionGranted)
            throw new Error("Reconnect the selected data source before deleting its account data.");
        const accounts = await this.childDirectory(this.handle, "Accounts", false);
        const accountName = await this.accountDirectoryName();
        const accountRoot = accounts ? await this.childDirectory(accounts, accountName, false) : null;
        if (accountRoot) {
            const removeContents = async directory => {
                for await (const [name, entry] of directory.entries()) {
                    if (entry && typeof entry.entries === "function") await removeContents(entry);
                    await directory.removeEntry(name, { recursive: true });
                }
            };
            await removeContents(accountRoot);
            await accounts.removeEntry(accountName, { recursive: true });
        }
        await this.handleRecord(this.accountId, "delete");
        window.professionalHub.browserState?.resetCache?.();
        this.clearActive();
        return this.status();
    },

    async forgetMapping() {
        if (this.accountId) await this.handleRecord(this.accountId, "delete");
        window.professionalHub.browserState?.resetCache?.();
        this.clearActive();
        return this.status();
    },

    clearActive() { this.handle = null; this.accountId = null; this.activated = false; this.activationTask = null; this.permissionGranted = false; this.provider = ""; this.canonicalDrivePageTokens.clear(); this.canonicalLocalMetadataCache.clear(); this.canonicalMigrationCompleted.clear(); this.canonicalMigrationTasks.clear(); this.invalidateFeatureConfig(); window.professionalHub.googleDrive?.clear(); window.professionalHub.googleDrive?.clearSessionToken?.(); },

    isSupported: function () { return typeof window.showDirectoryPicker === "function"; },

    async childDirectory(parent, name, create = false) {
        try { return await parent.getDirectoryHandle(name, { create }); }
        catch (error) { if (!create && error?.name === "NotFoundError") return null; throw error; }
    },

    async accountDirectoryName() {
        if (!this.accountId) throw new Error("Sign in before opening account data.");
        // Never use display names or email addresses as folder identity. The
        // stable authentication subject is hashed so it is not exposed in paths.
        const bytes = new TextEncoder().encode(this.accountId);
        const digest = await crypto.subtle.digest("SHA-256", bytes);
        const hex = Array.from(new Uint8Array(digest), value => value.toString(16).padStart(2, "0")).join("");
        return `account-${hex}`;
    },

    async accountRoot(create = true) {
        if (!this.handle) throw new Error("Choose a Data Source in Settings to continue.");
        const accounts = await this.childDirectory(this.handle, "Accounts", create);
        if (!accounts) return null;
        return this.childDirectory(accounts, await this.accountDirectoryName(), create);
    },

    async configurationDirectory(create = false) {
        const root = await this.requireRoot(false);
        return this.childDirectory(root, "Configuration", create);
    },

    async userDataDirectory(create = false) {
        return this.childDirectory(await this.requireRoot(false), "UserData", create);
    },

    async resumePath(create = false, ...segments) {
        const userData = await this.userDataDirectory(create);
        if (!userData) return null;
        let directory = await this.childDirectory(userData, "Resume", create);
        if (!directory) return null;
        for (const segment of segments) directory = await this.childDirectory(directory, segment, create);
        return directory;
    },

    safeFileName(value) {
        const name = String(value || "resume.docx").replace(/[\\/:*?"<>|]/g, "_").replace(/\.+$/g, "").trim();
        return name || "resume.docx";
    },

    async readBinary(directory, fileName) {
        const file = await (await directory.getFileHandle(fileName)).getFile();
        const bytes = new Uint8Array(await file.arrayBuffer());
        let binary = "";
        const step = 0x8000;
        for (let i = 0; i < bytes.length; i += step) binary += String.fromCharCode(...bytes.subarray(i, i + step));
        return btoa(binary);
    },

    async writeBinary(directory, fileName, base64) {
        const binary = atob(base64);
        const bytes = new Uint8Array(binary.length);
        for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
        const file = await directory.getFileHandle(fileName, { create: true });
        const writable = await file.createWritable();
        await writable.write(bytes);
        await writable.close();
    },

    async archiveCurrentResume() {
        const current = await this.resumePath(false, "current");
        if (!current) return null;
        let manifest;
        try { manifest = window.professionalHub.yaml.parse(await (await (await current.getFileHandle("resume-current.yaml")).getFile()).text()); }
        catch (error) { if (error?.name === "NotFoundError") return null; throw error; }
        const sourceName = this.safeFileName(manifest.fileName);
        const base64 = await this.readBinary(current, sourceName);
        const stamp = new Date().toISOString().replace(/[:.]/g, "-");
        const archive = await this.resumePath(true, "Archive", stamp);
        await this.writeBinary(archive, sourceName, base64);
        await this.writeYamlInDirectory(archive, "resume-current.yaml", { ...manifest, archivedUtc: new Date().toISOString() });
        return `UserData/Resume/Archive/${stamp}/${sourceName}`;
    },

    async getCurrentResume() {
        if (!(await this.isFeatureEnabled("resume-analysis.yaml"))) return null;
        const current = await this.resumePath(false, "current");
        if (!current) return null;
        try {
            const manifest = window.professionalHub.yaml.parse(await (await (await current.getFileHandle("resume-current.yaml")).getFile()).text());
            const fileName = this.safeFileName(manifest.fileName);
            return { fileName, uploadedUtc: manifest.uploadedUtc || "", base64: await this.readBinary(current, fileName) };
        } catch (error) { if (error?.name === "NotFoundError") return null; throw error; }
    },

    async saveCurrentResume(fileName, base64, archiveExisting) {
        if (!(await this.isFeatureEnabled("resume-analysis.yaml")))
            throw new Error("Resume saving is turned off. Open Data Source Settings and enable Resume analysis first.");
        const archivePath = archiveExisting ? await this.archiveCurrentResume() : null;
        const current = await this.resumePath(true, "current");
        const safeName = this.safeFileName(fileName);
        const old = await this.getCurrentResume().catch(() => null);
        if (old?.fileName && old.fileName !== safeName) {
            try { await current.removeEntry(old.fileName); } catch (error) { if (error?.name !== "NotFoundError") throw error; }
        }
        await this.writeBinary(current, safeName, base64);
        const uploadedUtc = new Date().toISOString();
        await this.writeYamlInDirectory(current, "resume-current.yaml", { fileName: safeName, uploadedUtc });
        return { fileName: safeName, uploadedUtc, archivePath };
    },

    configurationFiles: new Set(["storage-config.yaml", "storage-provider.yaml", "provider-configuration.yaml", "agent-settings.yaml", "job-search-settings.yaml", "job-cache-settings.yaml", "job-search-cache.yaml", "resume-preferences.yaml", "publishing-configuration.yaml", "user-preferences.yaml", "background-tasks.yaml", "missed-reminder-history.yaml", "browser-preferences.yaml", "weather-preferences.yaml", "notification-deduplication.yaml"]),
    userConfigurationFiles: new Set(["financial-year.yaml", "finance-contributors.yaml", "medical-family-members.yaml", "spreadsheet-import-templates.yaml", "spreadsheet-template-mappers.yaml"]),
    profileFiles: new Set(["candidate-profile.yaml"]),
    workspaceFiles: new Set(["people-directory.yaml", "personal-vault.yaml", "career-documents.yaml", "vault-audit.yaml", "vault-reminder-state.yaml", "vault-media.yaml", "quick-capture.yaml", "prescriptions.yaml", "sticky-reminders.yaml", "scheduled-exams.yaml", "household-stock.yaml", "communication-settings.yaml", "notepad-drafts.yaml"]),
    activityFiles: new Set(["site-activity.yaml"]),
    monthlyFiles: new Set(["resume-analysis.yaml", "exam-library.yaml", "exam-attempts.yaml", "exam-certificates.yaml", "applied-jobs.yaml", "finance-records.yaml", "medical-records.yaml"]),
    canonicalCollections: {
        "career-documents.yaml": ["Career","Documents","key"], "people-directory.yaml": ["Directory","People","id"], "personal-vault.yaml": ["Vault","Entries","id"], "vault-audit.yaml": ["Vault","Audit","auditId"], "vault-media.yaml": ["Vault","Media","key"],
        "quick-capture.yaml": ["Notes","Captures","id"], "prescriptions.yaml": ["Health","Prescriptions","id"], "sticky-reminders.yaml": ["Reminders","Sticky","id"], "scheduled-exams.yaml": ["Exams","Scheduled","id"], "household-stock.yaml": ["Stock","Items","id"],
        "exam-library.yaml": ["Exams","Library","id"], "exam-attempts.yaml": ["Exams","Attempts","id"], "exam-certificates.yaml": ["Exams","Certificates","id"], "applied-jobs.yaml": ["Career","Applications","fingerprint"], "finance-records.yaml": ["Finance","Transactions","id"], "medical-records.yaml": ["Health","MedicalRecords","id"],
        "finance-contributors.yaml": ["Finance","Contributors","id"], "payment-settlements.yaml": ["Finance","Settlements","id"], "medical-family-members.yaml": ["Health","FamilyMembers","id"], "spreadsheet-import-templates.yaml": ["Import","Templates","id"], "spreadsheet-template-mappers.yaml": ["Import","Mappers","id"], "resume-analysis.yaml": ["Career","ResumeAnalysis","createdAt"],
        "background-tasks.yaml": ["TaskCenter","Tasks","id"], "missed-reminder-history.yaml": ["Reminders","Missed","occurrenceId"], "vault-reminder-state.yaml": ["Vault","ReminderState","key"]
    },
    canonicalStates: {
        "candidate-profile.yaml": ["Career","Profile","current"], "financial-year.yaml": ["Finance","Configuration","current"], "site-activity.yaml": ["Activity","Events","current"],
        "storage-config.yaml": ["Settings","FeatureConfiguration","current"], "storage-provider.yaml": ["Settings","StorageProvider","current"],
        "provider-configuration.yaml": ["Settings","JobProviders","current"], "agent-settings.yaml": ["Settings","AIConnections","current"],
        "job-search-settings.yaml": ["Career","JobSearchSettings","current"], "job-cache-settings.yaml": ["Career","JobCacheSettings","current"],
        "job-search-cache.yaml": ["Career","JobSearchCache","current"], "resume-preferences.yaml": ["Career","ResumePreferences","current"],
        "publishing-configuration.yaml": ["Communications","PublishingConfiguration","current"], "communication-settings.yaml": ["Communications","Settings","current"], "user-preferences.yaml": ["Settings","Appearance","current"],
        "weather-preferences.yaml": ["Settings","Weather","current"], "browser-preferences.yaml": ["Settings","BrowserPreferences","current"],
        "notification-deduplication.yaml": ["Notifications","Deduplication","current"], "communication-settings.yaml": ["Communications","Settings","current"],
    },
    canonicalCollectionVersions: new Map(),
    canonicalMigrationTasks: new Map(),
    canonicalMigrationActive: new Set(),
    canonicalMigrationCompleted: new Set(),

    async getDirectoryForFile(fileName, create = false, yearMonth = null) {
        const root = await this.requireRoot(false);
        if (this.configurationFiles.has(fileName)) return this.childDirectory(root, "Configuration", create);
        const userData = await this.childDirectory(root, "UserData", create);
        if (!userData) return null;
        if (this.userConfigurationFiles.has(fileName)) return this.childDirectory(userData, "Configuration", create);
        if (this.profileFiles.has(fileName)) return this.childDirectory(userData, "Profile", create);
        if (this.workspaceFiles.has(fileName)) return this.childDirectory(userData, "Workspace", create);
        if (this.activityFiles.has(fileName)) return this.childDirectory(userData, "Activity", create);
        if (this.monthlyFiles.has(fileName)) {
            const key = yearMonth || new Date().toISOString().slice(0, 7);
            if (!/^\d{4}-(0[1-9]|1[0-2])$/.test(key)) throw new Error("Monthly data folders must use YYYY-MM.");
            return this.childDirectory(userData, key, create);
        }
        throw new Error("This data category is unavailable in the selected source. Review Data Source Settings and try again.");
    },

    async removeLegacyWorkspaceFile(fileName) {
        if (fileName !== "notepad-drafts.yaml")
            throw new Error("Only the retired Notepad draft file can be removed by this migration.");
        const directory = await this.getDirectoryForFile(fileName, false);
        if (directory) {
            try { await directory.removeEntry(fileName); }
            catch (error) { if (!error || error.name !== "NotFoundError") throw error; }
        }
        this.workspaceFiles.delete(fileName);
        return true;
    },

    async writeYamlInDirectory(directory, fileName, value) {
        const file = await directory.getFileHandle(fileName, { create: true });
        const writable = await file.createWritable();
        await writable.write(window.professionalHub.yaml.stringify(value) + "\n");
        await writable.close();
    },

    // YAML serializers can emit scalar styles that some browser parser versions
    // reject for deeply nested attempt snapshots. JSON is a strict YAML 1.2 subset,
    // so validate the preferred YAML output and fall back to portable JSON syntax.
    serializeCanonicalDocument(document) {
        const yaml = window.professionalHub.yaml.stringify(document);
        try {
            const parsed = window.professionalHub.yaml.parse(yaml);
            if (!parsed || typeof parsed !== "object") throw new Error("Canonical YAML did not round-trip to an object.");
            return yaml;
        } catch {
            return JSON.stringify(document, null, 2);
        }
    },
    canonicalPath(relativePath) {
        const parts = String(relativePath || "").split("/");
        if (parts.length < 3 || !parts.at(-1)?.endsWith(".yaml") || parts.some(x => !/^(?:[A-Za-z0-9._~-]|%[0-9A-Fa-f]{2})+$/.test(x) || x === "." || x === ".."))
            throw new Error("Invalid canonical YAML path.");
        return parts;
    },
    validateCanonicalVersionYaml(relativePath, yaml) {
        const parts = this.canonicalPath(relativePath);
        let payload;
        try { payload = this.parseCanonicalDocument(yaml); }
        catch { throw new Error("The saved version contains invalid YAML or JSON."); }
        const canonical = payload?.canonical;
        if (!canonical || !payload?.record || typeof payload.record !== "object"
            || canonical.moduleName !== parts[0]
            || canonical.entityFolder !== parts[1]
            || canonical.entityId == null
            || !String(canonical.entityId).length
            || this.canonicalIdSegment(canonical.entityId) !== parts[2].slice(0, -5))
            throw new Error("The saved version belongs to a different canonical record and cannot be opened or restored.");
        return yaml;
    },
    // Canonical records require an explicitly selected, authorized YAML-file provider.
    // IndexedDB is reserved for restoring folder mappings; it is not a record store.
    // A saved handle means the user already selected a source. Permission is
    // checked by requireRoot(), which can request a reconnect without losing the mapping.
    canonicalStorageReady() { return !!this.handle; },
    async canonicalKey(relativePath) {
        const owner = this.accountId || "anonymous";
        const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(owner));
        const id = Array.from(new Uint8Array(digest), x => x.toString(16).padStart(2, "0")).join("");
        return `${id}/${relativePath}`;
    },
    canonicalIdSegment(id) { return encodeURIComponent(String(id)).replace(/[!'()*]/g, c => `%${c.charCodeAt(0).toString(16).toUpperCase()}`) || "empty"; },
    parseCanonicalDocument(yaml) {
        // Canonical writes prefer YAML, but serializeCanonicalDocument deliberately
        // falls back to pretty-printed JSON when the YAML emitter cannot round-trip.
        // Try strict JSON first (the fallback format), then the browser YAML subset.
        let jsonError;
        try { return JSON.parse(yaml); }
        catch (error) { jsonError = error; }
        try { return window.professionalHub.yaml.parse(yaml); }
        catch (yamlError) {
            const detail = error => String(error?.message || error || "Unknown parser error").slice(0, 240);
            const diagnostic = new Error(`Neither JSON nor supported YAML could parse this record. JSON: ${detail(jsonError)}; YAML: ${detail(yamlError)}`);
            diagnostic.cause = yamlError;
            throw diagnostic;
        }
    },
    parseCanonicalEntity(yaml, module, entity, idField, path) {
        let payload;
        try { payload = this.parseCanonicalDocument(yaml); }
        catch (error) {
            throw new Error(`Canonical record ${path} cannot be parsed. ${error?.message || "Unknown YAML/JSON parser error"}`);
        }
        const canonical = payload?.canonical;
        const record = payload?.record;
        const id = canonical?.entityId;
        if (!canonical || !record || canonical.moduleName !== module || canonical.entityFolder !== entity
            || id == null || String(record[idField]) !== String(id)
            || path !== `${module}/${entity}/${this.canonicalIdSegment(id)}.yaml`)
            throw new Error(`Canonical record ${path} has inconsistent shelf or identity metadata.`);
        return { record, id: String(id) };
    },
    isOperationalExposureLedgerPath(path) {
        return /^Exams\/Attempts\/exposure-[^/]+\.yaml$/i.test(String(path || ""));
    },
    tryParseCanonicalEntity(yaml, module, entity, idField, path) {
        try { return this.parseCanonicalEntity(yaml, module, entity, idField, path); }
        catch (error) {
            // Corrupt published exam files are discarded by the collection reader below.
            // Other malformed records remain untouched and are reported for diagnosis.
            if (!/^Exams\/Library\/pub-[^/]+\.yaml$/i.test(String(path || "")))
                console.warn("[ProfessionalHub] Skipping unreadable canonical record:", path, error);
            return null;
        }
    },
    async discardUnreadablePublishedExam(path, saved) {
        if (!/^Exams\/Library\/pub-[^/]+\.yaml$/i.test(String(path || "")) || !saved) return;
        try {
            // User explicitly authorized losing the contents of malformed published-exam records.
            await this.deleteCanonicalYaml(path, saved.versionToken, false);
            console.warn("[ProfessionalHub] Discarded unreadable published exam record:", path);
        } catch (error) {
            console.error("[ProfessionalHub] Could not discard unreadable published exam record:", path, error);
        }
    },
    parseCanonicalState(yaml, module, entity, id, fileName) {
        let payload;
        try { payload = window.professionalHub.yaml.parse(yaml); }
        catch { throw new Error(`Canonical settings ${fileName} contains invalid YAML.`); }
        const canonical = payload?.canonical;
        if (!canonical || !Object.prototype.hasOwnProperty.call(payload, "record")
            || canonical.moduleName !== module || canonical.entityFolder !== entity
            || String(canonical.entityId) !== String(id))
            throw new Error(`Canonical settings key mismatch for ${fileName}.`);
        return payload.record;
    },
    // IndexedDB is used only for browser connection handles and transient local
    // attempt-recovery drafts. Canonical feature records remain YAML files in the
    // selected Local Folder or Drive.
    canonicalFileForPath(relativePath) {
        const parts = String(relativePath || "").split("/").filter(Boolean);
        if (parts.length !== 3) return null;
        for (const [fileName, entry] of Object.entries(this.canonicalCollections))
            if (parts[0] === entry[0] && parts[1] === entry[1]) return fileName;
        for (const [fileName, entry] of Object.entries(this.canonicalStates))
            if (parts[0] === entry[0] && parts[1] === entry[1] && parts[2] === this.canonicalIdSegment(entry[2]) + ".yaml") return fileName;
        return null;
    },

    async migrateLegacyCareerDocumentFiles() {
        const userData = await this.userDataDirectory(false);
        if (!userData) return;
        const career = await this.childDirectory(userData, "Career", false);
        if (!career) return;
        const documents = await this.childDirectory(career, "Documents", false);
        if (!documents) return;
        const files = [];
        for await (const [name, entry] of documents.entries())
            if (entry.kind === "file" && /\\.yaml$/i.test(name)) files.push({ name, entry });
        for (const { name, entry } of files) {
            const yaml = await (await entry.getFile()).text();
            const parsed = window.professionalHub.yaml.parse(yaml);
            if (parsed && (parsed.canonical || parsed.Canonical) && (parsed.record || parsed.Record)) continue;
            if (!parsed || typeof parsed !== "object" || Array.isArray(parsed))
                throw new Error("Legacy Career/Documents file '" + name + "' is not a document record. The original file was retained.");
            const keyProperty = Object.keys(parsed).find(key => key.toLowerCase() === "key");
            let id = keyProperty ? parsed[keyProperty] : null;
            if (id == null || String(id).trim() === "") {
                const encoded = name.slice(0, -5);
                try { id = decodeURIComponent(encoded); } catch { id = encoded; }
            }
            if (!String(id).startsWith("career/")) id = "career/" + id;
            if (keyProperty && keyProperty !== "key") delete parsed[keyProperty];
            parsed.key = id;
            const targetName = this.canonicalIdSegment(id) + ".yaml";
            const targetPath = "Career/Documents/" + targetName;
            const existing = await this.readCanonicalYaml(targetPath);
            if (existing) {
                try { this.parseCanonicalEntity(existing.yaml, "Career", "Documents", "key", targetPath); }
                catch { await this.writeCanonicalCollectionItem("career-documents.yaml", parsed, true); }
            } else {
                await this.writeCanonicalCollectionItem("career-documents.yaml", parsed, true);
            }
            if (name !== targetName) await documents.removeEntry(name);
        }
    },

    async ensureCanonicalMigration(fileName) {
        if (!fileName || (!this.canonicalCollections[fileName] && !this.canonicalStates[fileName])) return;
        if (this.canonicalMigrationCompleted.has(fileName) || !this.canonicalStorageReady()) return;
        if (fileName !== "storage-config.yaml" && !(await this.isFeatureEnabled(fileName))) return;
        if (this.canonicalMigrationActive.has(fileName)) return;
        const running = this.canonicalMigrationTasks.get(fileName);
        if (running) return running;
        const task = (async () => {
            this.canonicalMigrationActive.add(fileName);
            try {
                const sources = [];
                if (this.monthlyFiles.has(fileName)) {
                    const userData = await this.userDataDirectory(false);
                    if (userData) {
                        for await (const [month, entry] of userData.entries()) {
                            if (entry.kind === "directory" && /^\d{4}-(0[1-9]|1[0-2])$/.test(month))
                                sources.push({ directory: entry, month });
                        }
                    }
                    sources.sort((left, right) => (right.month || "").localeCompare(left.month || ""));
                } else {
                    const directory = await this.getDirectoryForFile(fileName, false);
                    if (directory) sources.push({ directory, month: null });
                }

                for (const source of sources) {
                    let legacyText;
                    try {
                        legacyText = await (await (await source.directory.getFileHandle(fileName)).getFile()).text();
                    } catch (error) {
                        if (error && error.name === "NotFoundError") continue;
                        throw error;
                    }
                    const legacy = window.professionalHub.yaml.parse(legacyText);
                    if (this.canonicalCollections[fileName]) {
                        const [, , idField] = this.canonicalCollections[fileName];
                        let records;
                        if (Array.isArray(legacy)) records = legacy;
                        else if (legacy && typeof legacy === "object") {
                            const hasIdentity = Object.keys(legacy).some(key => key.toLowerCase() === idField.toLowerCase());
                            records = hasIdentity ? [legacy] : Object.values(legacy).filter(value => value && typeof value === "object");
                        } else if (legacy == null) records = [];
                        else throw new Error("Legacy data in '" + fileName + "' is not a record collection. The original file was retained.");

                        for (let index = 0; index < records.length; index++) {
                            const record = records[index];
                            if (!record || typeof record !== "object" || Array.isArray(record))
                                throw new Error("Legacy '" + fileName + "' contains an invalid record at row " + (index + 1) + ". The original file was retained.");
                            const identityKey = Object.keys(record).find(key => key.toLowerCase() === idField.toLowerCase());
                            let id = identityKey ? record[identityKey] : null;
                            if (id == null || String(id).trim() === "") {
                                if (idField.toLowerCase() === "createdat") {
                                    const base = source.month ? new Date(source.month + "-01T00:00:00.000Z") : new Date("2000-01-01T00:00:00.000Z");
                                    id = new Date(base.getTime() + index * 1000).toISOString();
                                } else {
                                    const seed = fileName + "|" + (source.month || "workspace") + "|" + index + "|" + JSON.stringify(record);
                                    const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(seed));
                                    id = "migrated-" + Array.from(new Uint8Array(digest), value => value.toString(16).padStart(2, "0")).join("");
                                }
                            }
                            if (fileName === "career-documents.yaml" && !String(id).startsWith("career/")) id = "career/" + id;
                            if (identityKey && identityKey !== idField) delete record[identityKey];
                            record[idField] = id;
                            const path = this.canonicalCollections[fileName][0] + "/" + this.canonicalCollections[fileName][1] + "/" + this.canonicalIdSegment(id) + ".yaml";
                            const existing = await this.readCanonicalYaml(path);
                            if (existing) {
                                if (this.monthlyFiles.has(fileName))
                                    await this.updateCanonicalMonthIndexForPath(path, null, existing.yaml);
                                continue;
                            }
                            await this.writeCanonicalCollectionItem(fileName, record, true);
                        }
                    } else {
                        if (legacy == null || typeof legacy !== "object" || Array.isArray(legacy))
                            throw new Error("Legacy settings in '" + fileName + "' are invalid. The original file was retained.");
                        const config = this.canonicalStates[fileName];
                        const path = config[0] + "/" + config[1] + "/" + this.canonicalIdSegment(config[2]) + ".yaml";
                        if (!(await this.readCanonicalYaml(path)))
                            await this.writeCanonicalState(fileName, legacy, true);
                    }
                    await source.directory.removeEntry(fileName);
                    if (source.month) {
                        let empty = true;
                        for await (const _ of source.directory.entries()) { empty = false; break; }
                        if (empty) {
                            const userData = await this.userDataDirectory(false);
                            if (userData) {
                                try { await userData.removeEntry(source.month); }
                                catch (error) { if (!error || error.name !== "NotFoundError") throw error; }
                            }
                        }
                    }
                }
                if (fileName === "career-documents.yaml")
                    await this.migrateLegacyCareerDocumentFiles();
                this.canonicalMigrationCompleted.add(fileName);
            } finally {
                this.canonicalMigrationActive.delete(fileName);
            }
        })().finally(() => this.canonicalMigrationTasks.delete(fileName));
        this.canonicalMigrationTasks.set(fileName, task);
        return task;
    },

    async readCanonicalYaml(relativePath) {
        const fileName = this.canonicalFileForPath(relativePath);
        if (fileName && !this.canonicalMigrationActive.has(fileName))
            await this.ensureCanonicalMigration(fileName);
        const parts=this.canonicalPath(relativePath);
        if (!this.canonicalStorageReady())
            throw new Error("Connect your Local Folder or Google Drive in Data Source Settings before reading canonical YAML files.");
        let directory=await this.userDataDirectory(false);
        if (!directory) { this.canonicalCollectionVersions.delete(relativePath); return null; }
        for (const segment of parts.slice(0,-1)) { directory=await this.childDirectory(directory,segment,false); if(!directory){this.canonicalCollectionVersions.delete(relativePath);return null;} }
        try {
            const handle=await directory.getFileHandle(parts.at(-1));
            const file=await handle.getFile();
            const yaml=await file.text();
            let version;
            if(this.provider==="google-drive")version=await window.professionalHub.googleDrive.canonicalVersion(handle.id);
            else {const digest=await crypto.subtle.digest("SHA-256",new TextEncoder().encode(yaml));version=`${file.lastModified}:${Array.from(new Uint8Array(digest),x=>x.toString(16).padStart(2,"0")).join("")}`;}
            const result={yaml,versionToken:version};
            this.canonicalCollectionVersions.set(relativePath,version);
            return result;
        } catch(error) { if(error?.name==="NotFoundError"){this.canonicalCollectionVersions.delete(relativePath);return null;} throw error; }
    },
    async withCanonicalCollectionLock(relativePath, operation) {
        const parts = this.canonicalPath(relativePath);
        if (parts.length !== 3) return operation();
        const isMonthlyCollection = Object.entries(this.canonicalCollections).some(([fileName, entry]) =>
            this.monthlyFiles.has(fileName) && entry[0] === parts[0] && entry[1] === parts[1]);
        if (!isMonthlyCollection || !window.navigator?.locks?.request) return operation();
        // Keep the record change and its month-index update in one same-origin
        // critical section. Otherwise two tabs changing different records in
        // the same month can each write an index based on stale contents.
        const collectionKey = await this.canonicalKey(`${parts[0]}/${parts[1]}`);
        return window.navigator.locks.request(`ph-canonical-collection:${collectionKey}`, { mode: "exclusive" }, operation);
    },
    async writeCanonicalYaml(relativePath, yaml, expectedVersion = null, nextRecord = null) {
        const path = String(relativePath || "");
        const indexedCollection = Object.entries(this.canonicalCollections).some(([fileName, entry]) =>
            this.monthlyFiles.has(fileName)
            && path.startsWith(`${entry[0]}/${entry[1]}/`)
            && path.endsWith(".yaml"));
        return this.withCanonicalCollectionLock(relativePath, async () => {
            // Only monthly-indexed collections need the previous YAML payload. Profile,
            // attempt-independent state, and ordinary canonical records avoid this
            // redundant full-file read and SHA-256 calculation.
            const previous = indexedCollection ? await this.readCanonicalYaml(relativePath) : null;
            const result = await this.writeCanonicalYamlRaw(relativePath, yaml, expectedVersion);
            if (result?.success && indexedCollection)
                await this.updateCanonicalMonthIndexForPath(relativePath, previous?.yaml ?? null, yaml, nextRecord);
            return result;
        });
    },

    monthIndexPath(fileName) {
        const safeName=String(fileName||"").replace(/[^A-Za-z0-9._-]/g,"-").replace(/\.yaml$/i,"");
        return `Indexes/Monthly/${safeName}.yaml`;
    },

    async readCanonicalMonthIndex(fileName) {
        const saved=await this.readCanonicalYaml(this.monthIndexPath(fileName));
        if(!saved)return {};
        try {
            const document=window.professionalHub.yaml.parse(saved.yaml);
            return document?.months && typeof document.months==="object" ? document.months : {};
        } catch { throw new Error(`The monthly index for '${fileName}' is invalid.`); }
    },

    async writeCanonicalMonthIndex(fileName, months) {
        const path=this.monthIndexPath(fileName);
        for(let attempt=0;attempt<4;attempt++) {
            const current=await this.readCanonicalYaml(path);
            const id=`month-index-${String(fileName).replace(/[^A-Za-z0-9._-]/g,"-")}`;
            const now=new Date().toISOString();
            const yaml=this.serializeCanonicalDocument({canonical:{moduleName:"Indexes",entityFolder:"Monthly",entityId:id,lastModifiedUtc:now},months});
            const result=await this.writeCanonicalYaml(path,yaml,current?.versionToken??null);
            if(result?.success)return;
            if(!result?.conflictDetected)throw new Error(`Could not update the monthly index for '${fileName}'.`);
        }
        throw new Error(`The monthly index for '${fileName}' is busy in another tab. Retry the operation.`);
    },

    async updateCanonicalMonthIndexForPath(relativePath, previousYaml, nextYaml, nextRecord = null) {
        const path=String(relativePath||"");
        let fileName=null,config=null;
        for(const [candidate,entry] of Object.entries(this.canonicalCollections)) {
            if(!this.monthlyFiles.has(candidate))continue;
            const prefix=`${entry[0]}/${entry[1]}/`;
            if(path.startsWith(prefix)&&path.endsWith(".yaml")){fileName=candidate;config=entry;break;}
        }
        if(!fileName||!config)return;
        const recordId=decodeURIComponent(path.slice(path.lastIndexOf("/")+1).replace(/\\.yaml$/i,""));
        // Exposure ledgers are operational reservation state, not candidate attempt
        // history. They are addressed directly by deterministic ID and must never
        // participate in monthly history indexing. Older versions indexed them,
        // which made a damaged legacy ledger capable of blocking Practice startup.
        if(fileName==="exam-attempts.yaml" && recordId.startsWith("exposure-")){
            const months=await this.readCanonicalMonthIndex(fileName);
            let changed=false;
            for(const key of Object.keys(months)){
                if(!Array.isArray(months[key]))continue;
                const filtered=months[key].filter(value=>String(value)!==recordId);
                if(filtered.length!==months[key].length){months[key]=filtered;changed=true;}
                if(filtered.length===0)delete months[key];
            }
            if(changed)await this.writeCanonicalMonthIndex(fileName,months);
            return;
        }
        const [module,entity]=config;
        const parseRecord=yaml=>yaml?this.parseCanonicalEntity(yaml,module,entity,config[2],path).record:null;
        const next=nextRecord && String(nextRecord[config[2]])===recordId
            ? nextRecord
            : fileName==="exam-attempts.yaml"
                ? { id: recordId, completedUtc: new Date().toISOString() }
                : parseRecord(nextYaml);
        let prior=null;
        if(previousYaml){
            try { prior=parseRecord(previousYaml); }
            catch(error) {
                // A damaged pre-existing record must not prevent its replacement
                // (or a new valid write) from completing. Its identity is still
                // recoverable from the canonical filename, so purge stale index
                // references from every month before indexing the valid record.
                console.warn("[ProfessionalHub] Replacing an unreadable canonical record:",path,error);
            }
        }
        let id=String(next?.[config[2]]??prior?.[config[2]]??"");
        if(!id){
            const fileNameSegment=path.slice(path.lastIndexOf("/")+1).replace(/\\.yaml$/i,"");
            try { id=decodeURIComponent(fileNameSegment); } catch { id=fileNameSegment; }
        }
        if(!id)return;
        const previousMonth=prior?this.getRecordMonth(fileName,prior):null;
        const nextMonth=next?this.getRecordMonth(fileName,next):null;
        const months=await this.readCanonicalMonthIndex(fileName);
        // Remove the identity from all buckets first. This also repairs stale
        // entries left behind by a malformed record whose original month is unknown.
        for(const key of Object.keys(months)){
            if(Array.isArray(months[key]))months[key]=months[key].filter(value=>String(value)!==id);
        }
        if(nextMonth){
            const ids=Array.isArray(months[nextMonth])?months[nextMonth].map(String):[];
            if(!ids.includes(id))ids.push(id);
            months[nextMonth]=ids;
        }
        for(const key of Object.keys(months))if(!Array.isArray(months[key])||months[key].length===0)delete months[key];
        await this.writeCanonicalMonthIndex(fileName,months);
    },

    isVersionedCanonicalPath(parts) {
        if (!Array.isArray(parts) || parts.length !== 3) return false;
        const fileName = Object.entries(this.canonicalCollections).find(([, entry]) =>
            entry[0] === parts[0] && entry[1] === parts[1]);
        return !!fileName && parts[2].toLowerCase().endsWith(".yaml");
    },
    async canonicalHistoryDirectory(relativePath, create = false) {
        const parts = this.canonicalPath(relativePath);
        if (!this.isVersionedCanonicalPath(parts)) return null;
        let directory = await this.userDataDirectory(create);
        if (!directory) return null;
        for (const segment of parts.slice(0, -1)) {
            directory = await this.childDirectory(directory, segment, create);
            if (!directory) return null;
        }
        const historyRoot = await this.childDirectory(directory, ".history", create);
        if (!historyRoot) return null;
        return this.childDirectory(historyRoot, parts[2].slice(0, -5), create);
    },
    async archiveCanonicalCurrentVersion(relativePath, current) {
        if (!current?.yaml) return;
        const history = await this.canonicalHistoryDirectory(relativePath, true);
        if (!history) throw new Error("Could not create the canonical version history folder.");
        let highest = 0;
        for await (const [name, handle] of history.entries()) {
            const match = /^V([1-9][0-9]*)\.yaml$/i.exec(name);
            if (!match || handle.kind !== "file") continue;
            const number = Number(match[1]);
            highest = Math.max(highest, number);
        }
        const archiveName = `V${highest + 1}.yaml`;
        const handle = await history.getFileHandle(archiveName, { create: true });
        const writable = await handle.createWritable();
        await writable.write(current.yaml.endsWith("\n") ? current.yaml : `${current.yaml}\n`);
        await writable.close();
    },
    async listCanonicalVersions(relativePath) {
        const parts = this.canonicalPath(relativePath);
        if (!this.isVersionedCanonicalPath(parts))
            throw new Error("Version history is available only for registered canonical feature collections.");
        const current = await this.readCanonicalYaml(relativePath);
        const history = await this.canonicalHistoryDirectory(relativePath, false);
        const versions = [];
        let highest = 0;
        if (history) {
            for await (const [name, handle] of history.entries()) {
                const match = /^V([1-9][0-9]*)\.yaml$/i.exec(name);
                if (!match || handle.kind !== "file") continue;
                const number = Number(match[1]);
                const file = await handle.getFile();
                highest = Math.max(highest, number);
                versions.push({ number, modifiedUtc: new Date(file.lastModified).toISOString(), isCurrent: false });
            }
        }
        const currentVersion = current ? highest + 1 : null;
        if (current) versions.push({ number: currentVersion, modifiedUtc: null, isCurrent: true });
        versions.sort((a, b) => a.number - b.number);
        return { currentVersion, versions };
    },
    async readCanonicalVersion(relativePath, versionNumber) {
        const number = Number(versionNumber);
        if (!Number.isInteger(number) || number < 1)
            throw new Error("Choose a valid version number.");
        const current = await this.readCanonicalYaml(relativePath);
        const history = await this.canonicalHistoryDirectory(relativePath, false);
        let highest = 0;
        if (history) {
            for await (const [name, handle] of history.entries()) {
                const match = /^V([1-9][0-9]*)\.yaml$/i.exec(name);
                if (match && handle.kind === "file") highest = Math.max(highest, Number(match[1]));
            }
        }
        // The live record is the newest version; only earlier versions are
        // stored as V1.yaml, V2.yaml, and so on in the history directory.
        if (current && number === highest + 1)
            return this.validateCanonicalVersionYaml(relativePath, current.yaml);
        if (!history) throw new Error("No saved version history exists for this record.");
        const handle = await history.getFileHandle(`V${number}.yaml`);
        const file = await handle.getFile();
        return this.validateCanonicalVersionYaml(relativePath, await file.text());
    },
    async restoreCanonicalVersion(relativePath, versionNumber, expectedCurrentVersion) {
        const number = Number(versionNumber);
        if (!Number.isInteger(number) || number < 1)
            throw new Error("Choose a valid version number.");
        const history = await this.canonicalHistoryDirectory(relativePath, false);
        if (!history) throw new Error("No saved version history exists for this record.");
        const handle = await history.getFileHandle(`V${number}.yaml`);
        const file = await handle.getFile();
        const yaml = this.validateCanonicalVersionYaml(relativePath, await file.text());
        return this.writeCanonicalYaml(relativePath, yaml, expectedCurrentVersion);
    },
    async writeCanonicalYamlRaw(relativePath, yaml, expectedVersion = null) {
        const parts=this.canonicalPath(relativePath);
        if (!this.canonicalStorageReady())
            throw new Error("Connect your Local Folder or Google Drive in Data Source Settings before writing canonical YAML files.");

        // The File System Access API has no compare-and-swap primitive. Serialize
        // the read/version-check/write sequence across same-origin tabs so two
        // Professional Hub tabs cannot both pass a stale version check.
        const commit=async()=>{
            let directory=await this.userDataDirectory(true);
            for(const segment of parts.slice(0,-1))directory=await this.childDirectory(directory,segment,true);
            let handle=null,current=null;
            try { handle=await directory.getFileHandle(parts.at(-1)); current=await this.readCanonicalYaml(relativePath); }
            catch(error) { if(error?.name!=="NotFoundError")throw error; }
            if((expectedVersion===null&&current)||(expectedVersion!==null&&(!current||current.versionToken!==expectedVersion)))return {success:false,conflictDetected:true,newVersionToken:current?.versionToken||null};
            if(!handle)handle=await directory.getFileHandle(parts.at(-1),{create:true});
            // Drive checks its expected version immediately before upload. Archive
            // only after that upload succeeds so a stale-write conflict cannot leave
            // a false history entry. Local Folder writes remain serialized by the
            // browser lock and can preserve the snapshot immediately before replace.
            const driveWrite=this.provider==="google-drive";
            const writable=driveWrite?await handle.createWritable({expectedVersion}):await handle.createWritable();
            try {
                if (!driveWrite && current && this.isVersionedCanonicalPath(parts))
                    await this.archiveCanonicalCurrentVersion(relativePath, current);
                await writable.write(yaml.endsWith("\n")?yaml:`${yaml}\n`);
                await writable.close();
                if (driveWrite && current && this.isVersionedCanonicalPath(parts))
                    await this.archiveCanonicalCurrentVersion(relativePath, current);
            } catch (error) {
                try { await writable.abort?.(); } catch { }
                throw error;
            }
            this.invalidateCanonicalMetadata(relativePath);
            this.lastSavedUtc=new Date().toISOString();const saved=await this.readCanonicalYaml(relativePath);
            const result={success:true,conflictDetected:false,newVersionToken:saved?.versionToken||this.lastSavedUtc};
            this.canonicalCollectionVersions.set(relativePath,result.newVersionToken);
            return result;
        };
        const lockKey=await this.canonicalKey(relativePath);
        return window.navigator?.locks?.request
            ? await window.navigator.locks.request(`ph-canonical:${lockKey}`,{mode:"exclusive"},commit)
            : await commit();
    },
    async deleteCanonicalYaml(relativePath, expectedVersion = null, preserveVersion = true) {
        let deletedYaml=null;
        const commit=async()=>{
            const current=await this.readCanonicalYaml(relativePath);
            if(!current)return;
            if(expectedVersion!==null&&current.versionToken!==expectedVersion)throw new Error("This canonical record changed after checkout. Reload before deleting it.");
            deletedYaml=current.yaml;
            if(!this.canonicalStorageReady())
                throw new Error("Connect your Local Folder or Google Drive in Data Source Settings before deleting canonical YAML files.");
            // A delete is also a destructive record change. Preserve its final
            // contents in the same version history before removing the live file.
            // If archiving fails, stop the delete rather than lose the last copy.
            if(preserveVersion && this.isVersionedCanonicalPath(this.canonicalPath(relativePath)))
                await this.archiveCanonicalCurrentVersion(relativePath, current);
            const parts=this.canonicalPath(relativePath);let directory=await this.userDataDirectory(false);for(const segment of parts.slice(0,-1))directory=await this.childDirectory(directory,segment,false);if(directory)await directory.removeEntry(parts.at(-1));
            this.invalidateCanonicalMetadata(relativePath);
            this.canonicalCollectionVersions.delete(relativePath);
        };
        const result = await this.withCanonicalCollectionLock(relativePath, async () => {
            const lockKey=await this.canonicalKey(relativePath);
            const deleted = window.navigator?.locks?.request
                ? await window.navigator.locks.request(`ph-canonical:${lockKey}`,{mode:"exclusive"},commit)
                : await commit();
            if(deletedYaml)await this.updateCanonicalMonthIndexForPath(relativePath,deletedYaml,null);
            return deleted;
        });
        return result;
    },
    invalidateCanonicalMetadata(relativePath) {
        const parts = String(relativePath || "").split("/").filter(Boolean);
        if (parts.length < 2) return;
        const prefix = parts.slice(0, 2).join("/");
        this.ensureCanonicalChangeChannel();
        this.dispatchCanonicalChange(relativePath);
        try { this.canonicalChangeChannel?.postMessage({ relativePath }); } catch { }
        // Drive page tokens encode the sort order at the time they were fetched.
        // A write can move a record to the newest page, so discard every token
        // for that collection before the next scroll request.
        for (const key of this.canonicalDrivePageTokens.keys())
            if (key.startsWith(`${prefix}|`)) this.canonicalDrivePageTokens.delete(key);
    },
    async readCanonicalCollection(fileName) {
        await this.ensureCanonicalMigration(fileName);
        if(!(await this.isFeatureEnabled(fileName)))throw new Error("This feature is turned off in Data Source Settings.");
        const config=this.canonicalCollections[fileName];if(!config)throw new Error(`No canonical collection is registered for ${fileName}.`);
        const [module,entity]=config,prefix=`${module}/${entity}`,paths=(await this.listCanonicalYaml(prefix)).filter(path=>!this.isOperationalExposureLedgerPath(path)),records=[];
        // Read in bounded batches: avoid both serial file round-trips and an
        // unbounded Promise.all when a collection contains many records.
        const savedEntries=[];
        for(let offset=0;offset<paths.length;offset+=12)
            savedEntries.push(...await Promise.all(paths.slice(offset,offset+12).map(path=>this.readCanonicalYaml(path))));
        for(let index=0;index<paths.length;index++){
            const path=paths[index],saved=savedEntries[index];if(!saved)continue;
            const parsed=this.tryParseCanonicalEntity(saved.yaml,module,entity,config[2],path);
            if(!parsed){await this.discardUnreadablePublishedExam(path,saved);continue;}
            const {record}=parsed;
            records.push(record);this.canonicalCollectionVersions.set(path,saved.versionToken);
        }
        return records;
    },
    async readCanonicalCollectionPage(fileName, offset = 0, limit = 30, minimumModifiedUtc = "") {
        await this.ensureCanonicalMigration(fileName);
        const config=this.canonicalCollections[fileName];if(!config)throw new Error(`No canonical collection is registered for ${fileName}.`);
        this.ensureCanonicalChangeChannel();
        if(!(await this.isFeatureEnabled(fileName)))throw new Error("This feature is turned off in Data Source Settings.");
        const start=Math.max(0,Number(offset)||0),size=Math.max(1,Math.min(100,Number(limit)||30));
        // Local Folder and Google Drive use file metadata for paging. Canonical records
        // are never paged from browser databases.
        if(!this.canonicalStorageReady())
            throw new Error("Connect your Local Folder or Google Drive in Data Source Settings before loading canonical records.");
        const [module,entity]=config,prefix=`${module}/${entity}`,parts=prefix.split("/");let directory=await this.userDataDirectory(false);
        for(const part of parts){if(!directory)return {items:[],total:0,hasMore:false,versions:{}};directory=await this.childDirectory(directory,part,false);}
        if(!directory)return {items:[],total:0,hasMore:false,versions:{}};
        if (this.provider === "google-drive" && typeof directory.entriesPage === "function") {
            // Drive's page token is opaque. Cache the token at each numeric page
            // boundary so scroll requests fetch only the next page instead of
            // downloading every file in the collection.
            const cutoffStamp = Date.parse(minimumModifiedUtc) || 0;
            const pageKey = `${prefix}|${size}|${cutoffStamp}`;
            let cursorOffset = 0;
            let pageToken = this.canonicalDrivePageTokens.get(`${pageKey}|0`) || "";
            while (cursorOffset < start) {
                const priorPage = await directory.entriesPage(pageToken, size, minimumModifiedUtc);
                if (!priorPage.items.length || !priorPage.nextPageToken)
                    return { items: [], total: null, hasMore: false };
                cursorOffset += priorPage.items.length;
                pageToken = priorPage.nextPageToken;
                this.canonicalDrivePageTokens.set(`${pageKey}|${cursorOffset}`, pageToken);
            }
            const page = await directory.entriesPage(pageToken, size, minimumModifiedUtc);
            const items = [], versions = {};
            const collectionItems=page.items.filter(([name])=>!this.isOperationalExposureLedgerPath(`${prefix}/${name}`));
            for(let offset=0;offset<collectionItems.length;offset+=1){
                const batch=await Promise.all(collectionItems.slice(offset,offset+1).map(async ([name])=>{
                    const path=`${prefix}/${name}`;
                    const saved=await this.readCanonicalYaml(path);
                    if(!saved)return null;
                    const parsed=this.tryParseCanonicalEntity(saved.yaml,module,entity,config[2],path);
                    if(!parsed){await this.discardUnreadablePublishedExam(path,saved);return null;}
                    const {record,id}=parsed;
                    this.canonicalCollectionVersions.set(path,saved.versionToken);
                    versions[id]=saved.versionToken;
                    return record;
                }));
                items.push(...batch.filter(Boolean));
            }
            if (page.nextPageToken)
                this.canonicalDrivePageTokens.set(`${pageKey}|${start + page.items.length}`, page.nextPageToken);
            return { items, total: null, hasMore: page.hasMore, versions };
        }
        // The File System Access API exposes async directory iteration but no
        // server-side page token. Cache the lightweight filename/modified-time
        // index once, then fetch and parse only the YAML files in the requested page.
        // Writes through this session invalidate the index immediately.
        let metadata = this.canonicalLocalMetadataCache.get(prefix);
        // A fresh first-page request is a workspace entry/return boundary. Always
        // rescan lightweight file metadata so records created by another module or
        // another tab appear immediately; subsequent pages reuse this same snapshot.
        if (start === 0 || !metadata || metadata.expiresAt <= Date.now()) {
            const entries = [];
            for await (const [name, entry] of directory.entries()) {
                if (entry.kind === "directory" || !name.toLowerCase().endsWith(".yaml")) continue;
                const path = `${prefix}/${name}`;
                if (this.isOperationalExposureLedgerPath(path)) continue;
                entries.push({ path, modified: 0, handle: entry });
            }
            // Local Folder has no directory page token. Read file metadata only
            // (never YAML contents) so pages are consistently newest-first.
            // Bounded batches avoid opening every record payload during paging.
            for (let offset = 0; offset < entries.length; offset += 12) {
                const batch = await Promise.all(entries.slice(offset, offset + 12).map(async entry => {
                    try { const file = await entry.handle.getFile(); entry.modified = file.lastModified || 0; }
                    catch { entry.modified = 0; }
                }));
                await Promise.all(batch);
            }
            entries.sort((a, b) => b.modified - a.modified || a.path.localeCompare(b.path));
            metadata = { entries, expiresAt: Date.now() + 15000 };
            this.canonicalLocalMetadataCache.set(prefix, metadata);
        }
        const cutoff = Date.parse(minimumModifiedUtc) || 0;
        let eligible = metadata.entries;
        if (cutoff) eligible = eligible.filter(entry => entry.modified >= cutoff);
        const selected = eligible.slice(start, start + size), items = [], versions = {};
        for (let offset = 0; offset < selected.length; offset += 1) {
            const batch = await Promise.all(selected.slice(offset, offset + 1).map(async entry => {
                const saved = await this.readCanonicalYaml(entry.path);
                if (!saved) return null;
                const parsed=this.tryParseCanonicalEntity(saved.yaml,module,entity,config[2],entry.path);
                if(!parsed){await this.discardUnreadablePublishedExam(entry.path,saved);return null;}
                const {record,id}=parsed;
                this.canonicalCollectionVersions.set(entry.path,saved.versionToken);
                versions[id]=saved.versionToken;
                return record;
            }));
            items.push(...batch.filter(Boolean));
        }
        return { items, total: eligible.length, hasMore: start + size < eligible.length, versions };
    },
    async readCanonicalState(fileName) {
        const config=this.canonicalStates[fileName];if(!config)throw new Error(`No canonical state is registered for ${fileName}.`);
        const [module,entity,id]=config,path=`${module}/${entity}/${this.canonicalIdSegment(id)}.yaml`,saved=await this.readCanonicalYaml(path);
        if(!saved)return null;
        const record=this.parseCanonicalState(saved.yaml,module,entity,id,fileName);
        this.canonicalCollectionVersions.set(path,saved.versionToken);return record;
    },
    async writeCanonicalState(fileName, record, skipMigration = false) {
        if (!skipMigration) await this.ensureCanonicalMigration(fileName);
        const config=this.canonicalStates[fileName];if(!config)throw new Error(`No canonical state is registered for ${fileName}.`);
        const [module,entity,id]=config,path=`${module}/${entity}/${this.canonicalIdSegment(id)}.yaml`,current=await this.readCanonicalYaml(path),known=this.canonicalCollectionVersions.get(path),expected=known??current?.versionToken??null,now=new Date().toISOString();
        if(current)this.parseCanonicalState(current.yaml,module,entity,id,fileName);
        if(current&&known&&known!==current.versionToken)throw new Error(`Settings '${fileName}' changed in another window. Reload before saving.`);
        const yaml=this.serializeCanonicalDocument({canonical:{moduleName:module,entityFolder:entity,entityId:id,lastModifiedUtc:now},record}),result=await this.writeCanonicalYaml(path,yaml,expected);
        if(!result.success)throw new Error(`Could not save canonical settings '${fileName}'.`);
        this.canonicalCollectionVersions.set(path,result.newVersionToken);this.lastSavedUtc=now;return now;
    },
    async readCanonicalCollectionItem(fileName, id) {
        await this.ensureCanonicalMigration(fileName);
        const config=this.canonicalCollections[fileName];
        if(!config)throw new Error(`No canonical collection is registered for ${fileName}.`);
        if(!(await this.isFeatureEnabled(fileName)))throw new Error("This feature is turned off in Data Source Settings.");
        const [module,entity,idField]=config;
        if(fileName==="career-documents.yaml"&&!String(id).startsWith("career/"))id="career/"+id;
        const path=`${module}/${entity}/${this.canonicalIdSegment(id)}.yaml`;
        const saved=await this.readCanonicalYaml(path);
        if(!saved)return null;
        const {record}=this.parseCanonicalEntity(saved.yaml,module,entity,idField,path);
        this.canonicalCollectionVersions.set(path,saved.versionToken);
        return record;
    },
    async writeCanonicalCollectionItem(fileName, record, skipMigration = false) {
        if (!skipMigration) await this.ensureCanonicalMigration(fileName);
        const config=this.canonicalCollections[fileName];
        if(!config)throw new Error(`No canonical collection is registered for ${fileName}.`);
        if(!(await this.isFeatureEnabled(fileName)))throw new Error("This feature is turned off in Data Source Settings.");
        const [module,entity,idField]=config;
        let id=record?.[idField];
        if(id==null||String(id).trim()==="")throw new Error(`A ${entity} record is missing its stable ${idField}.`);
        if(fileName==="career-documents.yaml"&&!String(id).startsWith("career/")){id="career/"+id;record[idField]=id;}
        const path=`${module}/${entity}/${this.canonicalIdSegment(id)}.yaml`;
        const current=await this.readCanonicalYaml(path),known=this.canonicalCollectionVersions.get(path);
        const expected=known??current?.versionToken??null;
        if(current&&known&&known!==current.versionToken)throw new Error(`Record '${id}' changed in another window. Reload the latest data before saving.`);
        const stable=value=>Array.isArray(value)?`[${value.map(stable).join(",")}]`:value&&typeof value==="object"?`{${Object.keys(value).sort().map(key=>`${JSON.stringify(key)}:${stable(value[key])}`).join(",")}}`:JSON.stringify(value);
        if(current){
            try {
                const prior=this.parseCanonicalEntity(current.yaml,module,entity,idField,path).record;
                if(stable(prior)===stable(record)){this.canonicalCollectionVersions.set(path,current.versionToken);return this.lastSavedUtc;}
            } catch (error) {
                // Preserve the malformed source in canonical version history, then replace it
                // with the validated record supplied by the caller. A damaged old attempt must
                // not block future submissions for this same stable attempt ID.
                console.warn("[ProfessionalHub] Replacing an unreadable canonical record:",path,error);
            }
        }
        const now=new Date().toISOString();
        const yaml=this.serializeCanonicalDocument({canonical:{moduleName:module,entityFolder:entity,entityId:String(id),lastModifiedUtc:now},record});
        const result=await this.writeCanonicalYaml(path,yaml,expected,record);
        if(!result.success){if(result.conflictDetected)throw new Error(`Record '${id}' changed in storage. Reload the latest data before saving.`);throw new Error(`Could not save canonical ${entity} record '${id}'.`);}
        this.canonicalCollectionVersions.set(path,result.newVersionToken);
        this.lastSavedUtc=now;
        return now;
    },
    async deleteCanonicalCollectionItem(fileName, id) {
        await this.ensureCanonicalMigration(fileName);
        if(!(await this.isFeatureEnabled(fileName)))throw new Error("This feature is turned off in Data Source Settings.");
        const config=this.canonicalCollections[fileName];
        if(!config)throw new Error(`No canonical collection is registered for ${fileName}.`);
        const [module,entity]=config;
        if(fileName==="career-documents.yaml"&&!String(id).startsWith("career/"))id="career/"+id;
        const path=`${module}/${entity}/${this.canonicalIdSegment(id)}.yaml`;
        const current=await this.readCanonicalYaml(path);
        if(!current)return false;
        const known=this.canonicalCollectionVersions.get(path);
        if(known&&known!==current.versionToken)throw new Error(`Record '${id}' changed in another window. Reload before deleting it.`);
        const result=await this.deleteCanonicalYaml(path,known??current.versionToken);
        this.canonicalCollectionVersions.delete(path);
        return result;
    },
    async writeCanonicalCollection(fileName, records) {
        await this.ensureCanonicalMigration(fileName);
        if(!(await this.isFeatureEnabled(fileName)))throw new Error("This feature is turned off in Data Source Settings.");
        const config=this.canonicalCollections[fileName];if(!config)throw new Error(`No canonical collection is registered for ${fileName}.`);
        if(!Array.isArray(records))throw new Error("A canonical collection must be an array.");
        const [module,entity,idField]=config,folder=`${module}/${entity}`,incoming=new Map();
        for(const record of records){let id=record?.[idField];if(id==null||String(id).trim()==="")throw new Error(`A ${entity} record is missing its stable ${idField}.`);if(fileName==="career-documents.yaml"&&!String(id).startsWith("career/")){id="career/"+id;record[idField]=id;}const path=`${folder}/${this.canonicalIdSegment(id)}.yaml`;if(incoming.has(path))throw new Error(`Duplicate ${entity} key '${id}' in one save.`);incoming.set(path,{id:String(id),record});}
        const now=new Date().toISOString();
        const stable=value=>Array.isArray(value)?`[${value.map(stable).join(",")}]`:value&&typeof value==="object"?`{${Object.keys(value).sort().map(key=>`${JSON.stringify(key)}:${stable(value[key])}`).join(",")}}`:JSON.stringify(value);
        for(const [path,{id,record}] of incoming){const current=await this.readCanonicalYaml(path),known=this.canonicalCollectionVersions.get(path),expected=known??current?.versionToken??null;if(current&&known&&current.versionToken!==known)throw new Error(`Record '${id}' changed in another window. Reload the latest data before saving.`);if(current){const prior=this.parseCanonicalEntity(current.yaml,module,entity,idField,path).record;if(stable(prior)===stable(record)){this.canonicalCollectionVersions.set(path,current.versionToken);continue;}}const yaml=this.serializeCanonicalDocument({canonical:{moduleName:module,entityFolder:entity,entityId:id,lastModifiedUtc:now},record});const result=await this.writeCanonicalYaml(path,yaml,expected,record);if(!result.success){if(result.conflictDetected)throw new Error(`Record '${id}' changed in storage. Reload the latest data before saving.`);throw new Error(`Could not save canonical ${entity} record '${id}'.`);}this.canonicalCollectionVersions.set(path,result.newVersionToken);}
        // Bulk writes are upserts, not implicit collection replacement.
        this.lastSavedUtc=now;return now;
    },
    async listCanonicalYaml(folderPrefix = "") {
        const base=folderPrefix?folderPrefix.replace(/\/$/,"")+"/":"";
        if(!this.canonicalStorageReady())
            throw new Error("Connect your Local Folder or Google Drive in Data Source Settings before listing canonical YAML files.");
        const out=[];
        const root=await this.userDataDirectory(false);
        if(!root)return out;
        if(base){
            // For a known collection, inspect only UserData/<module>/<entity>.
            // The old recursive walk traversed unrelated modules and monthly folders
            // before filtering, so even an empty collection could take seconds.
            let directory=root;
            for(const segment of base.split("/").filter(Boolean)){
                directory=await this.childDirectory(directory,segment,false);
                if(!directory)return out;
            }
            for await(const [name,entry] of directory.entries())
                if(entry.kind==="file"&&name.toLowerCase().endsWith(".yaml"))out.push(base+name);
            return out.sort();
        }
        const walk=async(dir,prefix)=>{
            for await(const [name,entry] of dir.entries()){
                const path=prefix+name;
                if(entry.kind==="directory")await walk(entry,path+"/");
                else if(name.toLowerCase().endsWith(".yaml"))out.push(path);
            }
        };
        await walk(root,"");
        return out.sort();
    },

    getRecordMonth(fileName, item) {
        const stamp = fileName === "resume-analysis.yaml" ? item.createdAt
            : fileName === "exam-library.yaml" ? item.addedUtc
            : fileName === "applied-jobs.yaml" ? item.recordedAt
            : fileName === "finance-records.yaml" ? item.transactionDate
            : fileName === "medical-records.yaml" ? item.recordedDate
            : item.completedUtc;
        const parsed = stamp ? new Date(stamp) : new Date();
        return Number.isNaN(parsed.valueOf()) ? new Date().toISOString().slice(0, 7) : parsed.toISOString().slice(0, 7);
    },

    async map() {
        if (!this.isSupported()) throw new Error("A local data source is not available in this browser. Connect Google Drive or use a browser that supports local data sources.");
        if (!this.accountId) throw new Error("Sign in before choosing a local data source.");
        const previousHandle = this.handle, previousProvider = this.provider;
        const saved = await this.handleRecord(this.accountId, "readonly");
        let handle;
        const savedLocalHandle = saved?.localHandle || (saved?.provider === "local" ? saved.handle : null);
        if (savedLocalHandle) {
            // A selected folder is fixed. Re-authorize that same handle; never
            // open the picker again and silently switch the account to another folder.
            handle = savedLocalHandle;
            this.handle = handle;
            this.provider = "local";
            let permission = "prompt";
            try { permission = await handle.queryPermission({ mode: "readwrite" }); } catch { /* request below */ }
            if (permission !== "granted") {
                try { permission = await handle.requestPermission({ mode: "readwrite" }); } catch { permission = "denied"; }
            }
            this.permissionGranted = permission === "granted" && await this.probeReadAccess(handle);
            if (!this.permissionGranted)
                throw new Error("Access to the saved local folder was not restored. Use Choose a different data source to clear its browser mapping, then select a new location.");
        } else if (saved?.provider) {
            handle = await window.showDirectoryPicker({ id: "professionalhub-yaml-storage", mode: "readwrite" });
            this.handle = handle;
            this.provider = "local";
            this.permissionGranted = await this.probeReadAccess(handle);
            if (!this.permissionGranted) throw new Error("The selected location could not be opened. Allow access and try again.");
        } else {
            handle = await window.showDirectoryPicker({ id: "professionalhub-yaml-storage", mode: "readwrite" });
            this.handle = handle;
            this.provider = "local";
            window.professionalHub.googleDrive?.clear();
            this.permissionGranted = await this.probeReadAccess(handle);
            if (!this.permissionGranted) throw new Error("The selected location could not be opened. Allow access and try again.");
        }
        if (previousHandle !== handle || previousProvider !== "local") this.canonicalMigrationCompleted.clear();
        await this.handleRecord(this.accountId, "readwrite", { ...saved, accountId: this.accountId, provider: "local", handle, localHandle: handle, savedAtUtc: new Date().toISOString() });
        const accountRoot = await this.accountRoot(true);
        const config = await this.childDirectory(accountRoot, "Configuration", true);
        const data = await this.childDirectory(accountRoot, "UserData", true);
        await this.childDirectory(data, new Date().toISOString().slice(0, 7), true);
        await this.writeYamlInDirectory(config, "storage-provider.yaml", { provider: "local", mappedUtc: new Date().toISOString() });
        window.professionalHub.browserState?.resetCache?.();
        return this.status();
    },

    async connectGoogleDrive(clientId, signedInSubject, signedInEmail = "", silentRefresh = false) {
        if (!this.accountId) throw new Error("Sign in before connecting Google Drive.");
        if (this.accountId !== signedInSubject) throw new Error("The signed-in Google identity changed. Sign in again before connecting Drive.");
        const previous = { handle: this.handle, provider: this.provider, permissionGranted: this.permissionGranted };
        const root = await window.professionalHub.googleDrive.connect(clientId, signedInSubject, signedInEmail, silentRefresh);
        this.handle = root;
        this.provider = "google-drive";
        this.permissionGranted = true;
        if (previous.handle !== root || previous.provider !== "google-drive") this.canonicalMigrationCompleted.clear();
        try {
            this.reportProgress("Step 4 of 8 · Preparing ProfessionalHub/Accounts/…", 48);
            const accounts = await this.childDirectory(root, "Accounts", true);
            this.reportProgress("Step 5 of 8 · Preparing your account folder…", 58);
            const accountName = await this.accountDirectoryName();
            const accountRoot = await this.childDirectory(accounts, accountName, true);
            this.reportProgress("Step 6 of 8 · Preparing Configuration/…", 68);
            const config = await this.childDirectory(accountRoot, "Configuration", true);
            this.reportProgress("Step 7 of 8 · Preparing UserData/ and this month’s folder…", 78);
            const data = await this.childDirectory(accountRoot, "UserData", true);
            await this.childDirectory(data, new Date().toISOString().slice(0, 7), true);
            this.reportProgress("Step 8 of 8 · Writing Configuration/storage-provider.yaml…", 88);
            await this.writeYamlInDirectory(config, "storage-provider.yaml", { provider: "google-drive", connectedUtc: new Date().toISOString() });
            this.reportProgress("Drive folders are ready; saving this browser’s mapping…", 89);
            const priorMapping = await this.handleRecord(this.accountId, "readonly");
            await this.handleRecord(this.accountId, "readwrite", { ...priorMapping, accountId: this.accountId, provider: "google-drive", driveFolderId: root.id, localHandle: priorMapping?.localHandle || (priorMapping?.provider === "local" ? priorMapping.handle : null), savedAtUtc: new Date().toISOString() });
            window.professionalHub.browserState?.resetCache?.();
            this.reportProgress("Drive mapping saved; loading your saved data…", 90);
            const connectedStatus = await this.status();
            this.notifyAuthorizationRestored();
            return connectedStatus;
        } catch (error) {
            this.handle = previous.handle;
            this.provider = previous.provider;
            this.permissionGranted = previous.permissionGranted;
            throw error;
        }
    },

    async probeReadAccess(handle) {
        try {
            // Reading the root distinguishes a live but empty directory from a
            // directory that was removed outside the browser.
            await handle.entries().next();
        } catch (error) {
            if (error?.name === "NotFoundError" || error?.name === "NotAllowedError" || error?.name === "SecurityError") return false;
            throw error;
        }
        try {
            const file = await handle.getFileHandle("storage-config.yaml");
            await file.getFile();
            return true;
        } catch (error) {
            // A missing config file still proves directory read access: the browser
            // let us inspect the live root and reported only that this entry is absent.
            if (error?.name === "NotFoundError") return true;
            if (error?.name === "NotAllowedError" || error?.name === "SecurityError") return false;
            throw error;
        }
    },

    async status() {
        return {
            supported: this.isSupported() || !!window.professionalHub.googleDrive,
            localFolderSupported: this.isSupported(),
            mapped: !!this.handle,
            permissionGranted: !!this.handle && (this.provider === "google-drive"
                ? !!window.professionalHub.googleDrive?.accessToken && Date.now() < window.professionalHub.googleDrive.expiresAt
                : this.permissionGranted),
            provider: this.provider,
            folderName: this.handle?.name || "",
            lastSavedUtc: this.lastSavedUtc || ""
        };
    },

    async hasPermission(request) {
        if (!this.handle) return false;
        if (this.provider === "google-drive")
            return await window.professionalHub.googleDrive?.ensureAccess?.() === true;
        if (request && this.permissionGranted) return true;

        // Reads can use an already-restored read grant without prompting. Writes
        // require read/write permission and may request it only from a user action.
        if (!request) return await this.probeReadAccess(this.handle);

        let permission = "prompt";
        try { permission = await this.handle.queryPermission({ mode: "readwrite" }); }
        catch { /* Older browsers may not expose the Permissions API for this handle. */ }

        if (permission !== "granted") {
            try { permission = await this.handle.requestPermission({ mode: "readwrite" }); }
            catch { permission = "denied"; }
        }

        this.permissionGranted = permission === "granted"
            && await this.probeReadAccess(this.handle);
        return this.permissionGranted;
    },

    requireRoot: async function (request) {
        if (!this.handle) throw new Error("Choose a Data Source in Settings to continue.");
        if (!(await this.hasPermission(!!request))) throw new Error(this.provider === "google-drive"
            ? "Google Drive needs a fresh authorization. Reconnect it in Data Source Settings."
            : "This local data source needs permission. Reconnect it in Data Source Settings.");
        // All app-owned data lives below Accounts/<stable-subject-hash>. This
        // prevents two authenticated users who select the same physical folder
        // from reading or overwriting each other's configuration and records.
        try {
            return await this.accountRoot(true);
        } catch (error) {
            // The browser stores only the Drive root ID. If that folder was
            // removed/replaced in Drive, recover it by name and replace the
            // stale ID rather than leaving every read and background write broken.
            if (this.provider !== "google-drive" || error?.status !== 404) throw error;
            const root = await window.professionalHub.googleDrive.recoverRoot();
            this.handle = root;
            const existing = await this.handleRecord(this.accountId, "readonly");
            await this.handleRecord(this.accountId, "readwrite", {
                ...existing,
                accountId: this.accountId,
                provider: "google-drive",
                driveFolderId: root.id,
                savedAtUtc: new Date().toISOString()
            });
            return await this.accountRoot(true);
        }
    },

    async readYaml(fileName, skipFeatureCheck = false) {
        this.validateName(fileName);
        if (!skipFeatureCheck && fileName !== "storage-config.yaml" && !(await this.isFeatureEnabled(fileName))) return null;
        if(this.canonicalStates[fileName]){await this.ensureCanonicalMigration(fileName);const record=await this.readCanonicalState(fileName);return record==null?null:JSON.stringify(record);}
        if(this.canonicalCollections[fileName]){await this.ensureCanonicalMigration(fileName);return JSON.stringify(await this.readCanonicalCollection(fileName));}
        if (this.monthlyFiles.has(fileName)) {
            const userData = await this.userDataDirectory(false);
            if (!userData) return "[]";
            const rows = [];
            for await (const [name, entry] of userData.entries()) {
                if (entry.kind !== "directory" || !/^\d{4}-(0[1-9]|1[0-2])$/.test(name)) continue;
                try {
                    const text = await (await (await entry.getFileHandle(fileName)).getFile()).text();
                    const parsed = window.professionalHub.yaml.parse(text);
                    if (Array.isArray(parsed)) rows.push(...parsed);
                } catch (error) { if (error?.name !== "NotFoundError") throw error; }
            }
            return JSON.stringify(rows);
        }
        const directory = await this.getDirectoryForFile(fileName, false);
        if (!directory) return null;
        try {
            const file = await (await directory.getFileHandle(fileName)).getFile();
            if (!file.size) return null;
            const parsed = window.professionalHub.yaml.parse(await file.text());
            if (fileName === "storage-config.yaml") this.invalidateFeatureConfig(parsed);
            return JSON.stringify(parsed);
        } catch (error) {
            if (error?.name === "NotFoundError") return null;
            throw error;
        }
    },

    async writeYaml(fileName, json, skipFeatureCheck) {
        this.validateName(fileName);
        const value = JSON.parse(json);
        if (!skipFeatureCheck && fileName !== "storage-config.yaml" && !(await this.isFeatureEnabled(fileName)))
            throw new Error("This feature is turned off. Enable it in Data Source Settings and apply your choices.");
        if(this.canonicalStates[fileName]){await this.ensureCanonicalMigration(fileName);const saved=await this.writeCanonicalState(fileName,value);if(fileName==="storage-config.yaml")this.invalidateFeatureConfig(value);return saved;}
        if(this.canonicalCollections[fileName]){
            await this.ensureCanonicalMigration(fileName);
            await this.writeCanonicalCollection(fileName,value);
            if(fileName==="storage-config.yaml")this.invalidateFeatureConfig(value);
            return this.lastSavedUtc;
        }
        if (this.monthlyFiles.has(fileName) && Array.isArray(value)) {
            const groups = new Map();
            for (const item of value) {
                const key = this.getRecordMonth(fileName, item || {});
                if (!groups.has(key)) groups.set(key, []);
                groups.get(key).push(item);
            }
            const userData = await this.userDataDirectory(true);
            for await (const [name, entry] of userData.entries()) {
                if (entry.kind === "directory" && /^\d{4}-(0[1-9]|1[0-2])$/.test(name) && !groups.has(name)) groups.set(name, []);
            }
            for (const [month, records] of groups) {
                const directory = await this.childDirectory(userData, month, true);
                await this.writeYamlInDirectory(directory, fileName, records);
            }
        } else {
            const directory = await this.getDirectoryForFile(fileName, true);
            await this.writeYamlInDirectory(directory, fileName, value);
        }
        if (fileName === "storage-config.yaml") this.invalidateFeatureConfig(value);
        this.lastSavedUtc = new Date().toISOString();
        return this.lastSavedUtc;
    },

    async readMonthYaml(fileName, yearMonth) {
        this.validateName(fileName);
        if (!(await this.isFeatureEnabled(fileName))) return null;
        if(this.canonicalCollections[fileName]){
            await this.ensureCanonicalMigration(fileName);
            const months=await this.readCanonicalMonthIndex(fileName);
            const ids=(Array.isArray(months[yearMonth])?months[yearMonth]:[]).map(String);
            const records=[];
            for(let offset=0;offset<ids.length;offset+=12){
                const batch=await Promise.all(ids.slice(offset,offset+12).map(id=>this.readCanonicalCollectionItem(fileName,id)));
                records.push(...batch.filter(Boolean));
            }
            return JSON.stringify(records);
        }
        const directory = await this.getDirectoryForFile(fileName, false, yearMonth);
        if (!directory) return "[]";
        try { return JSON.stringify(window.professionalHub.yaml.parse(await (await (await directory.getFileHandle(fileName)).getFile()).text())); }
        catch (error) { if (error?.name === "NotFoundError") return "[]"; throw error; }
    },

    async writeMonthYaml(fileName, yearMonth, json) {
        this.validateName(fileName);
        const value = JSON.parse(json);
        if (!(await this.isFeatureEnabled(fileName))) throw new Error("This feature is turned off in Data Source Settings.");
        if(this.canonicalCollections[fileName]){
            await this.ensureCanonicalMigration(fileName);
            const incoming=Array.isArray(value)?value:[];
            for(const record of incoming)await this.writeCanonicalCollectionItem(fileName,record);
            this.lastSavedUtc=new Date().toISOString();
            return this.lastSavedUtc;
        }
        const directory = await this.getDirectoryForFile(fileName, true, yearMonth);
        await this.writeYamlInDirectory(directory, fileName, value);
        this.lastSavedUtc = new Date().toISOString();
        return this.lastSavedUtc;
    },

    async listYamlFiles() {
        if (!this.handle) return (await this.listCanonicalYaml()).map(path => `UserData/${path}`).sort();
        const root = await this.requireRoot(false);
        const names = [];
        for await (const [configName, configEntry] of root.entries()) {
            if (configEntry.kind !== "directory") continue;
            if (configName === "Configuration") {
                for await (const [name, entry] of configEntry.entries()) if (entry.kind === "file" && name.toLowerCase().endsWith(".yaml")) names.push(`Configuration/${name}`);
            }
            if (configName === "UserData") {
                const visit = async (directory, path) => {
                    for await (const [name, entry] of directory.entries()) {
                        const relative = `${path}/${name}`;
                        if (entry.kind === "file" && name.toLowerCase().endsWith(".yaml")) names.push(relative);
                        else if (entry.kind === "directory") await visit(entry, relative);
                    }
                };
                await visit(configEntry, "UserData");
            }
        }
        return names.sort();
    },


    async isFeatureEnabled(fileName) {
        const groups = {
            "resume-analysis.yaml": "Resume analysis and preferences",
            "candidate-profile.yaml": "Resume analysis and preferences",
            "resume-preferences.yaml": "Resume analysis and preferences",
            "exam-library.yaml": "Exam library, attempts and certificates",
            "exam-attempts.yaml": "Exam library, attempts and certificates",
            "exam-certificates.yaml": "Exam library, attempts and certificates",
            "job-search-settings.yaml": "Job search settings and cache",
            "job-cache-settings.yaml": "Job search settings and cache",
            "job-search-cache-settings.yaml": "Job search settings and cache",
            "job-search-cache.yaml": "Job search settings and cache",
            "applied-jobs.yaml": "Applied jobs and tailored resumes",
            "provider-configuration.yaml": "Provider configuration",
            "publishing-configuration.yaml": "Provider configuration",
            "agent-settings.yaml": "AI assistant connection",
            "site-activity.yaml": "Site activity",
            "user-preferences.yaml": "Appearance and theme",
            "people-directory.yaml": "People directory and personal vault",
            "personal-vault.yaml": "People directory and personal vault",
            "career-documents.yaml": "People directory and personal vault",
            "vault-audit.yaml": "People directory and personal vault",
            "vault-reminder-state.yaml": "People directory and personal vault",
            "quick-capture.yaml": "Running notes and quick capture",
            "prescriptions.yaml": "Doctor visits and medical reports",
            "sticky-reminders.yaml": "Sticky notes and reminders",
            "scheduled-exams.yaml": "Exam library, attempts and certificates",
            "household-stock.yaml": "Household stock and low-stock reminders",
            "communication-settings.yaml": "Communications and publishing",
            "finance-records.yaml": "Income and expenditure",
            "finance-contributors.yaml": "Income and expenditure",
            "medical-records.yaml": "Doctor visits and medical reports",
            "medical-family-members.yaml": "Doctor visits and medical reports"
        };

        const group = groups[fileName];
        if (!group) return true;

        const config = await this.loadFeatureConfig();

        // Missing configuration means no features have been disabled.
        return config?.features?.[group] !== false;
    },


    invalidateFeatureConfig(config) {
        this.featureConfigCache = config ?? null;
        this.featureConfigCacheExpiresAt = config === undefined ? 0 : Date.now() + 30000;
        this.featureConfigLoadTask = null;
    },

    async loadFeatureConfig() {
        if (this.featureConfigCacheExpiresAt > Date.now()) return this.featureConfigCache;
        if (this.canonicalStates["storage-config.yaml"]) {
            const record=await this.readCanonicalState("storage-config.yaml");
            this.featureConfigCache=record??null;
            this.featureConfigCacheExpiresAt=Date.now()+30000;
            return this.featureConfigCache;
        }
        if(!this.handle){this.featureConfigCache=null;this.featureConfigCacheExpiresAt=Date.now()+30000;return null;}
        if (this.featureConfigLoadTask) return this.featureConfigLoadTask;
        this.featureConfigLoadTask = (async () => {
            const root = await this.requireRoot(false);
            const configDir = await this.childDirectory(root, "Configuration", false);
            if (!configDir) return null;
            try { return window.professionalHub.yaml.parse(await (await (await configDir.getFileHandle("storage-config.yaml")).getFile()).text()); }
            catch (error) { if (error?.name === "NotFoundError") return null; throw error; }
        })();
        try {
            const config = await this.featureConfigLoadTask;
            this.featureConfigCache = config;
            this.featureConfigCacheExpiresAt = Date.now() + 30000;
            return config;
        } finally { this.featureConfigLoadTask = null; }
    },

    validateName(fileName) {
        if (!/^[a-z0-9][a-z0-9._-]*\.yaml$/i.test(fileName))
            throw new Error("This item cannot be saved to the selected Data Source. Check your feature settings and try again.");
    }
};



