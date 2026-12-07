window.professionalHub = window.professionalHub || {};
window.professionalHub.career = {
  getGroupDocumentOrder() {
    try { return JSON.parse(localStorage.getItem("professionalhub.career.group-order.v1") || "{}"); }
    catch { return {}; }
  },
  saveGroupDocumentOrder(group, keys) {
    const allowedGroups = ["Career", "Academic", "Identity", "Insurance & policies"];
    if (!allowedGroups.includes(group)) return;
    const clean = [...new Set((Array.isArray(keys) ? keys : []).filter(key => typeof key === "string" && /^career\/\d{2}$/.test(key)))];
    const all = this.getGroupDocumentOrder();
    all[group] = clean;
    localStorage.setItem("professionalhub.career.group-order.v1", JSON.stringify(all));
  },



  versionSegments(category) {
    const groups = {
      "Resume":["Career","Resume"],"Photograph":["Career","Identity","Photograph"],
      "Bonafide Certificate":["Career","Academic","Bonafide Certificate"],"Transfer Certificate (TC)":["Career","Academic","Transfer Certificate"],
      "Marks / Memorandum Certificate":["Career","Academic","Marks and Memorandums"],"Convocation Certificate":["Career","Academic","Convocation"],
      "Semester-wise Marksheet Certificate":["Career","Academic","Semester Marksheets"],"Conduct Certificate":["Career","Academic","Conduct"],
      "Experience Document":["Career","Experience","Experience Documents"],"Offer Letter":["Career","Experience","Offer Letters"],
      "Appointment Letter":["Career","Experience","Appointment Letters"],"Appraisal Letter":["Career","Experience","Appraisal Letters"],
      "Relieving Letter":["Career","Experience","Relieving Letters"],"Awards & Achievements":["Career","Achievements","Awards"],
      "Certification Achievements":["Career","Achievements","Certifications"],"Aadhaar Card":["Career","Identity","Aadhaar"],
      "PAN":["Career","Identity","PAN"],"Driving Licence":["Career","Identity","Driving Licence"],"RC Book":["Career","Identity","Vehicle Registration"],
      "Gas Connection":["Career","Identity","Gas Connection"],"PRAN Account":["Career","Identity","PRAN Account"],
      "General Insurance":["Career","Insurance","General Insurance"],"Car Insurance":["Career","Insurance","Car Insurance"],
      "Bike Insurance":["Career","Insurance","Bike Insurance"]
    };
    return groups[category] || ["Career","Other Records"];
  },
  async careerRecordDirectory(category, key, create = false) {
    const storage = window.professionalHub?.sessionFolder;
    if (!storage?.handle)
      throw new Error("No data source is active. Open Settings → Data & Features and check the Google Drive connection.");
    // requireRoot performs the authoritative permission check. Do not replace its
    // provider-specific Google Drive expiry/authorization message with a generic one.
    let directory = await storage.requireRoot(false);
    for (const segment of [...this.versionSegments(category), storage.safeFileName(key.replaceAll("/", "-"))])
      directory = await storage.childDirectory(directory, segment, true);
    return directory;
  },
  async prepareVersion(category, key, record) {
    const directory = await this.careerRecordDirectory(category, key, true);
    const entries = [];
    for await (const [name, entry] of directory.entries())
      if (entry && typeof entry.entries === "function" && /^V\d+$/.test(name)) entries.push(Number(name.slice(1)));
    let current = 0;
    try {
      const pointer = window.professionalHub.yaml.parse(await (await (await directory.getFileHandle("current.yaml")).getFile()).text());
      current = Number(pointer.currentVersion || 0);
    } catch (error) { if (error?.name !== "NotFoundError") throw error; }
    const version = Math.max(current, ...entries, 0) + 1;
    const versionDirectory = await window.professionalHub.sessionFolder.childDirectory(directory, "V" + version, true);
    const safeName = record.originalFileName ? window.professionalHub.sessionFolder.safeFileName(record.originalFileName) : null;
    if (safeName && record.fileContentBase64) await window.professionalHub.sessionFolder.writeBinary(versionDirectory, safeName, record.fileContentBase64);
    const snapshot = { ...record, key, version, fileContentBase64: null, savedUtc: new Date().toISOString() };
    await window.professionalHub.sessionFolder.writeYamlInDirectory(versionDirectory, "record.yaml", snapshot);
    const manifest = { key, category, version, fileName: safeName, mimeType: record.mimeType || "", savedUtc: snapshot.savedUtc, deleted: !!record.deleted };
    await window.professionalHub.sessionFolder.writeYamlInDirectory(versionDirectory, "version.yaml", manifest);
    return { key, category, version, fileName: safeName };
  },
  async commitVersion(token) {
    if (!token?.key || !Number.isInteger(token.version)) throw new Error("The prepared document version is invalid.");
    const directory = await this.careerRecordDirectory(token.category, token.key, false);
    await window.professionalHub.sessionFolder.writeYamlInDirectory(directory, "current.yaml", {
      key: token.key, category: token.category, currentVersion: token.version, updatedUtc: new Date().toISOString()
    });
    return token.version;
  },
  async listVersions(category, key) {
    const directory = await this.careerRecordDirectory(category, key, true);
    let pointer;
    try { pointer = window.professionalHub.yaml.parse(await (await (await directory.getFileHandle("current.yaml")).getFile()).text()); }
    catch (error) { if (error?.name === "NotFoundError") return []; throw error; }
    const result = [];
    for (let version = Number(pointer.currentVersion || 0); version >= 1; version--) {
      try {
        const folder = await window.professionalHub.sessionFolder.childDirectory(directory, "V" + version, false);
        if (!folder) continue;
        const manifest = window.professionalHub.yaml.parse(await (await (await folder.getFileHandle("version.yaml")).getFile()).text());
        result.push(manifest);
      } catch (error) { if (error?.name !== "NotFoundError") throw error; }
    }
    return result.map(item => Number(item.version));
  },
  async readVersion(category, key, version) {
    const directory = await this.careerRecordDirectory(category, key, false);
    const folder = await window.professionalHub.sessionFolder.childDirectory(directory, "V" + Number(version), false);
    if (!folder) throw new Error("That document version is not available.");
    const record = window.professionalHub.yaml.parse(await (await (await folder.getFileHandle("record.yaml")).getFile()).text());
    if (record.originalFileName) {
      try { record.fileContentBase64 = await window.professionalHub.sessionFolder.readBinary(folder, record.originalFileName); }
      catch (error) { if (error?.name !== "NotFoundError") throw error; }
    }
    return record;
  },
  async saveToConfiguredFolder(category, fileName, mimeType, base64) {
    const storage = window.professionalHub?.sessionFolder;
    if (!storage?.handle || !(await storage.hasPermission(false)))
      throw new Error("Reconnect your configured data source in Settings before saving this file.");
    const groups = {
      "Resume":["Career","Resume"],"Photograph":["Career","Identity","Photograph"],
      "Bonafide Certificate":["Career","Academic","Bonafide Certificate"],"Transfer Certificate (TC)":["Career","Academic","Transfer Certificate"],
      "Marks / Memorandum Certificate":["Career","Academic","Marks and Memorandums"],"Convocation Certificate":["Career","Academic","Convocation"],
      "Semester-wise Marksheet Certificate":["Career","Academic","Semester Marksheets"],"Conduct Certificate":["Career","Academic","Conduct"],
      "Experience Document":["Career","Experience","Experience Documents"],"Offer Letter":["Career","Experience","Offer Letters"],
      "Appointment Letter":["Career","Experience","Appointment Letters"],"Appraisal Letter":["Career","Experience","Appraisal Letters"],
      "Relieving Letter":["Career","Experience","Relieving Letters"],"Awards & Achievements":["Career","Achievements","Awards"],
      "Certification Achievements":["Career","Achievements","Certifications"],"Aadhaar Card":["Career","Identity","Aadhaar"],
      "PAN":["Career","Identity","PAN"],"Driving Licence":["Career","Identity","Driving Licence"],"RC Book":["Career","Identity","Vehicle Registration"],
      "Gas Connection":["Career","Identity","Gas Connection"],"PRAN Account":["Career","Identity","PRAN Account"],
      "General Insurance":["Career","Insurance","General Insurance"],"Car Insurance":["Career","Insurance","Car Insurance"],
      "Bike Insurance":["Career","Insurance","Bike Insurance"]
    };
    const segments = groups[category] || ["Career", "Other Records"];
    let directory = await storage.requireRoot(false);
    for (const segment of segments) directory = await storage.childDirectory(directory, segment, true);
    const safeName = storage.safeFileName(fileName);
    const binary = atob(base64), bytes = new Uint8Array(binary.length);
    for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
    const handle = await directory.getFileHandle(safeName, { create: true });
    const writable = await handle.createWritable();
    await writable.write(new Blob([bytes], { type: mimeType || "application/octet-stream" }));
    await writable.close();
    const relativePath = segments.concat(safeName).join("/");
    const manifest = { category, fileName: safeName, mimeType: mimeType || "application/octet-stream", size: bytes.byteLength, savedUtc: new Date().toISOString(), relativePath };
    await storage.writeYamlInDirectory(directory, safeName + ".professionalhub.yaml", manifest);
    return relativePath;
  },
  async deleteFromConfiguredFolder(category, fileName) {
    const storage = window.professionalHub?.sessionFolder;
    if (!storage?.handle || !(await storage.hasPermission(false)))
      throw new Error("Reconnect your configured data source in Settings before deleting this file.");
    const groups = {
      "Resume":["Career","Resume"],"Photograph":["Career","Identity","Photograph"],
      "Bonafide Certificate":["Career","Academic","Bonafide Certificate"],"Transfer Certificate (TC)":["Career","Academic","Transfer Certificate"],
      "Marks / Memorandum Certificate":["Career","Academic","Marks and Memorandums"],"Convocation Certificate":["Career","Academic","Convocation"],
      "Semester-wise Marksheet Certificate":["Career","Academic","Semester Marksheets"],"Conduct Certificate":["Career","Academic","Conduct"],
      "Experience Document":["Career","Experience","Experience Documents"],"Offer Letter":["Career","Experience","Offer Letters"],
      "Appointment Letter":["Career","Experience","Appointment Letters"],"Appraisal Letter":["Career","Experience","Appraisal Letters"],
      "Relieving Letter":["Career","Experience","Relieving Letters"],"Awards & Achievements":["Career","Achievements","Awards"],
      "Certification Achievements":["Career","Achievements","Certifications"],"Aadhaar Card":["Career","Identity","Aadhaar"],
      "PAN":["Career","Identity","PAN"],"Driving Licence":["Career","Identity","Driving Licence"],"RC Book":["Career","Identity","Vehicle Registration"],
      "Gas Connection":["Career","Identity","Gas Connection"],"PRAN Account":["Career","Identity","PRAN Account"],
      "General Insurance":["Career","Insurance","General Insurance"],"Car Insurance":["Career","Insurance","Car Insurance"],
      "Bike Insurance":["Career","Insurance","Bike Insurance"]
    };
    const segments = groups[category] || ["Career", "Other Records"];
    let directory = await storage.requireRoot(false);
    for (const segment of segments) directory = await storage.childDirectory(directory, segment, false);
    if (!directory) return false;
    const safeName = storage.safeFileName(fileName);
    for (const name of [safeName, safeName + ".professionalhub.yaml"]) {
      try { await directory.removeEntry(name); } catch (error) { if (error?.name !== "NotFoundError") throw error; }
    }
    return true;
  },
  download(name, type, base64) {
    const binary = atob(base64), bytes = new Uint8Array(binary.length);
    for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
    const url = URL.createObjectURL(new Blob([bytes], { type }));
    const a = document.createElement("a"); a.href = url; a.download = name; a.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  },
  downloadText(name, type, text) {
    const url = URL.createObjectURL(new Blob([text], { type }));
    const a = document.createElement("a"); a.href = url; a.download = name; a.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  },
  print(title, text, pdfUrl) {
    const popup = window.open("", "_blank");
    if (!popup) throw new Error("Allow pop-ups to print this document.");
    popup.opener = null;
    const escape = value => String(value ?? "").replace(/[&<>"']/g, c => ({ "&":"&amp;", "<":"&lt;", ">":"&gt;", '"':"&quot;", "'":"&#39;" }[c]));
    popup.document.write(`<!doctype html><html><head><title>${escape(title)}</title><style>@page{margin:18mm}body{font:12pt/1.55 Arial,sans-serif;color:#172b3a}h1{font-size:20pt}pre{white-space:pre-wrap;font:inherit}iframe{width:100%;height:90vh;border:0}@media print{button{display:none}}</style></head><body><h1>${escape(title)}</h1>${pdfUrl ? `<iframe src="${escape(pdfUrl)}"></iframe>` : `<pre>${escape(text)}</pre>`}<script>window.onload=()=>window.print()<\/script></body></html>`);
    popup.document.close();
  },
  printHtml(title, html) {
    const popup=window.open("", "_blank");
    if(!popup) throw new Error("Allow pop-ups to print this resume.");
    popup.opener=null;
    popup.document.open();popup.document.write(html);popup.document.close();
    popup.addEventListener("load",()=>popup.print(),{once:true});
  }
};
