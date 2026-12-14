// Professional Hub browser helpers. User data persistence is implemented by session-folder.js.
document.addEventListener("dragstart", event => {
    const draggable = event.target.closest?.("[data-finance-drag-id]");
    if (!draggable || !event.dataTransfer) return;
    event.dataTransfer.setData("text/plain", draggable.dataset.financeDragId || "finance-item");
    event.dataTransfer.effectAllowed = "move";
});

window.professionalHub = window.professionalHub || {};
Object.assign(window.professionalHub, {
    navigation: {
        _historyKey: "professionalHub.navigation.history.v1",
        _readHistory() {
            try {
                const value = JSON.parse(sessionStorage.getItem(this._historyKey) || "[]");
                return Array.isArray(value) ? value.filter(x => typeof x === "string" && x.startsWith("/")) : [];
            } catch { return []; }
        },
        recordCurrent() {
            const current = window.location.pathname + window.location.search + window.location.hash;
            const stack = this._readHistory();
            if (stack[stack.length - 1] !== current) stack.push(current);
            // Bound the per-tab trail while preserving enough useful navigation.
            if (stack.length > 100) stack.splice(0, stack.length - 100);
            try { sessionStorage.setItem(this._historyKey, JSON.stringify(stack)); } catch { }
        },
        backOrDashboard() {
            const current = window.location.pathname + window.location.search + window.location.hash;
            const stack = this._readHistory();
            // Ensure the current route is represented before stepping backwards.
            if (stack[stack.length - 1] !== current) stack.push(current);
            if (stack.length > 1) {
                stack.pop();
                const previous = stack[stack.length - 1];
                try { sessionStorage.setItem(this._historyKey, JSON.stringify(stack)); } catch { }
                return previous;
            }
            try { sessionStorage.setItem(this._historyKey, JSON.stringify([current])); } catch { }
            return "/dashboard";
        }
    },

    viewerPaging: {
        pageSizeKey: "viewerInitialPageSize",
        observers: new Map(),
        async pageSize() { const prefs=await window.professionalHub.browserState.get("preferences"),size=Number(prefs[this.pageSizeKey]);return [10,20,30,50].includes(size)?size:30; },
        async setPageSize(size) { const value=Number(size);if(![10,20,30,50].includes(value))throw new Error("Choose a supported initial viewer count.");await window.professionalHub.browserState.update("preferences",p=>({...p,[this.pageSizeKey]:value}));return value; },
        attach(element, bridge, callback) { this.detach(element);if(!element||!('IntersectionObserver' in window))return false;const observer=new IntersectionObserver(entries=>{if(entries.some(x=>x.isIntersecting))bridge.invokeMethodAsync(callback);},{rootMargin:'240px'});observer.observe(element);this.observers.set(element,observer);return true; },
        detach(element) { const observer=this.observers.get(element);if(observer){observer.disconnect();this.observers.delete(element);} }
    },
    help: {
        _guide: null,
        _observer: null,
        _controls: new Map(),
        _palette: 0,
        setGuide: function (guide) { this._guide = guide || null; if (this._observer) this._scan(document); },
        initializeFieldIcons: function () {
            // Field-by-field auto-generated question marks made dense forms noisy
            // and duplicated the screen-level and explicitly authored help.
            // Keep help intentional: retain HelpAssistantTooltip and HelpTip,
            // but never add a question-mark button to every input/select/textarea.
            if (this._observer) {
                this._observer.disconnect();
                this._observer = null;
            }
            if (this._scanFrame) {
                cancelAnimationFrame(this._scanFrame);
                this._scanFrame = 0;
            }
            for (const control of this._controls.values()) control.icon?.remove();
            this._controls.clear();
            document.querySelectorAll('.ph-context-help-button').forEach(icon => icon.remove());
        },
        _scan: function (root) {
            const selector = 'input:not([type="hidden"]):not([type="button"]):not([type="submit"]):not([type="reset"]):not([type="image"]),select,textarea,.ph-radzen-sheet';
            const candidates = [];
            if (root.matches?.(selector)) candidates.push(root);
            candidates.push(...(root.querySelectorAll?.(selector) || []));
            candidates.forEach(target => {
                if (target.closest('.ph-help-anchor,.ph-page-help-anchor,.ph-context-help-popover,.rz-spreadsheet,[hidden]')) return;
                const field = this._field(target);
                if (!field || this._controls.has(target)) return;
                if (field.host.querySelector?.('.ph-help-anchor')) return;
                const rect = field.host.getBoundingClientRect();
                if (!rect.width || !rect.height) return;
                const { label, host } = field;
                const icon = document.createElement('button');
                icon.type = 'button';
                icon.className = 'ph-context-help-button';
                icon.setAttribute('aria-label', `Help for ${label || 'this control'}`);
                icon.title = `Help for ${label || 'this control'}`;
                icon.textContent = '?';
                icon.addEventListener('pointerdown', event => { event.preventDefault(); event.stopPropagation(); });
                icon.addEventListener('click', event => { event.preventDefault(); event.stopPropagation(); this._show(target, icon, label); });
                document.body.appendChild(icon);
                this._controls.set(target, { target, icon, label, host });
            });
            for (const [target, control] of this._controls) {
                if (!target.isConnected || !control.host.isConnected) { control.icon.remove(); this._controls.delete(target); }
            }
            this._positionIcons();
        },
        _guideMatch: function (label) {
            const normalize = value => String(value || '').toLocaleLowerCase().replace(/[^a-z0-9]+/g, ' ').trim();
            const key = normalize(label);
            if (!key) return null;
            return (this._guide?.fields || []).find(item => {
                const field = normalize(item.field);
                return field && (key === field || key.includes(field) || field.includes(key));
            }) || null;
        },
        _field: function (target) {
            if (target.matches('.ph-radzen-sheet')) return { label: target.closest('section,article')?.querySelector('h1,h2,h3')?.textContent?.trim() || 'Spreadsheet', host: target };
            const aria = target.getAttribute('aria-label');
            const labelledBy = (target.getAttribute('aria-labelledby') || '').split(/\s+/).map(id => document.getElementById(id)?.innerText || '').filter(Boolean).join(' ');
            const id = target.id;
            const labelElement = (id && document.querySelector(`label[for="${CSS.escape(id)}"]`)) || target.closest('label');
            const group = target.closest('.ph-config-field,.ph-form-field,.ph-directory-form label,.ph-vault-form label,.ph-form-group,.ph-field,.ph-config-label-row,fieldset');
            const previousLabel = target.previousElementSibling?.matches('label') ? target.previousElementSibling : null;
            const host = group || labelElement || previousLabel || target.parentElement;
            if (!host) return null;
            const text = aria || labelledBy || labelElement?.innerText || group?.querySelector('legend,label')?.innerText || previousLabel?.innerText || target.getAttribute('placeholder') || target.getAttribute('data-label') || target.name || target.type || 'Field';
            return { label: String(text).replace(/\s+/g, ' ').trim().slice(0, 110), host };
        },
        _positionIcons: function () {
            for (const { target, icon } of this._controls.values()) {
                if (!target.isConnected) continue;
                const rect = target.getBoundingClientRect();
                if (!rect.width || !rect.height) { icon.style.display = 'none'; continue; }
                icon.style.display = 'grid';
                const left = Math.max(4, Math.min(rect.right - 23, window.innerWidth - 28));
                const top = Math.max(4, Math.min(rect.top + 2, window.innerHeight - 28));
                icon.style.left = `${left}px`;
                icon.style.top = `${top}px`;
            }
        },
        _show: function (target, icon, label) {
            document.querySelector('.ph-context-help-popover')?.remove();
            const match = this._guideMatch(label);
            const type = target.getAttribute('type') || target.getAttribute('role') || target.tagName.toLocaleLowerCase();
            const detail = match?.help || (target.matches('.ph-radzen-sheet,.rz-spreadsheet')
                ? 'Each row is a record. Use the column headings to understand the value expected in each cell. Changes are saved automatically when you leave a row or cell.'
                : target.matches('select,[role="combobox"]') ? 'Choose the option that best matches this value. The available choices are provided by this screen.'
                : target.matches('input[type="date"],input[type="datetime-local"]') ? 'Enter the date or time this screen needs. Use the picker to avoid format mistakes.'
                : target.matches('input[type="checkbox"],input[type="radio"]') ? 'Turn this option on or off to control the setting described by its label.'
                : target.matches('button,[role="tab"]') ? `Use this ${type} to ${String(label || 'perform the displayed action').toLocaleLowerCase()}.`
                : 'Enter the value described by this field. Use the screen guide at the top right for the full workflow and related field details.');
            const card = document.createElement('section');
            card.className = `ph-context-help-popover ph-help-palette-${this._palette++ % 4}`;
            card.setAttribute('role', 'tooltip');
            const mascot = document.createElement('span'); mascot.className = 'ph-context-help-mascot'; mascot.setAttribute('aria-hidden', 'true');
            mascot.innerHTML = '<svg class="ph-help-assistant-idle" viewBox="0 0 76 70" aria-hidden="true"><path class="ph-memory-cue-paper" d="m10 35 10-20 48 2-9 42-48-7z"/><path class="ph-memory-cue-paper-lines" d="m25 26 32 2M22 32l33 2M20 38l32 2"/><path class="ph-memory-cue-clip" d="M36 52V23c0-12 17-12 17 0v28c0 16-23 16-23 0V22C30 3 61 3 61 22v27"/><path class="ph-memory-cue-brow" d="m31 11 8-2m6 1 8 3"/><ellipse class="ph-memory-cue-eye" cx="35" cy="16" rx="6" ry="7"/><ellipse class="ph-memory-cue-eye" cx="49" cy="17" rx="6" ry="7"/><circle class="ph-memory-cue-pupil" cx="37" cy="17" r="2.2"/><circle class="ph-memory-cue-pupil" cx="51" cy="18" r="2.2"/><path class="ph-memory-cue-smile" d="M38 25q6 6 12 0"/><path class="ph-memory-cue-bulb" d="M65 29a6 6 0 1 0-9 5l1 4h7l1-4q4-2 4-6m-10 12h6m-5 3h4"/><path class="ph-memory-cue-rays" d="m57 22-2-3m11 0 2-3m3 12h3"/></svg>';
            const content = document.createElement('div');
            const heading = document.createElement('strong'); heading.textContent = label || 'Control help';
            const page = document.createElement('small'); page.textContent = this._guide?.title ? `${this._guide.title} · ${this._guide.purpose || ''}` : '';
            const explanation = document.createElement('p'); explanation.textContent = detail;
            const close = document.createElement('button'); close.type = 'button'; close.className = 'ph-context-help-close'; close.setAttribute('aria-label', 'Close help'); close.textContent = '×'; close.addEventListener('click', () => card.remove());
            content.append(heading, page, explanation); card.append(mascot, content, close); document.body.appendChild(card);
            const anchor = icon.getBoundingClientRect(); const box = card.getBoundingClientRect(); const margin = 12;
            let left = anchor.right + 10; if (left + box.width > innerWidth - margin) left = anchor.left - box.width - 10;
            left = Math.max(margin, left); let top = Math.max(margin, Math.min(anchor.top - 8, innerHeight - box.height - margin));
            card.style.left = `${left}px`; card.style.top = `${top}px`;
            const closeOnOutside = event => { if (!card.contains(event.target) && event.target !== icon) { card.remove(); document.removeEventListener('pointerdown', closeOnOutside, true); } };
            document.addEventListener('pointerdown', closeOnOutside, true);
        },
        positionPopover: function (trigger, popover) {
            if (!trigger || !popover) return;
            const anchor = trigger.getBoundingClientRect();
            popover.style.position = 'fixed';
            popover.style.transform = 'none';
            popover.style.left = '0px';
            popover.style.top = '0px';
            const box = popover.getBoundingClientRect();
            const margin = 12;
            const left = Math.max(margin, Math.min(anchor.left + anchor.width / 2 - box.width / 2, window.innerWidth - box.width - margin));
            let top = anchor.bottom + 10;
            if (top + box.height > window.innerHeight - margin) top = Math.max(margin, anchor.top - box.height - 10);
            popover.style.left = `${left}px`;
            popover.style.top = `${top}px`;
            popover.style.visibility = 'visible';
        }
    },
    gmail: {
        _gisPromise: null,
        _loadIdentityServices: function () {
            if (window.google?.accounts?.oauth2) return Promise.resolve();
            if (!this._gisPromise) this._gisPromise = new Promise((resolve, reject) => {
                const script = document.querySelector('script[data-professionalhub-google-oauth]') || document.createElement('script');
                script.src = 'https://accounts.google.com/gsi/client'; script.async = true; script.defer = true; script.dataset.professionalhubGoogleOauth = 'true';
                script.onload = resolve; script.onerror = () => reject(new Error('Google authorization could not load. Check your network and try again.'));
                if (!script.isConnected) document.head.appendChild(script);
            });
            return this._gisPromise;
        },
        send: async function (clientId, expectedAccountEmail, senderName, senderEmail, to, subject, body) {
            await this._loadIdentityServices();
            const token = await new Promise((resolve, reject) => {
                const client = google.accounts.oauth2.initTokenClient({
                    client_id: clientId,
                    scope: 'openid email https://www.googleapis.com/auth/gmail.send',
                    callback: response => response?.access_token ? resolve(response.access_token) : reject(new Error(response?.error_description || response?.error || 'Gmail authorization was not completed.')),
                    error_callback: error => reject(new Error(error?.message || 'Google authorization was closed.'))
                });
                client.requestAccessToken({ prompt: '', login_hint: expectedAccountEmail || undefined });
            });
            const profileResponse = await fetch('https://openidconnect.googleapis.com/v1/userinfo', {
                headers: { Authorization: `Bearer ${token}` }
            });
            if (!profileResponse.ok)
                throw new Error('Gmail access was not verified. Choose the Google account signed into Professional Hub and allow Gmail send access.');
            const gmailProfile = await profileResponse.json();
            const actualEmail = String(gmailProfile?.email || '').trim().toLowerCase();
            const expectedEmail = String(expectedAccountEmail || '').trim().toLowerCase();
            if (!actualEmail || !expectedEmail || actualEmail !== expectedEmail)
                throw new Error('The Google account selected for Gmail does not match the account signed into Professional Hub. Retry and choose the same Google account.');
            if (String(senderEmail || '').trim().toLowerCase() !== actualEmail)
                throw new Error('The From email must match the verified Gmail account.');
            const clean = value => String(value || '').replace(/[\r\n]+/g, ' ').trim();
            const encodedSubject = `=?UTF-8?B?${btoa(unescape(encodeURIComponent(clean(subject))))}?=`;
            const from = senderName ? `From: ${clean(senderName)} <${clean(senderEmail)}>` : `From: ${clean(senderEmail)}`;
            const mime = `${from}\r\nTo: ${clean(to)}\r\nSubject: ${encodedSubject}\r\nMIME-Version: 1.0\r\nContent-Type: text/plain; charset=UTF-8\r\nContent-Transfer-Encoding: base64\r\n\r\n${btoa(unescape(encodeURIComponent(String(body || ''))))}`;
            const raw = btoa(unescape(encodeURIComponent(mime))).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/g, '');
            const response = await fetch('https://gmail.googleapis.com/gmail/v1/users/me/messages/send', {
                method: 'POST', headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' }, body: JSON.stringify({ raw })
            });
            if (!response.ok) {
                let detail = ''; try { detail = (await response.json())?.error?.message || ''; } catch { }
                throw new Error(detail || `Gmail could not send this message (HTTP ${response.status}). Check Gmail API access and recipient address.`);
            }
            return 'Message sent with Gmail.';
        }
    },
    // ---------------------------------------------------------------------------
    // Browser file downloads
    // ---------------------------------------------------------------------------
    files: {
        downloadBase64: function (fileName, contentType, base64) {
            if (!fileName || typeof base64 !== "string") return false;
            const binary = atob(base64);
            const chunks = [];
            const chunkSize = 0x8000;
            for (let offset = 0; offset < binary.length; offset += chunkSize) {
                const slice = binary.slice(offset, offset + chunkSize);
                const bytes = new Uint8Array(slice.length);
                for (let index = 0; index < slice.length; index++)
                    bytes[index] = slice.charCodeAt(index);
                chunks.push(bytes);
            }
            const blob = new Blob(chunks, { type: contentType || "application/octet-stream" });
            const url = URL.createObjectURL(blob);
            const link = document.createElement("a");
            link.href = url;
            link.download = fileName;
            link.style.display = "none";
            document.body.appendChild(link);
            link.click();
            link.remove();
            window.setTimeout(() => URL.revokeObjectURL(url), 1000);
            return true;
        },
        printText: function (text, title = "Report") {
            const printWindow=window.open("","_blank");if(!printWindow)return false;
            const doc=printWindow.document;doc.title=String(title||"Report");const style=doc.createElement("style");style.textContent="body{font:12pt/1.5 system-ui,sans-serif;padding:24px;color:#172b4d}pre{white-space:pre-wrap;overflow-wrap:anywhere}@media print{body{padding:0}}";const heading=doc.createElement("h1");heading.textContent=doc.title;const content=doc.createElement("pre");content.textContent=String(text||"");doc.head.append(style);doc.body.append(heading,content);printWindow.focus();printWindow.print();return true;
        },
        openUrl: function (url) { if(!url)return false;const tab=window.open(url,"_blank","noopener");window.setTimeout(()=>URL.revokeObjectURL(url),300000);return !!tab; },
        downloadUrl: function (url,fileName) { if(!url)return false;const link=document.createElement("a");link.href=url;link.download=fileName||"proof";document.body.appendChild(link);link.click();link.remove();window.setTimeout(()=>URL.revokeObjectURL(url),300000);return true; }
    },
    vaultFiles: {
        _secret: null,
        async _records() { return await window.professionalHub.browserState.get("vaultMedia"); },
        async put(ownerId,fileId,metadata,base64,encrypt=false) {
            let stored;
            if (encrypt) { const encrypted=await this.encryptBytes(base64); stored={...metadata,cipher:encrypted.value,iv:encrypted.iv,salt:encrypted.salt,encrypted:true}; }
            else stored={...metadata,blobBase64:String(base64||""),encrypted:false};
            stored.key=`${ownerId}:${fileId}`; stored.ownerId=ownerId; stored.fileId=fileId;
            const rows=await this._records(),index=rows.findIndex(x=>x.key===stored.key);if(index>=0)rows[index]=stored;else rows.push(stored);await window.professionalHub.browserState.set("vaultMedia",rows);return true;
        },
        async list(ownerId) { return (await this._records()).filter(x=>x.ownerId===ownerId).map(({blobBase64,cipher,iv,salt,...meta})=>meta); },
        async url(ownerId,fileId) { const row=(await this._records()).find(x=>x.key===`${ownerId}:${fileId}`);if(!row)return null;const base64=row.encrypted?await this.decryptBytes(row.cipher,row.iv,row.salt):row.blobBase64;const blob=new Blob([Uint8Array.from(atob(base64||""),c=>c.charCodeAt(0))],{type:row.contentType||"application/octet-stream"});return URL.createObjectURL(blob); },
        async remove(ownerId,fileId) { const key=`${ownerId}:${fileId}`,rows=await this._records();await window.professionalHub.browserState.set("vaultMedia",rows.filter(x=>x.key!==key)); },
        async _key(salt) { if(!this._secret)throw new Error("Unlock the vault to read protected details.");const material=await crypto.subtle.importKey("raw",new TextEncoder().encode(this._secret),"PBKDF2",false,["deriveKey"]);return crypto.subtle.deriveKey({name:"PBKDF2",salt:Uint8Array.from(atob(salt),c=>c.charCodeAt(0)),iterations:210000,hash:"SHA-256"},material,{name:"AES-GCM",length:256},false,["encrypt","decrypt"]); },
        unlock(passphrase) { if(!passphrase)throw new Error("Enter a vault passphrase.");this._secret=passphrase;return true; },
        lock() { this._secret=null; },
        async _encryptBytes(bytes) { if(!this._secret)throw new Error("Unlock the vault before saving protected details.");const salt=crypto.getRandomValues(new Uint8Array(16)),iv=crypto.getRandomValues(new Uint8Array(12));const to64=b=>{const raw=new Uint8Array(b);let out="";for(let i=0;i<raw.length;i+=0x8000)out+=String.fromCharCode(...raw.subarray(i,i+0x8000));return btoa(out);};const salt64=to64(salt);const key=await this._key(salt64);const cipher=await crypto.subtle.encrypt({name:"AES-GCM",iv},key,bytes);return {value:to64(cipher),iv:to64(iv),salt:salt64}; },
        async encrypt(value) { return this._encryptBytes(new TextEncoder().encode(String(value))); },
        async encryptBytes(base64) { return this._encryptBytes(Uint8Array.from(atob(base64),c=>c.charCodeAt(0))); },
        async decryptBytes(value,iv,salt) { const key=await this._key(salt);const bytes=new Uint8Array(await crypto.subtle.decrypt({name:"AES-GCM",iv:Uint8Array.from(atob(iv),c=>c.charCodeAt(0))},key,Uint8Array.from(atob(value),c=>c.charCodeAt(0))));let binary="";for(let i=0;i<bytes.length;i+=0x8000)binary+=String.fromCharCode(...bytes.subarray(i,i+0x8000));return btoa(binary); },
        async decrypt(value,iv,salt) { const base64=await this.decryptBytes(value,iv,salt);return new TextDecoder().decode(Uint8Array.from(atob(base64),c=>c.charCodeAt(0))); }
    },

    // ---------------------------------------------------------------------------
    // Encrypted Job Ledger Storage
    // ---------------------------------------------------------------------------
    jobLedger: {
        fileName: "applied-jobs.yaml",
        async records() {
            const records=[];let offset=0;
            while(true){
                const page=await window.professionalHub.sessionFolder.readCanonicalCollectionPage(this.fileName,offset,100);
                records.push(...(page.items||[]));
                offset+=(page.items||[]).length;
                if(!page.hasMore||!(page.items||[]).length)return records;
            }
        },
        async getState() {
            const s = await window.professionalHub.sessionFolder.status();
            return { supported:s.supported, configured:s.mapped, permissionGranted:s.permissionGranted,
                message:!s.supported?"Folder storage requires Edge or Chrome.":s.mapped?`Mapped folder: ${s.folderName}`:"Choose a folder in Storage Settings." };
        },
        async restoreAccess() { return this.getState(); },
        async chooseFolder() {
            const s = await window.professionalHub.sessionFolder.map();
            return { supported:s.supported, configured:s.mapped, permissionGranted:s.permissionGranted, message:`Mapped folder: ${s.folderName}` };
        },
        async loadFingerprints() { return [...new Set((await this.records()).map(x=>x.fingerprint).filter(Boolean))]; },
        async list() {
            return (await this.records()).map(r=>({ fingerprint:r.fingerprint, providerJobId:r.providerJobId||"", title:r.title||"", company:r.company||"", location:r.location||"", url:r.url||"", source:r.source||"", postedAt:r.postedAt||"", postedDate:r.postedDate||"", skills:r.skills||[], status:r.status||"", recordedAt:r.recordedAt||"", hasResume:!!r.resumeBase64, resumeFileName:r.resumeFileName||"" })).sort((a,b)=>(b.recordedAt||"").localeCompare(a.recordedAt||""));
        },
        async listPage(offset=0,limit=30) { const page=await window.professionalHub.sessionFolder.readCanonicalCollectionPage(this.fileName,offset,limit);return {items:(page.items||[]).map(r=>({fingerprint:r.fingerprint||"",providerJobId:r.providerJobId||"",title:r.title||"",company:r.company||"",location:r.location||"",url:r.url||"",source:r.source||"",postedAt:r.postedAt||"",postedDate:r.postedDate||"",skills:r.skills||[],status:r.status||"",recordedAt:r.recordedAt||"",hasResume:!!r.resumeBase64,resumeFileName:r.resumeFileName||""})),total:page.total||0,hasMore:Boolean(page.hasMore)}; },
        async getResume(postedDate,fingerprint) {
            const r=await window.professionalHub.sessionFolder.readCanonicalCollectionItem(this.fileName,fingerprint);
            if(!r?.resumeBase64) throw new Error("No tailored resume is stored for this job.");
            return {fileName:r.resumeFileName||"Job-Tailored-Resume.docx",base64:r.resumeBase64};
        },
        async save(records) {
            const incoming=Array.isArray(records)?records:[records].filter(Boolean);
            if(!incoming.length) throw new Error("No valid job records were supplied for saving.");
            let saved=0,updated=0;
            for(const r of incoming){
                const prior=await window.professionalHub.sessionFolder.readCanonicalCollectionItem(this.fileName,r.fingerprint);
                if(prior)updated++;else saved++;
                await window.professionalHub.sessionFolder.writeCanonicalCollectionItem(this.fileName,{...prior,...r});
            }
            const countPage=await window.professionalHub.sessionFolder.readCanonicalCollectionPage(this.fileName,0,1);
            const total=countPage.total??(saved+updated);
            return {saved,updated,total,message:`${saved} job(s) saved and ${updated} updated in ${this.fileName}.`};
        },
        async updateStatus(fingerprints,status) {
            const wanted=[...new Set(fingerprints||[])];let updated=0;
            for(const fingerprint of wanted){
                const record=await window.professionalHub.sessionFolder.readCanonicalCollectionItem(this.fileName,fingerprint);
                if(!record||record.status===status)continue;
                record.status=status;record.recordedAt=new Date().toISOString();
                await window.professionalHub.sessionFolder.writeCanonicalCollectionItem(this.fileName,record);
                updated++;
            }
            return {saved:0,updated,total:updated,message:`${updated} record(s) set to ${status}.`};
        },
        async exportPortable() { const records=await this.records(); return {records,documents:Object.fromEntries(records.filter(r=>r.resumeBase64).map(r=>[r.fingerprint,{fileName:r.resumeFileName||"Job-Tailored-Resume.docx",base64:r.resumeBase64}]))}; },
        async importPortable(portable) {
            const records=portable?.records||[], docs=portable?.documents||{};
            if(!Array.isArray(records)) throw new Error("The backup contains invalid application records.");
            for(const r of records){const d=docs[r.fingerprint];if(d?.base64){r.resumeBase64=d.base64;r.resumeFileName=d.fileName||"Job-Tailored-Resume.docx";}}
            return this.save(records);
        }
    },

    feedback: {
        openMailto: function (uri) { window.location.href = uri; return true; },
        copy: async function (text) {
            try { await navigator.clipboard.writeText(text); return true; }
            catch {
                const box = document.createElement("textarea");
                box.value = text; box.style.position = "fixed"; box.style.opacity = "0";
                document.body.appendChild(box); box.select();
                const copied = document.execCommand("copy"); box.remove(); return copied;
            }
        }
    },
    tasks: {
        key: "tasks",
        retentionKey: "taskRetentionDays",
        pageSizeKey: "taskViewerPageSize",
        runtimeId: crypto.randomUUID(),
        async _read() { const value=await window.professionalHub.browserState.get(this.key);return Array.isArray(value)?value:[]; },
        async _readOne(id) { return await window.professionalHub.sessionFolder.readCanonicalCollectionItem("background-tasks.yaml",id); },
        async _writeOne(task) {
            await window.professionalHub.sessionFolder.writeCanonicalCollectionItem("background-tasks.yaml",task);
            const cache=window.professionalHub.browserState._cache.get(this.key);
            if(Array.isArray(cache)){const index=cache.findIndex(x=>x.id===task.id);if(index>=0)cache[index]=this._clone(task);else cache.unshift(this._clone(task));}
            window.dispatchEvent(new CustomEvent("ph-task-change",{detail:{id:task.id,status:task.status,updatedUtc:task.updatedUtc}}));
        },
        _clone(value) { return JSON.parse(JSON.stringify(value)); },
        async _write(items) {
            const saved = items.slice(0, 200);
            const resultItems = saved.filter(x => x.resultText).sort((a,b) => (b.updatedUtc || "").localeCompare(a.updatedUtc || ""));
            for (const old of resultItems.slice(10)) old.resultText = "";
            await window.professionalHub.browserState.set(this.key,saved);window.dispatchEvent(new CustomEvent("ph-task-change"));
        },
        async retentionDays() { const prefs=await window.professionalHub.browserState.get("preferences"),days=Number(prefs[this.retentionKey]);return [1,3,7,14,30].includes(days)?days:7; },
        async pageSize() { const prefs=await window.professionalHub.browserState.get("preferences"),size=Number(prefs[this.pageSizeKey]);return [10,20,30,50].includes(size)?size:30; },
        async setPageSize(size) { const value=Number(size);if(![10,20,30,50].includes(value))throw new Error("Choose a supported initial task count.");await window.professionalHub.browserState.update("preferences",p=>({...p,[this.pageSizeKey]:value}));return value; },
        async setRetentionDays(days) { const value=Number(days);if(![1,3,7,14,30].includes(value))throw new Error("Choose a supported history duration.");await window.professionalHub.browserState.update("preferences",p=>({...p,[this.retentionKey]:value}));await this.list();return value; },
        async _purge(items) { const cutoff=Date.now()-(await this.retentionDays())*86400000;const active=new Set(["Queued","Pending","Running"]);return items.filter(x=>active.has(String(x.status||"").trim())||Date.parse(x.updatedUtc||x.startedUtc)>=cutoff); },
        _changeHandler: null,
        _scrollObserver: null,
        _scrollSentinel: null,
        attach(bridge) {
            this.detach();
            this._changeHandler=()=>bridge?.invokeMethodAsync("OnTasksChanged").catch(()=>{});
            window.addEventListener("ph-task-change",this._changeHandler);
            return true;
        },
        detach() { if(this._changeHandler)window.removeEventListener("ph-task-change",this._changeHandler);this._changeHandler=null; },
        attachScrollLoader(bridge) {
            const sentinel = document.getElementById("ph-task-center-scroll-sentinel");
            if (!sentinel || typeof IntersectionObserver === "undefined") {
                this.detachScrollLoader();
                return false;
            }
            if (this._scrollObserver && this._scrollSentinel === sentinel) return true;
            this.detachScrollLoader();
            const owner = this;
            let requestPending = false;
            const requestMore = () => {
                if (requestPending || owner._scrollSentinel !== sentinel) return;
                requestPending = true;
                Promise.resolve(bridge?.invokeMethodAsync("OnLoadMoreRequested"))
                    .then(() => {
                        if (owner._scrollSentinel !== sentinel || document.getElementById("ph-task-center-scroll-sentinel") !== sentinel) return;
                        const bounds = sentinel.getBoundingClientRect();
                        if (bounds.top <= window.innerHeight + 280 && bounds.bottom >= -280)
                            window.setTimeout(requestMore, 140);
                    })
                    .catch(() => {})
                    .finally(() => { requestPending = false; });
            };
            this._scrollSentinel = sentinel;
            this._scrollObserver = new IntersectionObserver(entries => {
                if (entries.some(entry => entry.isIntersecting)) requestMore();
            }, { rootMargin: "280px 0px" });
            this._scrollObserver.observe(sentinel);
            return true;
        },
        detachScrollLoader() {
            this._scrollObserver?.disconnect();
            this._scrollObserver = null;
            this._scrollSentinel = null;
        },
        async initialize() { return await this.listPage(0,await this.pageSize()); },
        async list() { const previous=await this._read(),items=await this._purge(previous);if(items.length!==previous.length)await this._write(items);return items.sort((a,b)=>(b.startedUtc||"").localeCompare(a.startedUtc||"")).map(({resultText,...item})=>({...item,hasResult:Boolean(resultText)})); },
        async listPage(offset=0, limit=30) { const days=await this.retentionDays(),cutoff=new Date(Date.now()-days*86400000).toISOString(),page=await window.professionalHub.sessionFolder.readCanonicalCollectionPage("background-tasks.yaml",offset,limit,cutoff);const items=(page.items||[]).map(({resultText,...item})=>({...item,hasResult:Boolean(resultText),...(item.status==="Running"&&item.runtimeId!==this.runtimeId?{status:"Interrupted",message:"The app closed before this task finished. Local processing stopped with the browser."}:{})}));return {items,total:page.total??null,hasMore:Boolean(page.hasMore)}; },
        async start(title,fileName,handoff) { const now=new Date().toISOString(),task={id:crypto.randomUUID(),runtimeId:this.runtimeId,kind:handoff?.kind||"OCR",module:handoff?.module||"",mode:handoff?.mode||"",tolerance:handoff?.tolerance||"",sourceType:handoff?.sourceType||"",sourceFileName:handoff?.sourceFileName||"",draftText:String(handoff?.draftText||"").slice(0,100000),title:title||"Background task",fileName:fileName||"",destination:handoff?.destination||"income-expenses",useTemplate:Boolean(handoff?.useTemplate),status:"Running",progress:0,message:"Submitted to Task Center…",startedUtc:now,updatedUtc:now};await this._writeOne(task);return task.id; },
        async update(id,message,progress) { const task=await this._readOne(id);if(task){task.message=message;if(Number.isFinite(Number(progress)))task.progress=Math.max(0,Math.min(100,Number(progress)));task.updatedUtc=new Date().toISOString();await this._writeOne(task);} },
        async updateDraft(id,draftText) { const task=await this._readOne(id);if(task){task.draftText=String(draftText||"").slice(0,100000);task.updatedUtc=new Date().toISOString();await this._writeOne(task);} },
        async updateResult(id,resultText) { const task=await this._readOne(id);if(task){task.resultText=String(resultText||"").slice(0,100000);task.updatedUtc=new Date().toISOString();await this._writeOne(task);} },
        async finish(id,status,message,resultText) { const task=await this._readOne(id);if(task){task.status=status;task.progress=status==="Completed"?100:task.progress;task.message=message;if(typeof resultText==="string"&&resultText.trim())task.resultText=resultText.slice(0,100000);task.updatedUtc=new Date().toISOString();await this._writeOne(task);} },
        async get(id) { return await this._readOne(id); },
        async clearHistory() {
            // Task history is canonical YAML in the selected Local Folder / Drive.
            // The browserState cache is not the source of truth for this collection.
            const activeStatuses = new Set(["Queued", "Pending", "Running"]);
            const idsToDelete = [];
            let offset = 0;
            const pageSize = 100;
            while (true) {
                const page = await window.professionalHub.sessionFolder.readCanonicalCollectionPage(
                    "background-tasks.yaml", offset, pageSize
                );
                const items = page.items || [];
                for (const task of items) {
                    const status = String(task.status || "").trim();
                    const isCurrentRuntimeTask = status === "Running" && task.runtimeId === this.runtimeId;
                    if (!activeStatuses.has(status) || (status === "Running" && !isCurrentRuntimeTask)) {
                        idsToDelete.push(task.id);
                    }
                }
                offset += items.length;
                if (!page.hasMore || items.length === 0) break;
            }

            for (const id of idsToDelete) {
                await window.professionalHub.sessionFolder.deleteCanonicalCollectionItem("background-tasks.yaml", id);
            }

            const cached = await this._read();
            await window.professionalHub.browserState.set(
                this.key,
                cached.filter(task => !idsToDelete.includes(task.id))
            );
            window.dispatchEvent(new CustomEvent("ph-task-change"));
            return { deleted: idsToDelete.length };
        }
    },
    reminderHistory: {
        key: "missed",
        retentionKey: "reminderHistoryRetentionDays",
        cueDaysKey: "reminderCueDays",
        cueGapKey: "reminderCueGapDays",
        cueLastShownKey: "reminderCueLastShown",
        async cueDays() { const p=await window.professionalHub.browserState.get("preferences"),days=Number(p[this.cueDaysKey]);return [30,60,90,180].includes(days)?days:30; },
        async setCueDays(days) { const value=Number(days);if(![30,60,90,180].includes(value))throw new Error("Choose a supported reminder cue threshold.");await window.professionalHub.browserState.update("preferences",p=>({...p,[this.cueDaysKey]:value}));return value; },
        async cueGapDays() { const p=await window.professionalHub.browserState.get("preferences"),days=Number(p[this.cueGapKey]);return Number.isFinite(days)?days:14; },
        async setCueGapDays(days) { const value=Number(days);if(!Number.isFinite(value))throw new Error("Enter a numeric number of days.");await window.professionalHub.browserState.update("preferences",p=>({...p,[this.cueGapKey]:value}));return value; },
        async claimCue(ids, prefix) {
            const prefs=await window.professionalHub.browserState.get("preferences"),now=Date.now(),scope=String(prefix||"reminder"),last=Number(prefs[this.cueLastShownKey]||0),gap=await this.cueGapDays();
            if(!Array.isArray(ids)||now-last> -1 && now-last<gap*86400000)return null;
            const visible=ids.filter(id=>{const element=document.getElementById(`${scope}-${id}`);if(!element)return false;const rect=element.getBoundingClientRect();return rect.bottom>0&&rect.top<window.innerHeight&&rect.right>0&&rect.left<window.innerWidth;});
            if(!visible.length)return null;
            const id=visible[Math.floor(Math.random()*visible.length)];
            await window.professionalHub.browserState.update("preferences",p=>({...p,[this.cueLastShownKey]:now}));
            return {id,delayMs:1000+Math.floor(Math.random()*1001)};
        },
        async retentionDays() { const p=await window.professionalHub.browserState.get("preferences"),days=Number(p[this.retentionKey]);return [7,14,30,90,180].includes(days)?days:90; },
        async setRetentionDays(days) { const value=Number(days);if(![7,14,30,90,180].includes(value))throw new Error("Choose a supported history duration.");await window.professionalHub.browserState.update("preferences",p=>({...p,[this.retentionKey]:value}));await this.list();return value; },
        async _read() { const items=await window.professionalHub.browserState.get(this.key);return Array.isArray(items)?items:[]; },
        async _purge(items) { const cutoff=Date.now()-(await this.retentionDays())*86400000;return items.filter(x=>Date.parse(x.missedUtc)>=cutoff); },
        async listPage(offset=0,limit=30) { const days=await this.retentionDays(),cutoff=new Date(Date.now()-days*86400000).toISOString();return await window.professionalHub.sessionFolder.readCanonicalCollectionPage("missed-reminder-history.yaml",offset,limit,cutoff); },
        async list() { const prior=await this._read(),items=await this._purge(prior);if(items.length!==prior.length)await window.professionalHub.browserState.set(this.key,items);return items.sort((a,b)=>(b.missedUtc||"").localeCompare(a.missedUtc||"")); },
        async record(items) { const status=await window.professionalHub.sessionFolder.status();if(!status.mapped||!status.permissionGranted)return;const current=await this._purge(await this._read()),seen=new Set(current.map(x=>x.occurrenceId));for(const item of items||[]){const occurrenceId=`${item.id}:${item.scheduledLocal}`;if(seen.has(occurrenceId))continue;current.push({...item,occurrenceId,missedUtc:new Date().toISOString()});seen.add(occurrenceId);}await window.professionalHub.browserState.set(this.key,current.slice(-5000));window.dispatchEvent(new CustomEvent("ph-reminder-history-change")); },
        async clear() { await window.professionalHub.browserState.set(this.key,[]); }
    },
    ocr: {
        _rustoPromise: null,
        _rustoObjectUrls: [],
        _rustoCacheName: "professionalhub-rusto-ppocrv6-tiny-v0.4.2",
        _rustoBase: "https://huggingface.co/byrizki/rusto-models/resolve/main/ppocrv6-tiny/",
        async _reportOcrProgress(bridge, taskId, message) {
            if (taskId) window.professionalHub.tasks.update(taskId, message).catch(error => console.warn("Could not persist OCR progress.", error));
            if (bridge) bridge.invokeMethodAsync("OnOcrProgress", message).catch(() => {});
        },
        async _loadRustoAsset(fileName, bridge, taskId) {
            const url = this._rustoBase + fileName;
            let cache = null;
            try { if ("caches" in window) cache = await caches.open(this._rustoCacheName); }
            catch (error) { console.warn("OCR model cache is unavailable; downloading directly.", error); }
            let response = null;
            if (cache) {
                try {
                    const cached = await cache.match(url);
                    if (cached && cached.ok) response = cached;
                } catch { /* Continue with network fetch. */ }
            }
            if (!response) {
                await this._reportOcrProgress(bridge, taskId, `Downloading RustO! PP-OCRv6 Tiny ${fileName}…`);
                let lastError = null;
                // Retry once with Hugging Face's explicit download response. This also
                // avoids reusing a stale browser HTTP-cache response after a failed deploy.
                for (const requestUrl of [url, `${url}?download=true`]) {
                    try {
                        const downloaded = await fetch(requestUrl, {
                            mode: "cors", credentials: "omit", cache: "no-store", redirect: "follow"
                        });
                        if (!downloaded.ok) throw new Error(`HTTP ${downloaded.status} ${downloaded.statusText || ""}`.trim());
                        const blob = await downloaded.blob();
                        if (!blob.size) throw new Error("the server returned an empty file");
                        response = new Response(blob, { status: 200, headers: downloaded.headers });
                        break;
                    } catch (error) { lastError = error; }
                }
                if (!response) {
                    const detail = lastError?.message || String(lastError || "Unknown network error");
                    throw new Error(`Could not download RustO! OCR asset '${fileName}' from Hugging Face. ${detail}. Check internet access, proxy/firewall rules, and browser access to huggingface.co, then retry.`);
                }
                if (cache) {
                    try { await cache.put(url, response.clone()); }
                    catch (error) { console.warn("OCR model cache is unavailable; this session can still continue.", error); }
                }
            }
            const blob = await response.blob();
            if (!blob.size) throw new Error(`RustO! OCR asset '${fileName}' is empty. Clear the browser cache and retry.`);
            const objectUrl = URL.createObjectURL(blob);
            this._rustoObjectUrls.push(objectUrl);
            return objectUrl;
        },
        async _getRusto(bridge, taskId) {
            if (!this._rustoPromise) {
                this._rustoPromise = (async () => {
                    await this._reportOcrProgress(bridge, taskId, "Loading RustO! pure-Rust WebAssembly OCR runtime…");
                    // Runtime and worker are bundled and hosted by this application; no JS CDN is required.
                    const appBase = document.baseURI || window.location.href;
                    const apiUrl = new URL("js/rusto/rusto-web.js", appBase).href;
                    const importedApi = await import(apiUrl);
                    // The npm archive publishes a CommonJS entry point; esbuild may expose
                    // its exports through the ESM default namespace. Normalize both shapes.
                    const api = typeof importedApi.initialize === "function"
                        ? importedApi
                        : (importedApi.default && typeof importedApi.default.initialize === "function"
                            ? importedApi.default
                            : importedApi.default?.default);
                    if (typeof api?.initialize !== "function" || typeof api?.detectTextRgb !== "function") {
                        throw new Error("RustO browser bundle exports are invalid. Rebuild the local bundle and hard-refresh the application.");
                    }
                    await this._reportOcrProgress(bridge, taskId, "Preparing PP-OCRv6 Tiny detector and recognizer models…");
                    // Download sequentially so Task Center always shows the exact asset
                    // currently being fetched instead of racing three progress messages.
                    const detection = await this._loadRustoAsset("det.rten", bridge, taskId);
                    const recognition = await this._loadRustoAsset("rec.rten", bridge, taskId);
                    const dictionary = await this._loadRustoAsset("dict.txt", bridge, taskId);
                    await this._reportOcrProgress(bridge, taskId, "Initializing PP-OCRv6 Tiny in the browser…");
                    await api.initialize({
                        preset: "ppv6",
                        backend: "rusto-nn",
                        wasmUrl: new URL("js/rusto/rusto_nn_bg.wasm", appBase).href,
                        worker: false,
                        models: { detection, recognition, dictionary }
                    });
                    return api;
                })();
            }
            try { return await this._rustoPromise; }
            catch (error) {
                this._rustoPromise = null;
                for (const url of this._rustoObjectUrls) URL.revokeObjectURL(url);
                this._rustoObjectUrls = [];
                throw error;
            }
        },
        async _recognizePixels(width, height, imageData, bridge, taskId, tileNo, totalTiles) {
            const api = await this._getRusto(bridge, taskId);
            await this._reportOcrProgress(bridge, taskId, tileNo && totalTiles
                ? `Recognizing receipt section ${tileNo} of ${totalTiles} with PP-OCRv6 Tiny…`
                : "Recognizing document text with PP-OCRv6 Tiny…");
            // Canvas ImageData is RGBA (4 bytes per pixel), but RustO's
            // detectTextRgb API explicitly requires interleaved RGB (3 bytes per pixel).
            // Passing ImageData directly routes through a different decoder path and
            // causes channel/stride mismatches on receipt tiles.
            const rgba = imageData instanceof Uint8ClampedArray
                ? imageData
                : new Uint8ClampedArray(imageData);
            const rgb = new Uint8Array(width * height * 3);
            for (let source = 0, target = 0; source < rgba.length; source += 4) {
                rgb[target++] = rgba[source];
                rgb[target++] = rgba[source + 1];
                rgb[target++] = rgba[source + 2];
            }
            let timeoutId;
            const timeout = new Promise((_, reject) => {
                timeoutId = setTimeout(() => reject(new Error("RustO! OCR exceeded the 10-minute safety limit. The OCR runtime was closed; retry with a smaller image.")), 600000);
            });
            try {
                const results = await Promise.race([
                    api.detectTextRgb(rgb, width, height, width * 3, {
                        output: "lines",
                        autoUnwarp: false,
                        layoutReading: false
                    }),
                    timeout
                ]);
                return (Array.isArray(results) ? results : [])
                    .map(item => typeof item?.text === "string" ? item.text.trim() : "")
                    .filter(Boolean)
                    .join("\n");
            } catch (error) {
                if (/10-minute safety limit/.test(error?.message || "")) {
                    try { api.close?.(); } catch { }
                    this._rustoPromise = null;
                    for (const url of this._rustoObjectUrls) URL.revokeObjectURL(url);
                    this._rustoObjectUrls = [];
                }
                throw error;
            } finally { clearTimeout(timeoutId); }
        },
        async recognizeBase64(base64, extension) {
            const binary = atob(String(base64 || ""));
            const bytes = new Uint8Array(binary.length);
            for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
            return this.recognizeBytes(bytes, extension);
        },
        async enqueueImage(inputBytes, extension, fileName, taskTitle, handoff) {
            const bytes = inputBytes instanceof Uint8Array ? inputBytes : new Uint8Array(inputBytes || []);
            const taskId = await window.professionalHub.tasks.start(taskTitle || "Image OCR", fileName || "Uploaded image", {
                kind: "Image OCR", module: handoff?.module || "", draftText: handoff?.draftText || "", destination: handoff?.destination || "income-expenses", useTemplate: false
            });
            await window.professionalHub.tasks.update(taskId, "Image received. Preparing the local OCR runtime…", 3);
            // Deliberately detach OCR from the page event so the upload returns immediately.
            // The task is updated by the OCR progress bridge and remains reviewable in Task Center.
            Promise.resolve().then(async () => {
                try {
                    const text = await this.recognizeBytes(bytes, extension, null, taskTitle || "Image OCR", fileName || "Uploaded image", {
                        taskId, destination: handoff?.destination || "income-expenses", kind: "Image OCR", module: handoff?.module || ""
                    });
                    if (String(text || "").trim()) {
                        await window.professionalHub.tasks.finish(taskId, "Completed", "OCR finished. Choose Review result to append the extracted text to the import text box.", String(text));
                    } else {
                        await window.professionalHub.tasks.finish(taskId, "Failed", "OCR found no readable text. Try a sharper JPG or PNG image.");
                    }
                } catch (error) {
                    await window.professionalHub.tasks.finish(taskId, "Failed", error?.message || String(error));
                }
            });
            return taskId;
        },
        async recognizeBytes(inputBytes, extension, bridge, taskTitle, fileName, handoff) {
            const bytes = inputBytes instanceof Uint8Array ? inputBytes : new Uint8Array(inputBytes || []);
            const ext = String(extension || "").toLowerCase();
            const ownsTask = !handoff?.taskId;
            const taskId = handoff?.taskId || await window.professionalHub.tasks.start(taskTitle || "Document OCR", fileName || "", handoff);
            const complete = async text => { if (ownsTask) { const hasText = Boolean(String(text || "").trim()); await window.professionalHub.tasks.finish(taskId, hasText ? "Completed" : "Failed", hasText ? "OCR finished. The extracted text is saved; choose Review result to continue." : "OCR finished but found no readable text. Try a sharper image or better lighting.", text); } return text; };
            const failed = async error => { if (ownsTask) await window.professionalHub.tasks.finish(taskId, "Failed", error?.message || String(error)).catch(()=>{}); throw error; };
            const recognizeCanvas = async (canvas, tileNo, totalTiles) => {
                const context = canvas.getContext("2d", { willReadFrequently: true });
                if (!context) throw new Error("The image could not be prepared for OCR.");
                const pixels = context.getImageData(0, 0, canvas.width, canvas.height);
                return this._recognizePixels(canvas.width, canvas.height, pixels.data, bridge, taskId, tileNo, totalTiles);
            };
            try {
            if (ext === ".pdf" || ext === "pdf") {
                await this._loadPdfJs();
                const pdf = await window.pdfjsLib.getDocument({ data: bytes }).promise;
                const results = [];
                for (let pageNo = 1; pageNo <= pdf.numPages; pageNo++) {
                    const page = await pdf.getPage(pageNo);
                    const viewport = page.getViewport({ scale: 2.2 });
                    const canvas = document.createElement("canvas");
                    canvas.width = Math.ceil(viewport.width); canvas.height = Math.ceil(viewport.height);
                    const context = canvas.getContext("2d", { alpha: false });
                    context.fillStyle = "#fff"; context.fillRect(0, 0, canvas.width, canvas.height);
                    await page.render({ canvasContext: context, viewport }).promise;
                    const result = await recognizeCanvas(canvas);
                    if (result) results.push(result.trim());
                    canvas.width = 0; canvas.height = 0;
                }
                return complete(results.filter(Boolean).join("\n\n"));
            }
            const bitmap = await createImageBitmap(new Blob([bytes]));
            try {
                // Receipt photos often contain a large amount of irrelevant background.
                // Estimate the paper position from bright, low-saturation pixels in the
                // centre of the photo. Keep the full image when it looks like a flat scan.
                let cropX = 0, cropWidth = bitmap.width;
                if (bitmap.height > bitmap.width * 1.15 && bitmap.width >= 480) {
                    const probe = document.createElement("canvas");
                    const probeWidth = Math.min(360, bitmap.width);
                    const probeHeight = Math.max(1, Math.round(bitmap.height * probeWidth / bitmap.width));
                    probe.width = probeWidth; probe.height = probeHeight;
                    const probeContext = probe.getContext("2d", { willReadFrequently: true });
                    if (probeContext) {
                        probeContext.drawImage(bitmap, 0, 0, probeWidth, probeHeight);
                        const data = probeContext.getImageData(0, 0, probeWidth, probeHeight).data;
                        const startY = Math.floor(probeHeight * 0.05), endY = Math.floor(probeHeight * 0.98);
                        const scores = new Float32Array(probeWidth);
                        for (let x = 0; x < probeWidth; x++) {
                            let bright = 0, count = 0;
                            for (let y = startY; y < endY; y += 2) {
                                const i = (y * probeWidth + x) * 4;
                                const r = data[i], g = data[i + 1], b = data[i + 2];
                                const luminance = (r * 0.299) + (g * 0.587) + (b * 0.114);
                                if (luminance > 155 && Math.max(r, g, b) - Math.min(r, g, b) < 90) bright++;
                                count++;
                            }
                            scores[x] = count ? bright / count : 0;
                        }
                        const searchStart = Math.floor(probeWidth * 0.30), searchEnd = Math.ceil(probeWidth * 0.70);
                        let peakX = searchStart, peak = 0;
                        for (let x = searchStart; x < searchEnd; x++) if (scores[x] > peak) { peak = scores[x]; peakX = x; }
                        const edgeScore = Math.max(scores[0], scores[probeWidth - 1]);
                        // A narrow bright centre with dark surroundings is likely a receipt
                        // photographed on a desk. Do not crop ordinary full-page scans.
                        if (peak > 0.28 && edgeScore < peak * 0.75) {
                            const targetWidth = Math.min(probeWidth, Math.round(probeWidth * 0.52));
                            const centreX = Math.min(probeWidth - targetWidth / 2, Math.max(targetWidth / 2, peakX + probeWidth * 0.05));
                            const left = Math.max(0, Math.round(centreX - targetWidth / 2));
                            cropX = Math.round(left * bitmap.width / probeWidth);
                            cropWidth = Math.min(bitmap.width - cropX, Math.round(targetWidth * bitmap.width / probeWidth));
                        }
                    }
                    probe.width = 0; probe.height = 0;
                }
                // Do not upscale a narrow thermal receipt: interpolation adds no source
                // detail and can turn one tall receipt into several expensive, near-square
                // detector calls. PP-OCRv6 performs its own detector-side resizing.
                // Downscale only unusually wide images; preserve native pixels otherwise.
                const targetWidth = 800;
                const scale = Math.min(1, targetWidth / cropWidth);
                const prepared = document.createElement("canvas");
                prepared.width = Math.max(1, Math.round(cropWidth * scale));
                prepared.height = Math.max(1, Math.round(bitmap.height * scale));
                const context = prepared.getContext("2d", { willReadFrequently: true });
                if (!context) throw new Error("The image could not be prepared for OCR.");
                context.fillStyle = "#fff"; context.fillRect(0, 0, prepared.width, prepared.height);
                context.imageSmoothingEnabled = true;
                context.imageSmoothingQuality = "high";
                context.drawImage(bitmap, cropX, 0, cropWidth, bitmap.height, 0, 0, prepared.width, prepared.height);

                // Mild grayscale/contrast enhancement improves faded thermal printing
                // without applying a hard threshold that can erase thin characters.
                const enhanced = context.getImageData(0, 0, prepared.width, prepared.height);
                const px = enhanced.data;
                for (let i = 0; i < px.length; i += 4) {
                    const gray = px[i] * 0.299 + px[i + 1] * 0.587 + px[i + 2] * 0.114;
                    const value = Math.max(0, Math.min(255, (gray - 128) * 1.22 + 128));
                    px[i] = px[i + 1] = px[i + 2] = value;
                    px[i + 3] = 255;
                }
                context.putImageData(enhanced, 0, 0);

                // Keep a receipt as one tall input whenever it fits within a single PP-OCRv6 detection pass. This preserves the relationship between
                // adjacent item-description/price columns and avoids repeated detector passes.
                // Only very tall photos are split; tall narrow strips keep their native
                // width, so each detector input remains much smaller than a square tile.
                const tileHeight = 2400, overlap = 120;
                const totalTiles = Math.max(1, Math.ceil((prepared.height - overlap) / (tileHeight - overlap)));
                const results = [];
                for (let tile = 0, top = 0; top < prepared.height; tile++, top += tileHeight - overlap) {
                    const height = Math.min(tileHeight, prepared.height - top);
                    const section = document.createElement("canvas");
                    section.width = prepared.width; section.height = height;
                    const sectionContext = section.getContext("2d", { willReadFrequently: true });
                    if (!sectionContext) throw new Error("A receipt section could not be prepared for OCR.");
                    sectionContext.drawImage(prepared, 0, top, prepared.width, height, 0, 0, prepared.width, height);
                    if (bridge) bridge.invokeMethodAsync("OnOcrProgress", `Recognizing receipt section ${tile + 1} of ${totalTiles}…`).catch(() => {});
                    const text = await recognizeCanvas(section, tile + 1, totalTiles);
                    if (text && text.trim()) results.push(text.trim());
                    section.width = 0; section.height = 0;
                    if (top + height >= prepared.height) break;
                }
                prepared.width = 0; prepared.height = 0;
                return complete(results.join("\n\n"));
            } finally { bitmap.close(); }
            } catch (error) { return failed(error); }
        }
    },
    recordFocus: {
        async focus(recordId) {
            const targetId = String(recordId || "").trim();
            if (!targetId) return false;
            const locate = () => {
                const keyed = document.getElementById("record-" + targetId) || document.getElementById("reminder-" + targetId);
                if (keyed && keyed.getClientRects().length) {
                    keyed.scrollIntoView({ behavior: "smooth", block: "center", inline: "nearest" });
                    keyed.classList.add("ph-record-focus");
                    window.setTimeout(() => keyed.classList.remove("ph-record-focus"), 4500);
                    return true;
                }
                const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
                let node;
                while ((node = walker.nextNode())) {
                    if ((node.nodeValue || "").trim() !== targetId) continue;
                    const cell = node.parentElement;
                    if (!cell || !cell.getClientRects().length) continue;
                    const row = cell.closest('[role="row"],tr') || cell;
                    row.scrollIntoView({ behavior: "smooth", block: "center", inline: "nearest" });
                    row.classList.add("ph-record-focus");
                    window.setTimeout(() => row.classList.remove("ph-record-focus"), 4500);
                    return true;
                }
                return false;
            };
            for (let attempt = 0; attempt < 20; attempt++) {
                if (locate()) return true;
                await new Promise(resolve => window.setTimeout(resolve, 400));
            }
            window.professionalHub?.toast?.show("The requested record is not in the currently loaded list. Load more records or use the specialist search.", "warning");
            return false;
        }
    },
    toast: {
        // Toast placement is configurable here. Supported values:
        // "top-right" (default), "top-left", "top-center",
        // "bottom-right", "bottom-left", "bottom-center".
        // Keep the value in sync with the supported CSS position classes.
        configuration: {
            position: "bottom-center"
        },
        _observer: null,
        _feedbackSelector: ".ph-action-feedback,.ph-payment-feedback,.ph-sticky-status,.ph-task-center-error,.ph-task-inline-feedback,.ph-finance-import-status.error,.alert.alert-danger,.ph-error-banner,.ph-notice-error,#blazor-error-ui",
        _knownPersistentMessages: [
            "Your overview could not load from the selected data source. Check Data Source Settings, then try again."
        ],
        _publishKnownMessage: function (root) {
            if (!(root instanceof Element) || root.closest(".ph-toast-host")) return false;
            const normalize = value => String(value || "").replace(/\s+/g, " ").trim();
            const candidates = [root, ...root.querySelectorAll("*")];
            for (const message of this._knownPersistentMessages) {
                const target = candidates.find(element => normalize(element.innerText || element.textContent) === message);
                if (!target) continue;
                this.show(message, "error");
                target.remove();
                return true;
            }
            return false;
        },
        attach: function () {
            if (this._observer || !document.body) return;
            const publish = element => {
                if (!(element instanceof Element) || !element.matches(this._feedbackSelector)) return;
                // Never re-process the toast we just created: toast errors themselves use role=alert.
                if (element.closest(".ph-toast-host")) return;
                if (element.id === "blazor-error-ui" && getComputedStyle(element).display === "none") return;
                const message = (element.innerText || element.textContent || "").trim();
                if (!message || element.dataset.phToastMessage === message) return;
                element.dataset.phToastMessage = message;
                const type = element.matches(".error,.alert-danger,.ph-task-center-error") ? "error"
                    : element.matches(".warning") ? "warning"
                    : element.matches(".success") ? "success" : "info";
                this.show(message, type);
                element.remove();
            };
            const scan = node => {
                if (!(node instanceof Element) || node.closest(".ph-toast-host")) return;
                if (this._publishKnownMessage(node)) return;
                publish(node);
                node.querySelectorAll(this._feedbackSelector).forEach(publish);
                // Catch registered legacy messages even when they have no alert role or class.
                this._publishKnownMessage(node);
            };
            document.querySelectorAll(this._feedbackSelector).forEach(publish);
            this._publishKnownMessage(document.body);
            this._observer = new MutationObserver(records => {
                for (const record of records) {
                    if (record.type === "characterData") scan(record.target.parentElement);
                    if (record.type === "attributes" && record.target instanceof Element) scan(record.target);
                    for (const node of record.addedNodes) scan(node);
                }
            });
            this._observer.observe(document.body, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ["class", "style", "hidden"] });
        },
        show: function (message, type) {
            const allowed = ["success", "error", "warning", "info"];
            type = allowed.includes(type) ? type : "info";
            let host = document.getElementById("ph-toast-host");
            if (!host) {
                host = document.createElement("div"); host.id = "ph-toast-host";
                host.className = "ph-toast-host"; host.setAttribute("aria-live", "polite"); host.setAttribute("aria-atomic", "false");
                document.body.appendChild(host);
            }
            const positions = ["top-right", "top-left", "top-center", "bottom-right", "bottom-left", "bottom-center"];
            const configuredPosition = positions.includes(this.configuration?.position) ? this.configuration.position : "top-right";
            host.className = "ph-toast-host ph-toast-host-" + configuredPosition;
            const toast = document.createElement("section"); toast.className = "ph-toast ph-toast-" + type; toast.style.setProperty("--ph-toast-tone", ({ success: "#16864b", error: "#c62828", warning: "#a86400", info: "#2878d0" })[type]); toast.setAttribute("role", type === "error" ? "alert" : "status"); toast.setAttribute("aria-atomic", "true");
            const icon = document.createElement("span"); icon.className = "ph-toast-icon"; icon.setAttribute("aria-hidden", "true"); icon.textContent = ({ success: "✓", error: "!", warning: "!", info: "i" })[type];
            const content = document.createElement("div"); content.className = "ph-toast-content";
            const title = document.createElement("strong"); title.className = "ph-toast-title"; title.textContent = type === "error" && String(message || "").toLowerCase().includes("google drive") ? "Google Drive connection failed" : ({ success: "Completed", error: "Action needs attention", warning: "Please check", info: "Professional Hub" })[type];
            const text = document.createElement("span"); text.className = "ph-toast-text"; text.textContent = String(message || "");
            content.append(title, text);
            if (type === "error" && String(message || "").toLowerCase().includes("unexpected error occurred")) {
                const reload = document.createElement("button");
                reload.type = "button"; reload.className = "ph-toast-action"; reload.textContent = "Reload page";
                reload.addEventListener("click", () => window.location.reload());
                content.append(reload);
            }
            const close = document.createElement("button"); close.type = "button"; close.className = "ph-toast-close"; close.setAttribute("aria-label", "Dismiss notification"); close.textContent = "×";
            const progress = document.createElement("span"); progress.className = "ph-toast-progress";
            toast.append(icon, content, close, progress); host.prepend(toast);
            let remaining = type === "error" ? 5000 : type === "warning" ? 5000 : 2500;
            let startedAt = performance.now();
            let timer;
            const dismiss = (immediate = false) => {
                if (!toast.isConnected) return;
                window.clearTimeout(timer);
                if (immediate) { toast.remove(); return; }
                toast.classList.add("ph-toast-leave");
                window.setTimeout(() => toast.remove(), 220);
            };
            const pause = () => {
                if (!timer) return;
                window.clearTimeout(timer);
                timer = null;
                remaining = Math.max(0, remaining - (performance.now() - startedAt));
                progress.style.animationPlayState = "paused";
            };
            const resume = () => {
                if (timer || !toast.isConnected) return;
                startedAt = performance.now();
                progress.style.animationPlayState = "running";
                timer = window.setTimeout(dismiss, remaining);
            };
            close.addEventListener("click", dismiss, { once: true });
            toast.addEventListener("mouseenter", pause);
            toast.addEventListener("mouseleave", resume);
            toast.addEventListener("focusin", pause);
            toast.addEventListener("focusout", event => { if (!(event.relatedTarget instanceof Node) || !toast.contains(event.relatedTarget)) resume(); });
            progress.style.animationDuration = remaining + "ms";
            timer = window.setTimeout(dismiss, remaining);
            toast._dismissToast = () => dismiss(true);
            while (host.children.length > 4) host.lastElementChild._dismissToast?.();
        }
    },
    reminders: {
        _notes: [], _timer: null, _lastFired: new Set(), _ephemeralClaims: new Set(), _worker: null, _examBridge: null,
        requestPermission: async function () {
            if (!("Notification" in window)) return "This browser does not support notifications.";
            const permission = await Notification.requestPermission();
            return permission === "granted" ? "Browser notifications enabled." : "Notification permission was not granted.";
        },
        permissionStatus: function () { return "Notification" in window ? Notification.permission : "unsupported"; },
        validate: function (expression) {
            const fields = String(expression || "").trim().split(/\s+/);
            if (fields.length !== 5) return false;
            const ranges = [[0,59],[0,23],[1,31],[1,12],[0,7]];
            return fields.every((field, index) => field.split(",").every(part => {
                const step = part.split("/"); if (step.length > 2 || (step.length === 2 && (!/^\d+$/.test(step[1]) || +step[1] < 1))) return false;
                const base = step[0]; if (base === "*") return true;
                const range = base.split("-"); if (range.length > 2) return false;
                return range.every(v => /^\d+$/.test(v) && +v >= ranges[index][0] && +v <= ranges[index][1]) && (range.length === 1 || +range[0] <= +range[1]);
            }));
        },
        _matches: function (expression, date) {
            if (!this.validate(expression)) return false;
            const fields = expression.trim().split(/\s+/);
            const values = [date.getMinutes(), date.getHours(), date.getDate(), date.getMonth()+1, date.getDay()];
            const matchesField = (field, value, index) => field.split(",").some(part => {
                const [base, stepText] = part.split("/"); const step = stepText ? Number(stepText) : 1;
                if (base === "*") return value % step === 0;
                const range = base.split("-").map(Number);
                const min = range[0];
                const max = range.length === 2 ? range[1] : (stepText ? [59,23,31,12,7][index] : range[0]);
                const normalizedValue = index === 4 && base !== "*" && value === 0 && max === 7 ? 7 : value;
                return normalizedValue >= min && normalizedValue <= max && (normalizedValue-min)%step===0;
            });
            const minuteHourMonth = matchesField(fields[0],values[0],0) && matchesField(fields[1],values[1],1) && matchesField(fields[3],values[3],3);
            const domWildcard = fields[2] === "*", dowWildcard = fields[4] === "*";
            const dayMatches = domWildcard && dowWildcard ? true : domWildcard ? matchesField(fields[4],values[4],4) : dowWildcard ? matchesField(fields[2],values[2],2) : (matchesField(fields[2],values[2],2) || matchesField(fields[4],values[4],4));
            return minuteHourMonth && dayMatches;
        },
        async configure(notes) {
            this._notes = Array.isArray(notes) ? notes : [];
            if (this._timer) window.clearInterval(this._timer);
            if (this._worker) this._worker.terminate();
            try {
                const notificationState = await window.professionalHub.browserState.get("notifications");
                this._worker = new Worker(new URL("js/shared-scheduler-worker.js", document.baseURI));
                this._worker.onmessage = async event => {
                    if (event.data?.type === "due") this._notifyDue(event.data.notes || []);
                    if (event.data?.type === "missed") await window.professionalHub.reminderHistory.record(event.data.reminders || []).catch(error=>console.warn("Could not persist missed reminders.",error));
                    if (event.data?.type === "inventoryDue") await this._notifyInventoryDue(event.data.items || []);
                    if (event.data?.type === "vaultDue") await this._notifyVaultDue(event.data.items || []);
                    if (event.data?.type === "checkpoint") { const status=await window.professionalHub.sessionFolder.status();if(status.mapped&&status.permissionGranted)await window.professionalHub.browserState.update("notifications",state=>({...state,schedulerLastRunUtc:event.data.utc})).catch(()=>{}); if(this._examBridge)this._examBridge.invokeMethodAsync("ReconcileScheduledExamsAsync").catch(()=>{}); }
                };
                const last = notificationState.schedulerLastRunUtc || null;
                this._worker.postMessage({ type: "configure", notes: this._notes, lastRunUtc: last });
            } catch {
                // Minimal main-thread scheduling for browsers that disallow workers.
                const evaluate = () => {
                    const now = new Date();
                    const minuteKey = now.getFullYear()+"-"+(now.getMonth()+1)+"-"+now.getDate()+"-"+now.getHours()+"-"+now.getMinutes();
                    const inWindow = note => {
                        const day = [now.getFullYear(),String(now.getMonth()+1).padStart(2,"0"),String(now.getDate()).padStart(2,"0")].join("-");
                        return day >= (note.startDate || "0000-00-00") && (note.noExpiry || day <= (note.endDate || "9999-99-99"));
                    };
                    const due = this._notes.filter(note => {
                        if (!note.isScheduled || !inWindow(note)) return false;
                        if (note.repeatMode === "once") {
                            if (!note.scheduledAtLocal) return false;
                            const planned = new Date(note.scheduledAtLocal);
                            if (Number.isNaN(planned.getTime()) || planned.getFullYear() !== now.getFullYear() ||
                                planned.getMonth() !== now.getMonth() || planned.getDate() !== now.getDate() ||
                                planned.getHours() !== now.getHours() || planned.getMinutes() !== now.getMinutes()) return false;
                            const onceKey = note.id + ":once";
                            if (this._lastFired.has(onceKey)) return false;
                            this._lastFired.add(onceKey);
                            return true;
                        }
                        if (!this.validate(note.cron) || !this._matches(note.cron, now)) return false;
                        const repeatKey = note.id + ":" + minuteKey;
                        if (this._lastFired.has(repeatKey)) return false;
                        this._lastFired.add(repeatKey);
                        return true;
                    });
                    this._notifyDue(due);
                };
                evaluate(); this._timer = window.setInterval(evaluate, 15000);
            }
        },
        _notifyDue: function (notes) {
            for (const note of notes) {
                if ("Notification" in window && Notification.permission === "granted") new Notification(note.title || "Professional Hub reminder", { body: note.body || "You have a scheduled reminder." });
                if (window.professionalHub?.toast?.show) window.professionalHub.toast.show((note.title || "Reminder") + (note.body ? ": " + note.body : ""), "info");
            }
        }
    },
    stickyNotes: {
        attach: function (bridge) {
            this._bridge = bridge;
            if (this._attached) return; this._attached = true;
            const editor = target => target instanceof Element ? target.closest(".ph-live-sticky-body[contenteditable='true']") : null;
            const serialize = root => {
                const walk = node => {
                    if (node.nodeType === Node.TEXT_NODE) return node.nodeValue || "";
                    if (!(node instanceof Element)) return "";
                    if (node.matches("a[data-stamp]")) return `[[datetime:${node.dataset.stamp}]]`;
                    if (node.tagName === "BR") return "\n";
                    if (node.tagName === "UL" || node.tagName === "OL") return [...node.children].filter(x => x.tagName === "LI").map((li,i) => `${node.tagName === "UL" ? "•" : Number(node.getAttribute("start")||1)+i+"."} ${[...li.childNodes].map(walk).join("").trim()}`).join("\n");
                    const value = [...node.childNodes].map(walk).join("");
                    return ["DIV","P"].includes(node.tagName) ? value + "\n" : value;
                };
                return [...root.childNodes].map(walk).join("").replace(/\n+$/," ").trimEnd();
            };
            document.addEventListener("input", event => { const field=editor(event.target);if(field)this._bridge?.invokeMethodAsync("OnStickyBodyInput",field.id.slice(5),serialize(field)).catch(()=>{}); });
            document.addEventListener("click", event => { const link=event.target instanceof Element?event.target.closest("a.ph-sticky-inline-date[data-stamp]"):null;if(!link)return;event.preventDefault();const field=link.closest(".ph-live-sticky-body");if(field)this._bridge?.invokeMethodAsync("OpenStickyDateLink",field.id.slice(5),link.dataset.stamp).catch(()=>{}); });
            document.addEventListener("paste", event => { if(!editor(event.target))return;event.preventDefault();const text=event.clipboardData?.getData("text/plain")||"";document.execCommand("insertText",false,text); });
            document.addEventListener("keydown", event => {
                const field=editor(event.target);if(!field)return;
                if(event.key==="Tab"){event.preventDefault();document.execCommand(event.shiftKey?"outdent":"indent");}
            });
        },
        setInventory: function (items) {
            if (this._worker) this._worker.postMessage({ type:"inventory", items:Array.isArray(items) ? items : [] });
        },
        async setVaultDates(items) { const values=Array.isArray(items)?items:[];const state=await window.professionalHub.browserState.get("notifications");let changed=false;for(const item of values)if(item.snoozedUntilUtc&&Date.parse(item.snoozedUntilUtc)>Date.now()){const prefix=`ph.vault.alert:${item.recordId}:${item.kind}:${item.date}:`;for(const key of Object.keys(state))if(key.startsWith(prefix)){delete state[key];changed=true;}}if(changed)await window.professionalHub.browserState.set("notifications",state);if(this._worker)this._worker.postMessage({type:"vaultDates",items:values}); },
        attachExamReconciler: function (bridge) { this._examBridge=bridge; },
        async _notifyInventoryDue(items) {
            for (const item of items) if (window.professionalHub?.toast?.show) {
                const key=`ph.stock.alert:${item.id}:${item.updatedUtc||""}`;if(!await this._claimNotification(key))continue;
                const owner = item.personName ? ` for ${item.personName}` : "";
                window.professionalHub.toast.show(`Low stock: ${item.name}${owner} · ${item.quantity} ${item.unit} left`, "info");
            }
        },
        async _claimNotification(key) { const source=await window.professionalHub.sessionFolder.status();if(!source.mapped||!source.permissionGranted){if(this._ephemeralClaims.has(key))return false;this._ephemeralClaims.add(key);return true;}const state=await window.professionalHub.browserState.get("notifications");if(state[key]==="1")return false;state[key]="1";await window.professionalHub.browserState.set("notifications",state);return true; },
        async _notifyVaultDue(items) { for(const item of items)await this.showVaultReminder(item); },
        async showVaultReminder(item){if(!item||!window.professionalHub?.toast?.show)return;const stage=item.stage||(item.days<0?"Overdue":item.days===0?"Due":item.days===1?"1 day":item.days<=7?"7 days":"30 days");const key=`ph.vault.alert:${item.recordId}:${item.kind}:${item.date}:${stage}`;if(!await this._claimNotification(key))return;window.professionalHub.toast.show(`${item.name}: ${item.kind.toLowerCase()} date ${item.date} is ${item.days<0?`overdue by ${-item.days} days`:item.days===0?"due today":`due in ${item.days} days`}.`,"info");},
        insertList: function (id, numbered) {
            const field = document.getElementById(id); if (!(field instanceof HTMLElement) || !field.isContentEditable) return;
            field.focus(); document.execCommand(numbered ? "insertOrderedList" : "insertUnorderedList"); field.dispatchEvent(new InputEvent("input", { bubbles: true, inputType:"insertText" }));
        },
        insertDateTime: function (id) {
            const field = document.getElementById(id); if (!(field instanceof HTMLElement) || !field.isContentEditable) return;
            const now=new Date(),pad=value=>String(value).padStart(2,"0"),stamp=`${now.getFullYear()}-${pad(now.getMonth()+1)}-${pad(now.getDate())} ${pad(now.getHours())}:${pad(now.getMinutes())}`;
            const link=document.createElement("a");link.href="#";link.className="ph-sticky-inline-date";link.dataset.stamp=stamp;link.textContent=`↗ ${stamp}`;
            const selection=getSelection();if(!selection?.rangeCount||!field.contains(selection.anchorNode)){field.focus();const range=document.createRange();range.selectNodeContents(field);range.collapse(false);selection?.removeAllRanges();selection?.addRange(range);}
            selection?.getRangeAt(0).deleteContents();selection?.getRangeAt(0).insertNode(link);selection?.collapseToEnd();field.dispatchEvent(new InputEvent("input", { bubbles:true,inputType:"insertText" }));
        },
        indent: function (id, reverse) {
            const field = typeof id === "string" ? document.getElementById(id) : null; if (!(field instanceof HTMLElement) || !field.isContentEditable) return;
            field.focus();document.execCommand(reverse?"outdent":"indent");field.dispatchEvent(new InputEvent("input",{bubbles:true,inputType:"insertText"}));
        }
    },
    connectivity: {
        _bridge: null, _initialized: false, _mode: "offline", _policy: "manual", _fetchGuarded: false, _nativeFetch: null,
        _snapshot: function () { return { mode:this._mode, connected:navigator.onLine, policy:this._policy }; },
        _publish: function () { if (this._bridge) this._bridge.invokeMethodAsync("ConnectivityChanged", this._snapshot()).catch(() => {}); },
        async getPolicy() { const prefs=await window.professionalHub.browserState.get("preferences");return prefs.connectivityPolicy==="automatic"?"automatic":"manual"; },
        getSnapshot: function () { return this._snapshot(); },
        fetchGoogleSigningKeys: function (cacheMode) {
            const url = "https://www.googleapis.com/oauth2/v3/certs";
            if (!this._nativeFetch) throw new Error("Google sign-in network access is not initialized yet.");
            return this._nativeFetch(url, { method: "GET", mode: "cors", credentials: "omit", cache: cacheMode === "reload" ? "reload" : "default" });
        },
        async setPolicy(policy) { this._policy=policy==="automatic"?"automatic":"manual";await window.professionalHub.browserState.update("preferences",p=>({...p,connectivityPolicy:this._policy}));this._publish();return this._policy; },
        async initialize(bridge) {
            this._bridge = bridge;
            // Authentication must be able to fetch Google's signing keys before
            // a user has selected a feature-data source. Capture native fetch
            // before any browser-state reads or writes can fail for that reason.
            if (!this._nativeFetch) this._nativeFetch = window.fetch.bind(window);
            if (!this._fetchGuarded) {
                window.fetch = (input, init) => {
                    const requestUrl = new URL(typeof input === "string" ? input : input?.url || String(input), window.location.href);
                    // The selected Google Drive source is where the user's data
                    // lives, so its storage and identity requests must keep working
                    // in Disconnected Mode. That mode still blocks optional remote
                    // integrations such as weather and provider-backed search.
                    const requiredStorageOrigins = new Set([
                        "https://accounts.google.com",
                        "https://oauth2.googleapis.com",
                        "https://www.googleapis.com",
                        "https://openidconnect.googleapis.com"
                    ]);
                    if (requestUrl.origin !== window.location.origin && !requiredStorageOrigins.has(requestUrl.origin) && this._mode !== "online")
                        return Promise.reject(new TypeError("Network request blocked by Disconnected Mode. Switch to Online Mode to continue."));
                    return this._nativeFetch(input, init);
                };
                this._fetchGuarded = true;
            }
            try { this._policy = await this.getPolicy(); } catch { this._policy = "manual"; }
            if (!this._initialized) {
                this._initialized = true;
                let prefs = {};
                try { prefs = await window.professionalHub.browserState.get("preferences"); } catch { }
                this._mode = prefs.connectivityMode === "online" ? "online" : "offline";
                if (this._policy === "automatic") this._mode = navigator.onLine ? "online" : "offline";
                await window.professionalHub.browserState.update("preferences",p=>({...p,connectivityMode:this._mode})).catch(()=>{});
                await window.professionalHub.browserState.update("notifications",p=>({...p,lastNetwork:navigator.onLine?"online":"offline"})).catch(()=>{});
                window.addEventListener("online", () => {
                    if (this._policy === "automatic") this._setMode("online");
                    window.professionalHub.browserState.update("notifications",p=>({...p,lastNetwork:"online"})).catch(()=>{});
                    this._publish();
                });
                window.addEventListener("offline", () => {
                    window.professionalHub.browserState.update("notifications",p=>({...p,lastNetwork:"offline"})).catch(()=>{});
                    if (this._policy === "automatic") this._setMode("offline");
                    else this._publish();
                });
            }
            return this._snapshot();
        },
        async _setMode(mode) {
            const nextMode = mode === "online" ? "online" : "offline";
            if (nextMode === "offline" && this._mode === "online") {
                try { await window.professionalHub.browserState.update("preferences", p => ({ ...p, connectivityMode: nextMode })); }
                catch (error) { console.warn("Disconnected Mode will apply for this session but could not be saved to the selected data source.", error); }
            }
            this._mode = nextMode;
            this._publish();
            const notice = this._mode === "online"
                ? (navigator.onLine ? "Online Mode enabled." : "Online Mode selected. No network is available right now; network features will work when the connection returns.")
                : "Disconnected Mode enabled. Local features remain available.";
            if (window.professionalHub?.toast?.show) window.professionalHub.toast.show(notice, "info");
            if (nextMode !== "offline") {
                try { await window.professionalHub.browserState.update("preferences", p => ({ ...p, connectivityMode: this._mode })); }
                catch (error) { console.warn("Connectivity mode changed for this session but could not be saved to the selected data source.", error); }
            }
        },
        async toggle() {
            await this._setMode(this._mode === "offline" ? "online" : "offline");
            return this._snapshot();
        }
    },
    footerMotion: {
        _attached: false,
        attach: function () {
            if (this._attached) return;
            this._attached = true;
            let previous = window.scrollY;
            const footer = document.querySelector("footer.ph-scroll-footer");
            if (!footer) return;
            const update = () => {
                const current = window.scrollY;
                const movingDown = current > previous + 2;
                const visible = current > 100 && movingDown;
                footer.dataset.visible = visible ? "true" : "false";
                footer.setAttribute("aria-hidden", visible ? "false" : "true");
                previous = current;
            };
            window.addEventListener("scroll", update, { passive: true });
            update();
        }
    },
    theme: {
        apply: function (value, accent, foreground, background, applyFullBackground) {
            const themes = new Set(["light","dark","high-contrast","dracula","nord","monokai","one-dark","solarized-light","solarized-dark","github-light","github-dark","tokyo-night","catppuccin-mocha","catppuccin-latte","gruvbox-dark","gruvbox-light","rose-pine","abyss","quiet-light","cobalt2"]);
            const accents = { teal:"#147d72", blue:"#2878d0", violet:"#7957c8", purple:"#9b59b6", cyan:"#0891b2", green:"#17834b", lime:"#65a30d", yellow:"#ca8a04", orange:"#ea580c", red:"#dc2626", pink:"#db2777", rose:"#e11d48" };
            const root = document.documentElement;
            root.dataset.theme = themes.has(value) ? value : "light";
            const palette = getComputedStyle(root);
            const surface = palette.getPropertyValue("--ph-surface").trim() || "#ffffff";
            const page = palette.getPropertyValue("--ph-page").trim() || "#f5f8fc";
            const text = palette.getPropertyValue("--ph-text").trim() || "#172b4d";
            const muted = palette.getPropertyValue("--ph-muted").trim() || "#64748b";
            const border = palette.getPropertyValue("--ph-border").trim() || "#d7e0ea";
            const selectedAccent = accents[accent] || accents.teal;
            const validColor = color => /^#[0-9a-f]{6}$/i.test(color || "");
            root.style.setProperty("--ph-user-accent", selectedAccent);
            root.style.setProperty("--ph-link", selectedAccent);
            root.style.setProperty("--ph-focus", selectedAccent);
            root.style.setProperty("--ph-surface", validColor(background) ? background : surface);
            root.style.setProperty("--ph-panel", validColor(background) ? background : surface);
            root.style.setProperty("--ph-text", validColor(foreground) ? foreground : text);
            root.style.setProperty("--ph-muted", muted);
            root.style.setProperty("--ph-border", border);
            root.style.setProperty("--ph-user-foreground", validColor(foreground) ? foreground : text);
            root.style.setProperty("--ph-user-background", validColor(background) ? background : surface);
            root.dataset.userFullBackground = applyFullBackground ? "true" : "false";
            root.style.setProperty("--ph-page-user", applyFullBackground && validColor(background) ? background : page);
            root.style.colorScheme = /light/.test(value) && !/dark/.test(value) ? "light" : "dark";
            return true;
        }
    }
});

