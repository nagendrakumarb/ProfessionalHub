// Optional browser-only Drive provider. A short-lived access token is cached
// only in tab-scoped sessionStorage so page refreshes can reuse it until expiry.
window.professionalHub = window.professionalHub || {};
window.professionalHub.googleDrive = (() => {
    const FOLDER_MIME = "application/vnd.google-apps.folder";
    const YAML_MIME = "application/yaml";
    const API = "https://www.googleapis.com/drive/v3";
    const UPLOAD = "https://www.googleapis.com/upload/drive/v3";
    const SESSION_TOKEN_KEY = "professionalhub.google.drive.session-token";

    class DriveFile {
        constructor(storage, metadata) { this.storage = storage; Object.assign(this, metadata); this.kind = "file"; }
        async getFile() {
            try {
                const response = await this.storage.request(`${API}/files/${encodeURIComponent(this.id)}?alt=media`);
                const blob = await response.blob();
                return { size: blob.size, lastModified: Date.parse(this.modifiedTime || "") || 0, text: () => blob.text(), arrayBuffer: () => blob.arrayBuffer() };
            } catch (error) {
                if (error?.status === 404 && this.parentId) this.storage._invalidateChild(this.parentId, this.name);
                throw error;
            }
        }
        async createWritable(options = {}) {
            const expectedVersion = typeof options === "string" ? options : options?.expectedVersion ?? null;
            let content = null;
            return {
                write(value) { content = value; },
                async close() {
                    if (content === null) content = "";
                    const blob = content instanceof Blob ? content : new Blob([content], { type: mimeFor(this.fileName) });
                    await this.storage.upload(this.fileId, blob, expectedVersion, this.parentId);
                },
                storage: this.storage, fileId: this.id, fileName: this.name, parentId: this.parentId
            };
        }
    }

    function mimeFor(name) {
        const ext = String(name || "").split(".").pop().toLowerCase();
        return ({ yaml: YAML_MIME, yml: YAML_MIME, pdf: "application/pdf", docx: "application/vnd.openxmlformats-officedocument.wordprocessingml.document" })[ext] || "application/octet-stream";
    }

    class DriveDirectory {
        constructor(storage, id, name) { this.storage = storage; this.id = id; this.name = name; this.kind = "directory"; }
        async getDirectoryHandle(name, options = {}) {
            const found = await this.storage.findChild(this.id, name, FOLDER_MIME, !!options.create);
            if (found) return new DriveDirectory(this.storage, found.id, found.name);
            throw new DOMException(`Directory ${name} was not found.`, "NotFoundError");
        }
        async getFileHandle(name, options = {}) {
            const found = await this.storage.findChild(this.id, name, null, !!options.create);
            if (found) return new DriveFile(this.storage, found);
            throw new DOMException(`File ${name} was not found.`, "NotFoundError");
        }
        async removeEntry(name) {
            const found = await this.storage.findChild(this.id, name, null);
            if (!found) throw new DOMException(`Entry ${name} was not found.`, "NotFoundError");
            await this.storage.request(`${API}/files/${encodeURIComponent(found.id)}`, { method: "DELETE" });
            this.storage._invalidateChild(this.id, name);
        }
        async *entries() {
            const items = await this.storage.listChildren(this.id);
            for (const item of items)
                yield [item.name, item.mimeType === FOLDER_MIME
                    ? new DriveDirectory(this.storage, item.id, item.name)
                    : new DriveFile(this.storage, item)];
        }
        async entriesPage(pageToken = "", pageSize = 30, minimumModifiedUtc = "") {
            const page = await this.storage.listChildrenPage(this.id, pageToken, pageSize, minimumModifiedUtc);
            return {
                ...page,
                items: page.items.map(item => [item.name, item.mimeType === FOLDER_MIME
                    ? new DriveDirectory(this.storage, item.id, item.name)
                    : new DriveFile(this.storage, { ...item, parentId: this.id })])
            };
        }
    }

    const storage = {
        accessToken: null,
        expiresAt: 0,
        root: null,
        accountSubject: null,
        tokenClient: null,
        clientId: null,
        signedInSubject: null,
        signedInEmail: null,
        renewalTask: null,
        lastAuthorizationError: null,
        folderCreationTasks: new Map(),
        duplicateFolderWarnings: new Set(),
        childLookupCache: new Map(),
        childListCache: new Map(),
        childPageCache: new Map(),
        progressReporter: null,

        _childKey(parentId, name, mimeType) { return `${parentId}\u0000${name}\u0000${mimeType || "file"}`; },
        _cacheChild(parentId, name, mimeType, value, ttlMs = 5 * 60 * 1000) {
            this.childLookupCache.set(this._childKey(parentId, name, mimeType), { value, expiresAt: Date.now() + ttlMs });
        },
        _invalidateChildPages(parentId) {
            const prefix = `${parentId}\u0000`;
            for (const key of this.childPageCache.keys())
                if (key.startsWith(prefix)) this.childPageCache.delete(key);
        },
        _invalidateChild(parentId, name) {
            const prefix = `${parentId}\u0000${name}\u0000`;
            for (const key of this.childLookupCache.keys())
                if (key.startsWith(prefix)) this.childLookupCache.delete(key);
            this.childListCache.delete(parentId);
            this._invalidateChildPages(parentId);
        },
        _clearLookupCaches() { this.childLookupCache.clear(); this.childListCache.clear(); this.childPageCache.clear(); },

        cacheSessionToken() {
            if (!this.accessToken || !this.signedInSubject || !this.expiresAt) return;
            try {
                sessionStorage.setItem(SESSION_TOKEN_KEY, JSON.stringify({
                    accessToken: this.accessToken,
                    ownerSubject: this.signedInSubject,
                    accountSubject: this.accountSubject,
                    expiresAt: this.expiresAt
                }));
            } catch { /* Tab storage can be disabled; this connection still works in memory. */ }
        },

        clearSessionToken() {
            try { sessionStorage.removeItem(SESSION_TOKEN_KEY); } catch { }
        },

        async loadIdentityServices() {
            if (window.google?.accounts?.oauth2) return;
            await new Promise((resolve, reject) => {
                const existing = document.querySelector('script[data-professionalhub-google]');
                if (existing) {
                    if (window.google?.accounts?.oauth2) return resolve();
                    existing.addEventListener("load", resolve, { once: true });
                    existing.addEventListener("error", () => reject(new Error("Google authorization could not be loaded.")), { once: true });
                    return;
                }
                const script = document.createElement("script");
                script.src = "https://accounts.google.com/gsi/client";
                script.async = true;
                script.dataset.professionalhubGoogle = "true";
                script.onload = resolve;
                script.onerror = () => reject(new Error("Google authorization could not be loaded."));
                document.head.appendChild(script);
            });
            if (!window.google?.accounts?.oauth2) throw new Error("Google Drive authorization is unavailable in this browser.");
        },

        async requestToken(clientId, prompt, loginHint = "") {
            if (!clientId) throw new Error("Google Drive needs the configured Google web client ID.");
            await this.loadIdentityServices();
            return new Promise((resolve, reject) => {
                this.tokenClient = window.google.accounts.oauth2.initTokenClient({
                    client_id: clientId,
                    scope: "openid email profile https://www.googleapis.com/auth/drive.file",
                    include_granted_scopes: true,
                    ...(loginHint ? { login_hint: loginHint } : {}),
                    callback: response => response?.access_token
                        ? resolve(response)
                        : reject(new Error(response?.error_description || response?.error || "Google Drive authorization was cancelled.")),
                    error_callback: error => reject(new Error(error?.message || "Google Drive authorization could not open. Enable popups and try again."))
                });
                this.tokenClient.requestAccessToken({
                    ...(prompt !== undefined && prompt !== null ? { prompt } : {}),
                    ...(loginHint ? { login_hint: loginHint } : {})
                });
            });
        },

        setProgressReporter(reporter) { this.progressReporter = typeof reporter === "function" ? reporter : null; },
        reportProgress(message, percent) { this.progressReporter?.(message, percent); },

        async applyToken(token, signedInSubject, signedInEmail = this.signedInEmail) {
            this.accessToken = token.access_token;
            this.expiresAt = Date.now() + (Number(token.expires_in || 3600) - 30) * 1000;
            const profile = await this.request("https://openidconnect.googleapis.com/v1/userinfo").then(r => r.json());
            const sameSubject = profile.sub === signedInSubject;
            const sameVerifiedEmail = profile.email_verified === true
                && !!signedInEmail
                && String(profile.email || "").trim().toLowerCase() === String(signedInEmail).trim().toLowerCase();
            if (!sameSubject && !sameVerifiedEmail) {
                this.clear();
                this.clearSessionToken();
                throw new Error("The Google Drive account must be the same Google account currently signed in to Professional Hub.");
            }
            this.accountSubject = profile.sub;
            this.lastAuthorizationError = null;
            this.cacheSessionToken();
            return profile;
        },

        async renewAccessSilently() {
            if (this.accessToken && Date.now() < this.expiresAt - 60000) return true;
            if (this.renewalTask) return this.renewalTask;
            if (!this.clientId || !this.signedInSubject) {
                this.lastAuthorizationError = "Google Drive needs a user-initiated reconnect.";
                return false;
            }

            // First try Google's account-selection-free authorization path.
            // When the existing Google session and prior consent permit it,
            // this restores Drive without requiring the user to press Reconnect.
            // Browsers/Google may reject a background popup or require consent;
            // in that case preserve the existing fallback button.
            this.renewalTask = (async () => {
                try {
                    const token = await this.requestToken(
                        this.clientId,
                        "",
                        this.signedInEmail || this.signedInSubject);
                    await this.applyToken(token, this.signedInSubject, this.signedInEmail);
                    return true;
                } catch (error) {
                    this.accessToken = null;
                    this.expiresAt = 0;
                    this.accountSubject = null;
                    this.clearSessionToken();
                    this.lastAuthorizationError = error?.message || "Google Drive needs a user-initiated reconnect.";
                    return false;
                } finally {
                    this.renewalTask = null;
                }
            })();
            return this.renewalTask;
        },

        async restore(clientId, signedInSubject, folderId, signedInEmail = "") {
            if (!folderId) return null;
            this.clientId = clientId;
            this.signedInSubject = signedInSubject;
            this.signedInEmail = signedInEmail;
            this.root = new DriveDirectory(this, folderId, "ProfessionalHub");
            let cached = null;
            try { cached = JSON.parse(sessionStorage.getItem(SESSION_TOKEN_KEY) || "null"); } catch { }
            if (cached?.ownerSubject === signedInSubject
                && typeof cached.accessToken === "string"
                && cached.accessToken
                && Number(cached.expiresAt) > Date.now() + 90000) {
                this.accessToken = cached.accessToken;
                this.expiresAt = Number(cached.expiresAt);
                this.accountSubject = cached.accountSubject || signedInSubject;
                try {
                    const profile = await this.request("https://openidconnect.googleapis.com/v1/userinfo").then(response => response.json());
                    const sameSubject = profile.sub === signedInSubject;
                    const sameVerifiedEmail = profile.email_verified === true && !!signedInEmail
                        && String(profile.email || "").trim().toLowerCase() === String(signedInEmail).trim().toLowerCase();
                    if (!sameSubject && !sameVerifiedEmail) {
                        this.accessToken = null;
                        this.expiresAt = 0;
                        this.accountSubject = null;
                        this.clearSessionToken();
                    } else {
                        this.accountSubject = profile.sub;
                        this.cacheSessionToken();
                    }
                } catch {
                    // A temporary network failure should not discard a still-valid token.
                }
            } else {
                this.clearSessionToken();
            }

            // A saved folder mapping is enough to attempt a silent token renewal
            // at startup. Do not interrupt app startup if Google requires a click;
            // the existing Data Source Settings action remains the fallback.
            if (!this.accessToken || Date.now() >= this.expiresAt - 60000) {
                const renewed = await this.renewAccessSilently();
                if (!renewed) window.professionalHub.sessionFolder?.notifyAuthorizationRequired?.();
            }
            return this.root;
        },

        async connect(clientId, signedInSubject, signedInEmail = "", silentRefresh = false) {
            this.clientId = clientId;
            this.signedInSubject = signedInSubject;
            this.signedInEmail = signedInEmail;
            if (!clientId) throw new Error("Google Drive needs the configured Google web client ID.");
            // Existing mappings use an empty prompt plus login_hint so Google can
            // reuse the already-authorized account without an unnecessary picker.
            this.reportProgress("Step 1 of 8 · Requesting Google Drive access…", 8);
            const token = await this.requestToken(clientId, silentRefresh ? "" : undefined, signedInEmail || signedInSubject);
            this.reportProgress("Step 2 of 8 · Verifying your signed-in Google account…", 20);
            await this.applyToken(token, signedInSubject);
            this.reportProgress("Step 3 of 8 · Finding or creating ProfessionalHub in My Drive…", 32);
            const root = await this.findChild("root", "ProfessionalHub", FOLDER_MIME, true);
            this.root = new DriveDirectory(this, root.id, root.name);
            this.reportProgress("Drive folder is ready.", 40);
            return this.root;
        },

        clear() { this.accessToken = null; this.expiresAt = 0; this.root = null; this.accountSubject = null; this.renewalTask = null; this.lastAuthorizationError = null; this.clientId = null; this.signedInSubject = null; this.signedInEmail = null; this._clearLookupCaches(); },

        async ensureAccess() {
            if (this.accessToken && Date.now() < this.expiresAt - 60000) return true;
            const renewed = await this.renewAccessSilently();
            if (renewed) {
                window.professionalHub.sessionFolder?.notifyAuthorizationRestored?.();
                return true;
            }
            this.lastAuthorizationError ||= "Google Drive needs a user-initiated reconnect.";
            window.professionalHub.sessionFolder?.notifyAuthorizationRequired?.();
            return false;
        },

        async request(url, init = {}) {
            if (!(await this.ensureAccess()))
                throw new Error("Google Drive access has expired or needs consent. Reconnect it once in Data Source Settings.");
            const headers = new Headers(init.headers || {});
            headers.set("Authorization", `Bearer ${this.accessToken}`);
            const response = await fetch(url, { ...init, headers });
            if (response.ok) return response;
            let detail = "";
            try {
                const payload = await response.clone().json();
                detail = payload?.error?.message || payload?.error_description || "";
                console.warn("Google Drive API request failed.", { status: response.status, reason: payload?.error?.errors?.[0]?.reason, message: detail, url });
            } catch { /* the response body may not be JSON */ }
            let message;
            if (response.status === 401) {
                this.accessToken = null; this.expiresAt = 0; this.accountSubject = null;
                this.clearSessionToken();
                const renewed = await this.renewAccessSilently();
                if (renewed) {
                    const retryHeaders = new Headers(init.headers || {});
                    retryHeaders.set("Authorization", `Bearer ${this.accessToken}`);
                    const retry = await fetch(url, { ...init, headers: retryHeaders });
                    if (retry.ok) return retry;
                    message = retry.status === 401
                        ? "Google Drive authorization is no longer valid. Reconnect Google Drive in Data Source Settings."
                        : "Google Drive could not complete the request after authorization was renewed.";
                } else {
                    this.lastAuthorizationError ||= "Google Drive needs a user-initiated reconnect.";
                    window.professionalHub.sessionFolder?.notifyAuthorizationRequired?.();
                    message = "Google Drive needs your permission again. Reconnect it once in Data Source Settings.";
                }
            } else if (response.status === 403)
                message = "Google Drive denied access to this folder or file. Reconnect the same Google account in Data Source Settings and allow Drive access.";
            else if (response.status === 404)
                message = "A saved Google Drive folder reference is missing.";
            else message = detail
                ? `Google Drive could not complete the request: ${detail}`
                : "Google Drive could not complete the request. Check your connection or reconnect your Data Source.";
            const error = new Error(message);
            error.status = response.status;
            throw error;
        },

        async listChildren(parentId) {
            const cached = this.childListCache.get(parentId);
            if (cached && cached.expiresAt > Date.now()) return cached.items;
            const q = encodeURIComponent(`'${parentId}' in parents and trashed = false`);
            const items=[];let pageToken="";
            do {
                const token=pageToken?`&pageToken=${encodeURIComponent(pageToken)}`:"";
                const response=await this.request(`${API}/files?q=${q}&pageSize=1000&fields=files(id,name,mimeType,size,modifiedTime),nextPageToken${token}`);
                const page=await response.json();items.push(...(page.files||[]));pageToken=page.nextPageToken||"";
            } while(pageToken);
            this.childListCache.set(parentId, { items, expiresAt: Date.now() + 15000 });
            return items;
        },

        // Fetch only the requested Drive page. The listChildren method
        // remains for operations that genuinely need to traverse a whole folder.
        async listChildrenPage(parentId, pageToken = "", pageSize = 30, minimumModifiedUtc = "") {
            const size = Math.max(1, Math.min(1000, Number(pageSize) || 30));
            const cutoff = Date.parse(minimumModifiedUtc);
            const cacheKey = `${parentId}\\u0000${pageToken || "first"}\\u0000${size}\\u0000${Number.isFinite(cutoff) ? cutoff : 0}`;
            const cached = this.childPageCache.get(cacheKey);
            if (cached && cached.expiresAt > Date.now()) return cached.page;

            const clauses = [`'${parentId}' in parents`, "trashed = false"];
            if (Number.isFinite(cutoff) && cutoff > 0)
                clauses.push(`modifiedTime > '${new Date(cutoff).toISOString()}'`);
            const items = [];
            let nextPageToken = pageToken || "";
            // Drive's name-contains operator is not a suffix search. Page the folder
            // normally and filter canonical YAML filenames client-side. Continue over
            // non-YAML files until this requested page is full or Drive is exhausted.
            do {
                const params = new URLSearchParams({
                    q: clauses.join(" and "),
                    pageSize: String(Math.max(1, size - items.length)),
                    orderBy: "modifiedTime desc,name",
                    fields: "files(id,name,mimeType,size,modifiedTime),nextPageToken"
                });
                if (nextPageToken) params.set("pageToken", nextPageToken);
                const response = await this.request(`${API}/files?${params.toString()}`);
                const payload = await response.json();
                for (const item of payload.files || []) {
                    if (item.mimeType !== FOLDER_MIME && String(item.name || "").toLowerCase().endsWith(".yaml"))
                        items.push({ ...item, parentId });
                }
                nextPageToken = payload.nextPageToken || "";
            } while (items.length < size && nextPageToken);

            const page = {
                items: items.slice(0, size),
                nextPageToken: nextPageToken || null,
                hasMore: !!nextPageToken
            };
            this.childPageCache.set(cacheKey, { page, expiresAt: Date.now() + 15000 });
            return page;
        },

        async withFolderCreationLock(parentId, name, createOrFind) {
            const key = `${parentId}\u0000${name}`;
            const inFlight = this.folderCreationTasks.get(key);
            if (inFlight) return inFlight;

            const lockName = `professionalhub-drive-folder:${encodeURIComponent(parentId)}:${encodeURIComponent(name)}`;
            const task = window.navigator?.locks?.request
                ? window.navigator.locks.request(lockName, { mode: "exclusive" }, createOrFind)
                : Promise.resolve().then(createOrFind);
            this.folderCreationTasks.set(key, task);
            try { return await task; }
            finally { if (this.folderCreationTasks.get(key) === task) this.folderCreationTasks.delete(key); }
        },

        async findChild(parentId, name, mimeType, createMissing = false) {
            const cacheKey = this._childKey(parentId, name, mimeType);
            const cached = this.childLookupCache.get(cacheKey);
            if (cached && cached.expiresAt > Date.now() && (cached.value || !createMissing)) return cached.value;
            const escaped = String(name).replace(/\\/g, "\\\\").replace(/'/g, "\\'");
            const typeFilter = mimeType ? ` and mimeType = '${mimeType}'` : ` and mimeType != '${FOLDER_MIME}'`;
            const q = encodeURIComponent(`name = '${escaped}' and '${parentId}' in parents and trashed = false${typeFilter}`);
            const locate = async () => {
                const response = await this.request(`${API}/files?q=${q}&pageSize=100&orderBy=createdTime&fields=files(id,name,mimeType,size)`);
                return (await response.json()).files || [];
            };
            let lookup = cached?.pending;
            if (!lookup) {
                lookup = locate();
                this.childLookupCache.set(cacheKey, { pending: lookup, expiresAt: 0 });
            }
            let existing;
            try { existing = await lookup; }
            catch (error) { this.childLookupCache.delete(cacheKey); throw error; }
            if (existing.length) {
                if (existing.length > 1) {
                    const warningKey = `${parentId}\u0000${name}`;
                    if (!this.duplicateFolderWarnings.has(warningKey)) {
                        this.duplicateFolderWarnings.add(warningKey);
                        console.warn(`Multiple Google Drive items named "${name}" exist in the same folder. Professional Hub will use the oldest and leave the others untouched.`);
                    }
                }
                const found = { ...existing[0], parentId };
                this._cacheChild(parentId, name, mimeType, found);
                return found;
            }
            this._cacheChild(parentId, name, mimeType, null, 15000);
            if (!createMissing) return null;
            return this.withFolderCreationLock(parentId, name, async () => {
                // Other calls may have created this folder while this request
                // waited for the per-folder lock. Recheck before POSTing.
                const afterLock = await locate();
                if (afterLock.length) {
                    const found = { ...afterLock[0], parentId };
                    this._cacheChild(parentId, name, mimeType, found);
                    return found;
                }
                const createdItem = mimeType === FOLDER_MIME
                    ? await this.createFolder(parentId, name)
                    : await this.createFile(parentId, name);
                const created = { ...createdItem, parentId };
                this._cacheChild(parentId, name, mimeType, created);
                this.childListCache.delete(parentId);
                this._invalidateChildPages(parentId);
                return created;
            });
        },

        async createFolder(parentId, name) {
            const response = await this.request(`${API}/files?fields=id,name,mimeType`, {
                method: "POST", headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ name, mimeType: FOLDER_MIME, parents: [parentId] })
            });
            return response.json();
        },

        async recoverRoot() {
            if (!(await this.ensureAccess()))
                throw new Error("Google Drive access has expired or needs consent. Reconnect it once in Data Source Settings.");
            const root = await this.findChild("root", "ProfessionalHub", FOLDER_MIME, true);
            this.root = new DriveDirectory(this, root.id, root.name);
            return this.root;
        },

        async createFile(parentId, name) {
            const response = await this.request(`${API}/files?fields=id,name,mimeType,size`, {
                method: "POST", headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ name, mimeType: mimeFor(name), parents: [parentId] })
            });
            const created = { ...(await response.json()), parentId };
            this._cacheChild(parentId, name, null, created);
            this.childListCache.delete(parentId);
            this._invalidateChildPages(parentId);
            return created;
        },

        async canonicalVersion(fileId) {
            const response = await this.request(`${API}/files/${encodeURIComponent(fileId)}?fields=id,version,modifiedTime,md5Checksum`);
            const meta = await response.json();
            return `${meta.version || ""}:${meta.md5Checksum || meta.modifiedTime || ""}`;
        },

        async upload(fileId, blob, expectedVersion = null, parentId = null) {
            if (expectedVersion !== null && await this.canonicalVersion(fileId) !== expectedVersion) {
                const conflict = new Error("This canonical record changed in Google Drive after checkout. Reload the latest version before saving.");
                conflict.status = 409;
                throw conflict;
            }
            await this.request(`${UPLOAD}/files/${encodeURIComponent(fileId)}?uploadType=media`, {
                method: "PATCH", headers: { "Content-Type": blob.type || "application/octet-stream" }, body: blob
            });
            if (parentId) {
                this.childListCache.delete(parentId);
                this._invalidateChildPages(parentId);
            }
        }
    };

    storage.prepare = () => storage.loadIdentityServices();

    return storage;
})();
