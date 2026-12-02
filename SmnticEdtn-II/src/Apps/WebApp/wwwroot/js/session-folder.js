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
        } catch (error) { db.close(); throw error; }
    },

    async activate(accountId, googleClientId = "", signedInEmail = "") {
        if (!accountId) { this.clearActive(); return this.status(); }
        if (this.accountId === accountId && this.activationTask) return this.activationTask;
        if (this.accountId === accountId && this.activated) return this.status();
        this.handle = null;
        this.permissionGranted = false;
        this.provider = "";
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
                    this.permissionGranted = this.handle ? await this.probeReadAccess(this.handle) : false;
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

    clearActive() { this.handle = null; this.accountId = null; this.activated = false; this.activationTask = null; this.permissionGranted = false; this.provider = ""; this.invalidateFeatureConfig(); window.professionalHub.googleDrive?.clear(); window.professionalHub.googleDrive?.clearSessionToken?.(); },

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

    configurationFiles: new Set(["storage-config.yaml", "storage-provider.yaml", "provider-configuration.yaml", "agent-settings.yaml", "job-search-settings.yaml", "job-cache-settings.yaml", "job-search-cache.yaml", "resume-preferences.yaml", "publishing-configuration.yaml", "user-preferences.yaml", "background-tasks.yaml", "missed-reminder-history.yaml", "browser-preferences.yaml", "weather-preferences.yaml", "notification-deduplication.yaml", "browser-storage-migration.yaml", "browser-storage-recovery.yaml", "browser-storage-other.yaml"]),
    userConfigurationFiles: new Set(["financial-year.yaml", "finance-contributors.yaml", "medical-family-members.yaml", "spreadsheet-import-templates.yaml", "spreadsheet-template-mappers.yaml"]),
    profileFiles: new Set(["candidate-profile.yaml"]),
    workspaceFiles: new Set(["people-directory.yaml", "personal-vault.yaml", "vault-audit.yaml", "vault-reminder-state.yaml", "vault-media.yaml", "quick-capture.yaml", "prescriptions.yaml", "sticky-reminders.yaml", "scheduled-exams.yaml", "household-stock.yaml", "communication-settings.yaml"]),
    activityFiles: new Set(["site-activity.yaml"]),
    monthlyFiles: new Set(["resume-analysis.yaml", "exam-library.yaml", "exam-attempts.yaml", "exam-certificates.yaml", "applied-jobs.yaml", "finance-records.yaml", "medical-records.yaml"]),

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

    async writeYamlInDirectory(directory, fileName, value) {
        const file = await directory.getFileHandle(fileName, { create: true });
        const writable = await file.createWritable();
        await writable.write(window.professionalHub.yaml.stringify(value) + "\n");
        await writable.close();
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
        if (this.permissionGranted) return true;
        // Probe directory access directly rather than calling queryPermission or
        // requestPermission. Visual Studio's Chromium debugging path can throw an
        // Illegal invocation from the Permissions API for restored directory handles.
        this.permissionGranted = await this.probeReadAccess(this.handle);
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
            // Older settings application versions initialized this list as an
            // empty object. Treat that specific legacy shape as an empty list.
            if (fileName === "medical-family-members.yaml" && parsed && !Array.isArray(parsed)
                && typeof parsed === "object" && Object.keys(parsed).length === 0) return "[]";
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
        const directory = await this.getDirectoryForFile(fileName, false, yearMonth);
        if (!directory) return "[]";
        try { return JSON.stringify(window.professionalHub.yaml.parse(await (await (await directory.getFileHandle(fileName)).getFile()).text())); }
        catch (error) { if (error?.name === "NotFoundError") return "[]"; throw error; }
    },

    async writeMonthYaml(fileName, yearMonth, json) {
        this.validateName(fileName);
        const value = JSON.parse(json);
        if (!(await this.isFeatureEnabled(fileName))) throw new Error("This feature is turned off in Data Source Settings.");
        const directory = await this.getDirectoryForFile(fileName, true, yearMonth);
        await this.writeYamlInDirectory(directory, fileName, value);
        this.lastSavedUtc = new Date().toISOString();
        return this.lastSavedUtc;
    },

    async listYamlFiles() {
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
