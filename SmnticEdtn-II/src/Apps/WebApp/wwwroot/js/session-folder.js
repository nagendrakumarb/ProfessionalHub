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
        } catch (error) { this.resetCanonicalDb(db); throw error; }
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

    clearActive() { this.handle = null; this.accountId = null; this.activated = false; this.activationTask = null; this.permissionGranted = false; this.provider = ""; this.canonicalDrivePageTokens.clear(); this.canonicalLocalMetadataCache.clear(); this.invalidateFeatureConfig(); window.professionalHub.googleDrive?.clear(); window.professionalHub.googleDrive?.clearSessionToken?.(); },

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
    workspaceFiles: new Set(["people-directory.yaml", "personal-vault.yaml", "career-documents.yaml", "vault-audit.yaml", "vault-reminder-state.yaml", "vault-media.yaml", "quick-capture.yaml", "prescriptions.yaml", "sticky-reminders.yaml", "scheduled-exams.yaml", "household-stock.yaml", "communication-settings.yaml"]),
    activityFiles: new Set(["site-activity.yaml"]),
    monthlyFiles: new Set(["resume-analysis.yaml", "exam-library.yaml", "exam-attempts.yaml", "exam-certificates.yaml", "applied-jobs.yaml", "finance-records.yaml", "medical-records.yaml"]),
    canonicalCollections: {
        "people-directory.yaml": ["Directory","People","id"], "personal-vault.yaml": ["Vault","Entries","id"], "vault-audit.yaml": ["Vault","Audit","auditId"], "vault-media.yaml": ["Vault","Media","key"],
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
    canonicalDbConnection: null,
    canonicalDbPromise: null,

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

    canonicalPath(relativePath) {
        const parts = String(relativePath || "").split("/");
        if (parts.length < 3 || !parts.at(-1)?.endsWith(".yaml") || parts.some(x => !/^(?:[A-Za-z0-9._~-]|%[0-9A-Fa-f]{2})+$/.test(x) || x === "." || x === ".."))
            throw new Error("Invalid canonical YAML path.");
        return parts;
    },
    canonicalStorageReady() { return typeof indexedDB !== "undefined" || typeof localStorage !== "undefined" || !!this.handle; },
    async canonicalKey(relativePath) {
        const owner = this.accountId || "anonymous";
        const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(owner));
        const id = Array.from(new Uint8Array(digest), x => x.toString(16).padStart(2, "0")).join("");
        return `${id}/${relativePath}`;
    },
    canonicalIdSegment(id) { return encodeURIComponent(String(id)).replace(/[!'()*]/g, c => `%${c.charCodeAt(0).toString(16).toUpperCase()}`) || "empty"; },
    canonicalLocalIndexKey(scopedPrefix) { return `ph-canonical-index:${scopedPrefix}`; },
    async readCanonicalLocalIndex(relativePrefix) {
        const scopedPrefix=await this.canonicalKey(relativePrefix);
        try {
            const paths=JSON.parse(localStorage.getItem(this.canonicalLocalIndexKey(scopedPrefix))||"[]");
            return Array.isArray(paths)?paths.filter(x=>typeof x==="string"&&x.endsWith(".yaml")):[];
        } catch { return []; }
    },
    async updateCanonicalLocalIndex(relativePath, add) {
        const scopedPath=await this.canonicalKey(relativePath),slash=scopedPath.lastIndexOf("/");
        if(slash<0)return;
        const prefix=scopedPath.slice(0,slash+1),indexKey=this.canonicalLocalIndexKey(prefix);
        let paths=[];
        try { const current=JSON.parse(localStorage.getItem(indexKey)||"[]");if(Array.isArray(current))paths=current.filter(x=>typeof x==="string"); } catch { }
        const next=new Set(paths);
        if(add)next.add(scopedPath);else next.delete(scopedPath);
        localStorage.setItem(indexKey,JSON.stringify([...next].sort()));
    },

    async canonicalDb() {
        if (this.canonicalDbConnection) return this.canonicalDbConnection;
        if (this.canonicalDbPromise) return this.canonicalDbPromise;
        this.canonicalDbPromise = new Promise((resolve, reject) => {
            const request = indexedDB.open("professionalhub-canonical-vault", 2);
            request.onupgradeneeded = () => {
                const db=request.result,transaction=request.transaction;
                const store=db.objectStoreNames.contains("records")
                    ? transaction.objectStore("records")
                    : db.createObjectStore("records",{keyPath:"key"});
                // Default reads use deterministic primary keys; no secondary index scan is required.
            };
            request.onsuccess = () => {
                const db=request.result;
                db.onversionchange=()=>{
                    db.close();
                    if(this.canonicalDbConnection===db)this.canonicalDbConnection=null;
                    this.canonicalDbPromise=null;
                };
                this.canonicalDbConnection=db;
                resolve(db);
            };
            request.onerror = () => reject(request.error);
        });
        try { return await this.canonicalDbPromise; }
        catch (error) { this.canonicalDbPromise=null; throw error; }
    },
    resetCanonicalDb(db) {
        if (!db || this.canonicalDbConnection===db) {
            try { db?.close(); } catch { }
            this.canonicalDbConnection=null;
            this.canonicalDbPromise=null;
        }
    },
    async canonicalFallbackRead(key) {
        let db;
        try {
            db = await this.canonicalDb();
        } catch { try { return JSON.parse(localStorage.getItem(`ph-canonical:${key}`) || "null"); } catch { return null; } }
        try { return await new Promise((resolve, reject) => { const tx=db.transaction("records","readonly"), req=tx.objectStore("records").get(key); req.onsuccess=()=>resolve(req.result||null); req.onerror=()=>reject(req.error); tx.onerror=()=>reject(tx.error); }); }
        catch (error) { this.resetCanonicalDb(db); throw error; }
    },
    async readCanonicalYaml(relativePath) {
        const parts=this.canonicalPath(relativePath);
        if (!this.handle) {
            const entry=await this.canonicalFallbackRead(await this.canonicalKey(relativePath));
            if(!entry){this.canonicalCollectionVersions.delete(relativePath);return null;}
            const result={yaml:entry.yaml,versionToken:entry.version};
            this.canonicalCollectionVersions.set(relativePath,result.versionToken);
            return result;
        }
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
    async writeCanonicalYaml(relativePath, yaml, expectedVersion = null) {
        const previous = await this.readCanonicalYaml(relativePath);
        const result = await this.writeCanonicalYamlRaw(relativePath, yaml, expectedVersion);
        if (result?.success) await this.updateCanonicalMonthIndexForPath(relativePath, previous?.yaml ?? null, yaml);
        return result;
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
            const yaml=window.professionalHub.yaml.stringify({canonical:{moduleName:"Indexes",entityFolder:"Monthly",entityId:id,lastModifiedUtc:now},months});
            const result=await this.writeCanonicalYaml(path,yaml,current?.versionToken??null);
            if(result?.success)return;
            if(!result?.conflictDetected)throw new Error(`Could not update the monthly index for '${fileName}'.`);
        }
        throw new Error(`The monthly index for '${fileName}' is busy in another tab. Retry the operation.`);
    },

    async updateCanonicalMonthIndexForPath(relativePath, previousYaml, nextYaml) {
        const path=String(relativePath||"");
        let fileName=null,config=null;
        for(const [candidate,entry] of Object.entries(this.canonicalCollections)) {
            if(!this.monthlyFiles.has(candidate))continue;
            const prefix=`${entry[0]}/${entry[1]}/`;
            if(path.startsWith(prefix)&&path.endsWith(".yaml")){fileName=candidate;config=entry;break;}
        }
        if(!fileName||!config)return;
        const parseRecord=yaml=>{
            if(!yaml)return null;
            try{const payload=window.professionalHub.yaml.parse(yaml);return payload?.record??payload;}catch{return null;}
        };
        const prior=parseRecord(previousYaml),next=parseRecord(nextYaml);
        const id=String(next?.[config[2]]??prior?.[config[2]]??"");
        if(!id)return;
        const previousMonth=prior?this.getRecordMonth(fileName,prior):null;
        const nextMonth=next?this.getRecordMonth(fileName,next):null;
        const months=await this.readCanonicalMonthIndex(fileName);
        if(previousMonth&&previousMonth!==nextMonth&&Array.isArray(months[previousMonth]))
            months[previousMonth]=months[previousMonth].filter(value=>String(value)!==id);
        if(nextMonth){
            const ids=Array.isArray(months[nextMonth])?months[nextMonth].map(String):[];
            if(!ids.includes(id))ids.push(id);
            months[nextMonth]=ids;
        }
        for(const key of Object.keys(months))if(!Array.isArray(months[key])||months[key].length===0)delete months[key];
        await this.writeCanonicalMonthIndex(fileName,months);
    },

    async writeCanonicalYamlRaw(relativePath, yaml, expectedVersion = null) {
        const parts=this.canonicalPath(relativePath);
        if (!this.handle) {
            const key=await this.canonicalKey(relativePath), version=crypto.randomUUID();let db;
            try {
                db=await this.canonicalDb();
            } catch {
                const commit=async()=>{const storageKey=`ph-canonical:${key}`;let current=null;try{current=JSON.parse(localStorage.getItem(storageKey)||"null");}catch{}if((expectedVersion===null&&current)||(expectedVersion!==null&&current?.version!==expectedVersion))return {success:false,conflictDetected:true,newVersionToken:current?.version||null};const modified=Date.now(),slash=key.lastIndexOf("/");localStorage.setItem(storageKey,JSON.stringify({key,yaml,version}));localStorage.setItem("ph-canonical-meta:"+key,JSON.stringify({key,version,modified,prefix:slash>=0?key.slice(0,slash+1):""}));await this.updateCanonicalLocalIndex(relativePath,true);return {success:true,conflictDetected:false,newVersionToken:version};};
                const result=window.navigator?.locks?.request?await window.navigator.locks.request(`ph-canonical:${key}`,{mode:"exclusive"},commit):commit();
                if(result?.success)this.canonicalCollectionVersions.set(relativePath,result.newVersionToken);
                return result;
            }
            try {
                const result=await new Promise((resolve,reject)=>{const tx=db.transaction("records","readwrite"), store=tx.objectStore("records"), get=store.get(key);let result;get.onsuccess=()=>{const current=get.result||null;if((expectedVersion===null&&current)||(expectedVersion!==null&&current?.version!==expectedVersion)){result={success:false,conflictDetected:true,newVersionToken:current?.version||null};return;}const slash=key.lastIndexOf("/"),match=String(yaml).match(/lastModifiedUtc:\s*["']?([^"'\r\n]+)["']?/i),modified=Date.parse(match?.[1]?.trim()||"")||Date.now();store.put({key,yaml,version,prefix:slash>=0?key.slice(0,slash+1):"",modified});result={success:true,conflictDetected:false,newVersionToken:version};};get.onerror=()=>reject(get.error);tx.oncomplete=()=>resolve(result);tx.onerror=()=>reject(tx.error);});
                if(result?.success)this.canonicalCollectionVersions.set(relativePath,result.newVersionToken);
                return result;
            }
            catch(error){this.resetCanonicalDb(db);throw error;}
        }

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
            const writable=this.provider==="google-drive"?await handle.createWritable({expectedVersion}):await handle.createWritable();
            await writable.write(yaml.endsWith("\n")?yaml:`${yaml}\n`); await writable.close();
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
    async deleteCanonicalYaml(relativePath, expectedVersion = null) {
        let deletedYaml=null;
        const commit=async()=>{
            const current=await this.readCanonicalYaml(relativePath);
            if(!current)return;
            if(expectedVersion!==null&&current.versionToken!==expectedVersion)throw new Error("This canonical record changed after checkout. Reload before deleting it.");
            deletedYaml=current.yaml;
            if(!this.handle){const key=await this.canonicalKey(relativePath);let db;try{db=await this.canonicalDb();await new Promise((resolve,reject)=>{const tx=db.transaction("records","readwrite");tx.objectStore("records").delete(key);tx.oncomplete=resolve;tx.onerror=()=>reject(tx.error);});}catch(error){this.resetCanonicalDb(db);localStorage.removeItem(`ph-canonical:${key}`);localStorage.removeItem("ph-canonical-meta:"+key);await this.updateCanonicalLocalIndex(relativePath,false);}this.canonicalCollectionVersions.delete(relativePath);return;}
            const parts=this.canonicalPath(relativePath);let directory=await this.userDataDirectory(false);for(const segment of parts.slice(0,-1))directory=await this.childDirectory(directory,segment,false);if(directory)await directory.removeEntry(parts.at(-1));
            this.invalidateCanonicalMetadata(relativePath);
            this.canonicalCollectionVersions.delete(relativePath);
        };
        const lockKey=await this.canonicalKey(relativePath);
        const result=window.navigator?.locks?.request
            ? await window.navigator.locks.request(`ph-canonical:${lockKey}`,{mode:"exclusive"},commit)
            : await commit();
        if(deletedYaml)await this.updateCanonicalMonthIndexForPath(relativePath,deletedYaml,null);
        return result;
    },
    invalidateCanonicalMetadata(relativePath) {
        const parts = String(relativePath || "").split("/").filter(Boolean);
        if (parts.length < 2) return;
        const prefix = parts.slice(0, 2).join("/");
        this.canonicalLocalMetadataCache.delete(prefix);
        // Drive page tokens encode the sort order at the time they were fetched.
        // A write can move a record to the newest page, so discard every token
        // for that collection before the next scroll request.
        for (const key of this.canonicalDrivePageTokens.keys())
            if (key.startsWith(`${prefix}|`)) this.canonicalDrivePageTokens.delete(key);
    },
    async readCanonicalCollection(fileName) {
        const config=this.canonicalCollections[fileName];if(!config)throw new Error(`No canonical collection is registered for ${fileName}.`);
        const [module,entity]=config,prefix=`${module}/${entity}`,paths=await this.listCanonicalYaml(prefix),records=[];
        // Read in bounded batches: avoid both serial file round-trips and an
        // unbounded Promise.all when a collection contains many records.
        const savedEntries=[];
        for(let offset=0;offset<paths.length;offset+=12)
            savedEntries.push(...await Promise.all(paths.slice(offset,offset+12).map(path=>this.readCanonicalYaml(path))));
        for(let index=0;index<paths.length;index++){
            const path=paths[index],saved=savedEntries[index];if(!saved)continue;
            let payload;try{payload=window.professionalHub.yaml.parse(saved.yaml);}catch{throw new Error(`Canonical record ${path} contains invalid YAML.`);}
            const record=payload?.record??payload,id=payload?.canonical?.entityId??record?.[config[2]];
            if(id==null||!record)throw new Error(`Canonical record ${path} is missing its identity.`);
            if(path!==`${prefix}/${this.canonicalIdSegment(id)}.yaml`)throw new Error(`Canonical record ${path} does not match its deterministic key.`);
            records.push(record);this.canonicalCollectionVersions.set(path,saved.versionToken);
        }
        return records;
    },
    async readCanonicalCollectionPage(fileName, offset = 0, limit = 30, minimumModifiedUtc = "") {
        const config=this.canonicalCollections[fileName];if(!config)throw new Error(`No canonical collection is registered for ${fileName}.`);
        if(!(await this.isFeatureEnabled(fileName)))throw new Error("This feature is turned off in Data Source Settings.");
        const start=Math.max(0,Number(offset)||0),size=Math.max(1,Math.min(100,Number(limit)||30));
        // Local Folder and Google Drive use file metadata for paging. The browser-only
        // fallback uses the IndexedDB metadata index and reads only the selected YAML records.
        if(!this.handle){
            try{
                const [module,entity]=config,prefix=await this.canonicalKey(`${module}/${entity}/`),cutoff=Date.parse(minimumModifiedUtc)||0;
                // Normal page requests use the primary-key range, which works for
                // both old and new records and touches only this entity shelf. The
                // metadata index is reserved for explicit modified-since queries.
                const range=IDBKeyRange.bound(prefix,prefix+"\\uffff");
                const db=await this.canonicalDb();
                const result=await new Promise((resolve,reject)=>{
                    const tx=db.transaction("records","readonly"),store=tx.objectStore("records"),items=[];
                    let total=0,skipped=0;
                    if(!cutoff){
                        const countRequest=store.count(range),cursorRequest=store.openCursor(range,"next");
                        countRequest.onsuccess=()=>total=countRequest.result||0;
                        countRequest.onerror=()=>reject(countRequest.error);
                        cursorRequest.onsuccess=()=>{
                            const cursor=cursorRequest.result;
                            if(!cursor||items.length>=size)return;
                            if(skipped<start){skipped++;cursor.continue();return;}
                            items.push(cursor.value);cursor.continue();
                        };
                        cursorRequest.onerror=()=>reject(cursorRequest.error);
                    }else{
                        const cursorRequest=store.openCursor(range,"next");
                        cursorRequest.onsuccess=()=>{
                            const cursor=cursorRequest.result;
                            if(!cursor)return;
                            if((Number(cursor.value?.modified)||0)>=cutoff){
                                if(skipped<start)skipped++;
                                else if(items.length<size)items.push(cursor.value);
                                total++;
                            }
                            cursor.continue();
                        };
                        cursorRequest.onerror=()=>reject(cursorRequest.error);
                    }
                    tx.oncomplete=()=>resolve({items,total,hasMore:start+items.length<total});
                    tx.onerror=()=>reject(tx.error);
                    tx.onabort=()=>reject(tx.error||new Error("Canonical page read was aborted."));
                });
                    const items=[],versions={};
                    for(const entry of result.items){
                        let payload;try{payload=window.professionalHub.yaml.parse(entry.yaml);}catch{throw new Error(`Canonical record ${entry.key} contains invalid YAML.`);}
                        const record=payload?.record??payload,id=payload?.canonical?.entityId??record?.[config[2]];
                        if(id==null||!record||entry.key!==`${prefix}${this.canonicalIdSegment(id)}.yaml`)throw new Error(`Canonical record ${entry.key} has an invalid identity.`);
                        this.canonicalCollectionVersions.set(entry.key.slice(entry.key.indexOf("/") + 1),entry.version);
                        versions[String(id)]=entry.version;
                        items.push(record);
                    }
                return {...result,items,versions};
            }catch(error){
                if(window.indexedDB&&error?.name!=="SecurityError"&&error?.name!=="NotSupportedError")throw error;
                // localStorage is the last-resort browser store when IndexedDB is
                // blocked. Enumerate its lightweight record keys/metadata, but only
                // parse the YAML payloads selected for this page.
                const [module,entity]=config,prefix=await this.canonicalKey(`${module}/${entity}/`),cutoff=Date.parse(minimumModifiedUtc)||0,entries=[];
                const indexed=await this.readCanonicalLocalIndex(`${module}/${entity}/`);
                for(const key of indexed){
                    let metadata=null;try{metadata=JSON.parse(localStorage.getItem("ph-canonical-meta:"+key)||"null");}catch{}
                    const modified=Number(metadata?.modified)||0;
                    if(!cutoff||modified>=cutoff)entries.push({key,modified});
                }
                entries.sort((a,b)=>b.modified-a.modified||b.key.localeCompare(a.key));
                const selected=entries.slice(start,start+size),items=[],versions={};
                for(let offset=0;offset<selected.length;offset+=8){
                    const batch=await Promise.all(selected.slice(offset,offset+8).map(async entry=>{
                        const stored=await this.canonicalFallbackRead(entry.key);
                        if(!stored)return null;
                        let payload;try{payload=window.professionalHub.yaml.parse(stored.yaml);}catch{throw new Error(`Canonical record ${entry.key} contains invalid YAML.`);}
                        const record=payload?.record??payload,id=payload?.canonical?.entityId??record?.[config[2]];
                        if(id==null||!record||entry.key!==`${prefix}${this.canonicalIdSegment(id)}.yaml`)throw new Error(`Canonical record ${entry.key} has an invalid identity.`);
                        this.canonicalCollectionVersions.set(entry.key.slice(entry.key.indexOf("/") + 1),stored.version);
                        versions[String(id)]=stored.version;
                        return record;
                    }));
                    items.push(...batch.filter(Boolean));
                }
                return {items,total:entries.length,hasMore:start+items.length<entries.length,versions};
            }
        }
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
            for(let offset=0;offset<page.items.length;offset+=8){
                const batch=await Promise.all(page.items.slice(offset,offset+8).map(async ([name])=>{
                    const path=`${prefix}/${name}`;
                    const saved=await this.readCanonicalYaml(path);
                    if(!saved)return null;
                    let payload;try{payload=window.professionalHub.yaml.parse(saved.yaml);}
                    catch{throw new Error(`Canonical record ${path} contains invalid YAML.`);}
                    const record=payload?.record??payload,id=payload?.canonical?.entityId??record?.[config[2]];
                    if(id==null||!record||path!==`${prefix}/${this.canonicalIdSegment(id)}.yaml`)
                        throw new Error(`Canonical record ${path} has an invalid identity.`);
                    this.canonicalCollectionVersions.set(path,saved.versionToken);
                    versions[String(id)]=saved.versionToken;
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
        if (!metadata || metadata.expiresAt <= Date.now()) {
            const entries = [];
            for await (const [name, entry] of directory.entries()) {
                if (entry.kind === "directory" || !name.toLowerCase().endsWith(".yaml")) continue;
                entries.push({ path: `${prefix}/${name}`, modified: 0, handle: entry });
            }
            // File System Access has no directory paging API. Enumerate only the
            // requested shelf, but never open every YAML file just to sort page one.
            // The deterministic key order gives stable paging without payload reads.
            entries.sort((a, b) => a.path.localeCompare(b.path));
            metadata = { entries, expiresAt: Date.now() + 15000 };
            this.canonicalLocalMetadataCache.set(prefix, metadata);
        }
        const cutoff = Date.parse(minimumModifiedUtc) || 0;
        let eligible = metadata.entries;
        if (cutoff) {
            const dated = [];
            for (let offset = 0; offset < eligible.length; offset += 12) {
                const batch = await Promise.all(eligible.slice(offset, offset + 12).map(async entry => {
                    try { const file = await entry.handle?.getFile?.(); return { ...entry, modified: file?.lastModified || 0 }; }
                    catch { return { ...entry, modified: 0 }; }
                }));
                dated.push(...batch);
            }
            eligible = dated.filter(x => x.modified >= cutoff);
        }
        const selected = eligible.slice(start, start + size), items = [], versions = {};
        for (let offset = 0; offset < selected.length; offset += 8) {
            const batch = await Promise.all(selected.slice(offset, offset + 8).map(async entry => {
                const saved = await this.readCanonicalYaml(entry.path);
                if (!saved) return null;
                let payload; try { payload = window.professionalHub.yaml.parse(saved.yaml); }
                catch { throw new Error(`Canonical record ${entry.path} contains invalid YAML.`); }
                const record = payload?.record ?? payload, id = payload?.canonical?.entityId ?? record?.[config[2]];
                if (id == null || !record || entry.path !== `${prefix}/${this.canonicalIdSegment(id)}.yaml`)
                    throw new Error(`Canonical record ${entry.path} has an invalid identity.`);
                this.canonicalCollectionVersions.set(entry.path, saved.versionToken);
                versions[String(id)] = saved.versionToken;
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
        const payload=window.professionalHub.yaml.parse(saved.yaml),record=payload?.record??payload;
        if(payload?.canonical?.entityId&&payload.canonical.entityId!==id)throw new Error(`Canonical settings key mismatch for ${fileName}.`);
        this.canonicalCollectionVersions.set(path,saved.versionToken);return record;
    },
    async writeCanonicalState(fileName, record) {
        const config=this.canonicalStates[fileName];if(!config)throw new Error(`No canonical state is registered for ${fileName}.`);
        const [module,entity,id]=config,path=`${module}/${entity}/${this.canonicalIdSegment(id)}.yaml`,current=await this.readCanonicalYaml(path),known=this.canonicalCollectionVersions.get(path),expected=known??current?.versionToken??null,now=new Date().toISOString();
        if(current&&known&&known!==current.versionToken)throw new Error(`Settings '${fileName}' changed in another window. Reload before saving.`);
        const yaml=window.professionalHub.yaml.stringify({canonical:{moduleName:module,entityFolder:entity,entityId:id,lastModifiedUtc:now},record}),result=await this.writeCanonicalYaml(path,yaml,expected);
        if(!result.success)throw new Error(`Could not save canonical settings '${fileName}'.`);
        this.canonicalCollectionVersions.set(path,result.newVersionToken);this.lastSavedUtc=now;return now;
    },
    async readCanonicalCollectionItem(fileName, id) {
        const config=this.canonicalCollections[fileName];
        if(!config)throw new Error(`No canonical collection is registered for ${fileName}.`);
        if(!(await this.isFeatureEnabled(fileName)))throw new Error("This feature is turned off in Data Source Settings.");
        const [module,entity,idField]=config;
        const path=`${module}/${entity}/${this.canonicalIdSegment(id)}.yaml`;
        const saved=await this.readCanonicalYaml(path);
        if(!saved)return null;
        let payload;
        try{payload=window.professionalHub.yaml.parse(saved.yaml);}catch{throw new Error(`Canonical record ${path} contains invalid YAML.`);}
        const record=payload?.record??payload,recordId=payload?.canonical?.entityId??record?.[idField];
        if(!record||String(recordId)!==String(id)||path!==`${module}/${entity}/${this.canonicalIdSegment(recordId)}.yaml`)
            throw new Error(`Canonical record ${path} has an invalid identity.`);
        this.canonicalCollectionVersions.set(path,saved.versionToken);
        return record;
    },
    async writeCanonicalCollectionItem(fileName, record) {
        const config=this.canonicalCollections[fileName];
        if(!config)throw new Error(`No canonical collection is registered for ${fileName}.`);
        if(!(await this.isFeatureEnabled(fileName)))throw new Error("This feature is turned off in Data Source Settings.");
        const [module,entity,idField]=config,id=record?.[idField];
        if(id==null||String(id).trim()==="")throw new Error(`A ${entity} record is missing its stable ${idField}.`);
        const path=`${module}/${entity}/${this.canonicalIdSegment(id)}.yaml`;
        const current=await this.readCanonicalYaml(path),known=this.canonicalCollectionVersions.get(path);
        const expected=known??current?.versionToken??null;
        if(current&&known&&known!==current.versionToken)throw new Error(`Record '${id}' changed in another window. Reload the latest data before saving.`);
        const stable=value=>Array.isArray(value)?`[${value.map(stable).join(",")}]`:value&&typeof value==="object"?`{${Object.keys(value).sort().map(key=>`${JSON.stringify(key)}:${stable(value[key])}`).join(",")}}`:JSON.stringify(value);
        if(current){
            let payload;try{payload=window.professionalHub.yaml.parse(current.yaml);}catch{payload=null;}
            const prior=payload?.record??payload;
            if(prior&&stable(prior)===stable(record)){this.canonicalCollectionVersions.set(path,current.versionToken);return this.lastSavedUtc;}
        }
        const now=new Date().toISOString();
        const yaml=window.professionalHub.yaml.stringify({canonical:{moduleName:module,entityFolder:entity,entityId:String(id),lastModifiedUtc:now},record});
        const result=await this.writeCanonicalYaml(path,yaml,expected);
        if(!result.success){if(result.conflictDetected)throw new Error(`Record '${id}' changed in storage. Reload the latest data before saving.`);throw new Error(`Could not save canonical ${entity} record '${id}'.`);}
        this.canonicalCollectionVersions.set(path,result.newVersionToken);
        this.lastSavedUtc=now;
        return now;
    },
    async deleteCanonicalCollectionItem(fileName, id) {
        const config=this.canonicalCollections[fileName];
        if(!config)throw new Error(`No canonical collection is registered for ${fileName}.`);
        const [module,entity]=config,path=`${module}/${entity}/${this.canonicalIdSegment(id)}.yaml`;
        const current=await this.readCanonicalYaml(path);
        if(!current)return false;
        const known=this.canonicalCollectionVersions.get(path);
        if(known&&known!==current.versionToken)throw new Error(`Record '${id}' changed in another window. Reload before deleting it.`);
        const result=await this.deleteCanonicalYaml(path,known??current.versionToken);
        this.canonicalCollectionVersions.delete(path);
        return result;
    },
    async writeCanonicalCollection(fileName, records) {
        const config=this.canonicalCollections[fileName];if(!config)throw new Error(`No canonical collection is registered for ${fileName}.`);
        if(!Array.isArray(records))throw new Error("A canonical collection must be an array.");
        const [module,entity,idField]=config,folder=`${module}/${entity}`,existingPaths=await this.listCanonicalYaml(folder),incoming=new Map();
        for(const record of records){const id=record?.[idField];if(id==null||String(id).trim()==="")throw new Error(`A ${entity} record is missing its stable ${idField}.`);const path=`${folder}/${this.canonicalIdSegment(id)}.yaml`;if(incoming.has(path))throw new Error(`Duplicate ${entity} key '${id}' in one save.`);incoming.set(path,{id:String(id),record});}
        const now=new Date().toISOString();
        const stable=value=>Array.isArray(value)?`[${value.map(stable).join(",")}]`:value&&typeof value==="object"?`{${Object.keys(value).sort().map(key=>`${JSON.stringify(key)}:${stable(value[key])}`).join(",")}}`:JSON.stringify(value);
        for(const [path,{id,record}] of incoming){const current=await this.readCanonicalYaml(path),known=this.canonicalCollectionVersions.get(path),expected=known??current?.versionToken??null;if(current&&known&&current.versionToken!==known)throw new Error(`Record '${id}' changed in another window. Reload the latest data before saving.`);if(current){let payload;try{payload=window.professionalHub.yaml.parse(current.yaml);}catch{payload=null;}const prior=payload?.record??payload;if(prior&&stable(prior)===stable(record)){this.canonicalCollectionVersions.set(path,current.versionToken);continue;}}const yaml=window.professionalHub.yaml.stringify({canonical:{moduleName:module,entityFolder:entity,entityId:id,lastModifiedUtc:now},record});const result=await this.writeCanonicalYaml(path,yaml,expected);if(!result.success){if(result.conflictDetected)throw new Error(`Record '${id}' changed in storage. Reload the latest data before saving.`);throw new Error(`Could not save canonical ${entity} record '${id}'.`);}this.canonicalCollectionVersions.set(path,result.newVersionToken);}
        for(const path of existingPaths){if(incoming.has(path))continue;const current=await this.readCanonicalYaml(path);if(!current)continue;const known=this.canonicalCollectionVersions.get(path);if(known&&known!==current.versionToken)throw new Error(`A ${entity} record changed in another window. Reload before removing it.`);await this.deleteCanonicalYaml(path,known??current.versionToken);this.canonicalCollectionVersions.delete(path);}
        this.lastSavedUtc=now;return now;
    },
    async listCanonicalYaml(folderPrefix = "") {
        const base=folderPrefix?folderPrefix.replace(/\/$/,"")+"/":"";
        if(!this.handle){
            const owner=this.accountId||"anonymous";
            const digest=await crypto.subtle.digest("SHA-256",new TextEncoder().encode(owner));
            const account=[...new Uint8Array(digest)].map(x=>x.toString(16).padStart(2,"0")).join("");
            const accountPrefix=account+"/";
            const scopedPrefix=accountPrefix+base;
            try{
                const db=await this.canonicalDb();
                // Restrict the cursor to this collection instead of scanning
                    // every canonical key belonging to the account.
                    const keys=await new Promise((resolve,reject)=>{
                        const tx=db.transaction("records","readonly");
                        const store=tx.objectStore("records");
                        const range=IDBKeyRange.bound(scopedPrefix,scopedPrefix+"\uffff");
                        const request=store.openKeyCursor(range);
                        const found=[];
                        request.onsuccess=()=>{
                            const cursor=request.result;
                            if(!cursor)return;
                            found.push(String(cursor.primaryKey));
                            cursor.continue();
                        };
                        request.onerror=()=>reject(request.error);
                        tx.oncomplete=()=>resolve(found);
                        tx.onerror=()=>reject(tx.error);
                        tx.onabort=()=>reject(tx.error||new Error("Canonical key listing was aborted."));
                    });
                return keys.map(key=>key.slice(accountPrefix.length))
                    .filter(path=>path.endsWith(".yaml")).sort();
            }catch{
                const out=[];
                try{
                    const indexed=await this.readCanonicalLocalIndex(base);
                    return indexed.map(key=>key.slice(accountPrefix.length)).sort();
                }catch{return out;}
            }
        }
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
        if(this.canonicalStates[fileName]){const record=await this.readCanonicalState(fileName);return record==null?null:JSON.stringify(record);}
        if(this.canonicalCollections[fileName])return JSON.stringify(await this.readCanonicalCollection(fileName));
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
        if(this.canonicalStates[fileName]){const saved=await this.writeCanonicalState(fileName,value);if(fileName==="storage-config.yaml")this.invalidateFeatureConfig(value);return saved;}
        if(this.canonicalCollections[fileName]){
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
            const months=await this.readCanonicalMonthIndex(fileName);
            const existingIds=(Array.isArray(months[yearMonth])?months[yearMonth]:[]).map(String);
            const incoming=Array.isArray(value)?value:[];
            const idField=this.canonicalCollections[fileName][2];
            const incomingIds=new Set(incoming.map(item=>String(item?.[idField]??"")));
            for(const id of existingIds)if(!incomingIds.has(id))await this.deleteCanonicalCollectionItem(fileName,id);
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
