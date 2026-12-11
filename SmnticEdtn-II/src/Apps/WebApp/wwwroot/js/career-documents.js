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
  canonicalRecordPath(key) {
    const id = String(key || "").replace(/^career\//i, "");
    if (!/^[A-Za-z0-9._~-]+$/.test(id)) throw new Error("The career document key is invalid.");
    return `Career/Documents/${id}.yaml`;
  },
  async listVersions(category, key) {
    const storage = window.professionalHub.sessionFolder;
    const history = await storage.listCanonicalVersions(this.canonicalRecordPath(key));
    return (history?.versions || []).map(item => Number(item.number)).sort((a, b) => b - a);
  },
  async readVersion(category, key, version) {
    const storage = window.professionalHub.sessionFolder;
    const yaml = await storage.readCanonicalVersion(this.canonicalRecordPath(key), Number(version));
    const document = window.professionalHub.yaml.parse(yaml);
    if (!document?.record || document.canonical?.moduleName !== "Career" || document.canonical?.entityFolder !== "Documents")
      throw new Error("The saved career document version is invalid.");
    return document.record;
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
  async saveAttachment(category, documentKey, fileName, mimeType, base64) {
    const storage = window.professionalHub?.sessionFolder;
    if (!storage?.handle || !(await storage.hasPermission(false))) throw new Error("Reconnect your configured data source in Settings before saving this attachment.");
    const key = String(documentKey || "").replace(/^career\//i, "");
    if (!/^[A-Za-z0-9._~-]+$/.test(key)) throw new Error("The career document key is invalid.");
    const userData = await storage.userDataDirectory(false);
    if (!userData) throw new Error("The configured account data folder is unavailable.");
    let directory = await storage.childDirectory(userData, "Career", true);
    directory = await storage.childDirectory(directory, "Attachments", true);
    directory = await storage.childDirectory(directory, key, true);
    const safeName = storage.safeFileName(fileName);
    const extension = safeName.includes(".") ? safeName.slice(safeName.lastIndexOf(".")) : "";
    const uniqueName = Date.now() + "-" + crypto.randomUUID() + extension;
    const binary = atob(base64), bytes = new Uint8Array(binary.length);
    for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
    const handle = await directory.getFileHandle(uniqueName, { create: true });
    const writable = await handle.createWritable();
    await writable.write(new Blob([bytes], { type: mimeType || "application/octet-stream" }));
    await writable.close();
    return "Career/Attachments/" + key + "/" + uniqueName;
  },
  async readAttachment(relativePath) {
    const storage = window.professionalHub?.sessionFolder;
    if (!storage?.handle || !(await storage.hasPermission(false))) throw new Error("Reconnect your configured data source in Settings before opening this attachment.");
    const parts = String(relativePath || "").split("/").filter(Boolean);
    if (parts.length !== 4 || parts[0] !== "Career" || parts[1] !== "Attachments" || !/^[A-Za-z0-9._~-]+$/.test(parts[2]) || !/^[A-Za-z0-9._~-]+$/.test(parts[3])) throw new Error("The saved attachment reference is invalid.");
    let directory = await storage.userDataDirectory(false);
    for (const segment of parts.slice(0, -1)) directory = await storage.childDirectory(directory, segment, false);
    if (!directory) throw new Error("The saved attachment folder could not be found.");
    return storage.readBinary(directory, parts[3]);
  },
  async deleteAttachment(relativePath) {
    const storage = window.professionalHub?.sessionFolder;
    if (!storage?.handle || !(await storage.hasPermission(false))) throw new Error("Reconnect your configured data source in Settings before removing this attachment.");
    const parts = String(relativePath || "").split("/").filter(Boolean);
    if (parts.length !== 4 || parts[0] !== "Career" || parts[1] !== "Attachments" || !/^[A-Za-z0-9._~-]+$/.test(parts[2]) || !/^[A-Za-z0-9._~-]+$/.test(parts[3])) throw new Error("The saved attachment reference is invalid.");
    let directory = await storage.userDataDirectory(false);
    for (const segment of parts.slice(0, -1)) directory = await storage.childDirectory(directory, segment, false);
    if (!directory) return false;
    try { await directory.removeEntry(parts[3]); return true; } catch (error) { if (error?.name === "NotFoundError") return false; throw error; }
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
