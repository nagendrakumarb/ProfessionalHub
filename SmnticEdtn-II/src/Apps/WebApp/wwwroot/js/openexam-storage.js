const PROFILE_ITERATIONS = 310000;
function toBase64(bytes) { let binary=""; for(const value of bytes) binary+=String.fromCharCode(value); return btoa(binary); }
async function deriveProfileKey(password,salt) {
    const material=await crypto.subtle.importKey("raw",new TextEncoder().encode(password),"PBKDF2",false,["deriveKey"]);
    return crypto.subtle.deriveKey({name:"PBKDF2",salt,iterations:PROFILE_ITERATIONS,hash:"SHA-256"},material,{name:"AES-GCM",length:256},false,["encrypt"]);
}
export async function printCertificate(certificate) {
    const escape = value => String(value ?? '').replace(/[&<>"']/g, ch => ({
        '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    })[ch]);
    const popup = window.open('', '_blank', 'width=900,height=700');
    if (!popup) throw new Error('Allow pop-ups to print your certificate.');
    popup.document.write(`<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>${escape(certificate.examTitle || 'Exam Achievement')} - ${escape(certificate.candidateName || 'Candidate')} - Professional Hub</title>
<style>
@page{size:A4 landscape;margin:10mm}*{box-sizing:border-box}body{margin:0;background:#edf2f5;color:#17324d;font-family:Arial,Helvetica,sans-serif;-webkit-print-color-adjust:exact;print-color-adjust:exact}
.sheet{position:relative;display:grid;grid-template-columns:31% 1fr;align-items:center;gap:11mm;min-height:185mm;padding:18mm 20mm 22mm;border:1.2mm solid #c9a85f;outline:1px solid #173f5b;outline-offset:-4mm;background:radial-gradient(ellipse at 18% 12%,#f7f2e5 0,#fff 38%,#f7fafb 100%);overflow:hidden}
.sheet:before{content:"";position:absolute;inset:7mm;border:1px solid #d9c58e;pointer-events:none}
.sheet:after{content:"PROFESSIONAL HUB  •  OPEN EXAM SUITE";position:absolute;left:0;right:0;top:48%;text-align:center;font:700 25pt Georgia,serif;letter-spacing:4pt;color:#173f5b;opacity:.035;transform:rotate(-18deg);pointer-events:none}
.topline{position:absolute;top:0;left:0;right:0;height:4mm;background:linear-gradient(90deg,#0b8278,#173f5b 48%,#caa65b)}
.corner{position:absolute;width:18mm;height:18mm;border:1px solid #d8bd7b;transform:rotate(45deg)}.corner.tl{top:4mm;left:4mm}.corner.tr{top:4mm;right:4mm}.corner.bl{bottom:4mm;left:4mm}.corner.br{bottom:4mm;right:4mm}
.badge{width:min(66mm,100%);margin:auto;filter:drop-shadow(0 5mm 5mm #15344b26)}.badge svg{display:block;width:100%;height:auto}
.eyebrow{margin:0 0 4mm;color:#087f75;font-size:9pt;font-weight:800;letter-spacing:2.4pt}.issuer{margin:0 0 6mm;color:#708394;font-size:10pt}.issuer strong{color:#31566c}
.awarded{margin:0 0 2mm;color:#82919d;font:700 8pt Arial,sans-serif;letter-spacing:2pt;text-transform:uppercase}
h1{margin:0;color:#17324d;font:700 29pt/1.12 Georgia,'Times New Roman',serif}.candidate{display:flex;align-items:center;gap:5mm;margin:7mm 0 2mm}.candidate img{width:19mm;height:19mm;border-radius:50%;border:1px solid #c9a85f;object-fit:cover}.name{font:700 23pt Georgia,'Times New Roman',serif;color:#173f5b}.completed{color:#60768a;font-size:10pt}
.facts{display:grid;grid-template-columns:1fr 1fr 1fr 1.5fr;margin-top:9mm;border-block:1px solid #d7c28a}.facts div{padding:4mm 3mm}.facts div+div{border-left:1px solid #e1d5b5}.label{display:block;margin-bottom:2mm;color:#8797a4;font-size:7pt;font-weight:800;letter-spacing:1.2pt}.value{color:#087f75;font-size:15pt;font-weight:800}.code{font-size:9pt;color:#17324d;overflow-wrap:anywhere}
.seal{display:inline-flex;align-items:center;justify-content:center;width:19mm;height:19mm;margin-top:5mm;border:1px double #b9954d;border-radius:50%;color:#a27d35;font:700 7pt Georgia,serif;text-align:center;letter-spacing:.8pt;transform:rotate(-10deg)}
.fine{position:absolute;left:20mm;right:20mm;bottom:10mm;display:flex;justify-content:space-between;gap:6mm;color:#708394;font-size:7.5pt}.disclosure{position:absolute;left:20mm;right:20mm;bottom:4mm;color:#82919d;font-size:6.5pt}
@media(max-width:700px){.sheet{grid-template-columns:1fr;min-height:auto;padding:12mm}.badge{width:45mm}.facts{grid-template-columns:1fr}.facts div+div{border-left:0;border-top:1px solid #dce5ec}.fine,.disclosure{position:static;margin-top:5mm}}
@media print{body{background:#fff}.sheet{min-height:185mm;margin:0;box-shadow:none}}
</style></head><body><section class="sheet"><div class="topline"></div><i class="corner tl"></i><i class="corner tr"></i><i class="corner bl"></i><i class="corner br"></i>
<div class="badge"><svg viewBox="0 0 260 300" xmlns="http://www.w3.org/2000/svg"><defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop stop-color="#0e8278"/><stop offset="1" stop-color="#17405c"/></linearGradient><linearGradient id="r" x1="0" y1="0" x2="1" y2="1"><stop stop-color="#f2d394"/><stop offset="1" stop-color="#d5a950"/></linearGradient></defs><path d="M130 8 240 48v98c0 62-43 113-110 146C63 259 20 208 20 146V48Z" fill="url(#r)"/><path d="M130 20 228 55v91c0 54-37 99-98 130-61-31-98-76-98-130V55Z" fill="url(#g)" stroke="#fff" stroke-opacity=".72" stroke-width="2"/><circle cx="130" cy="91" r="33" fill="#fff" fill-opacity=".12" stroke="#e9cf92" stroke-width="2"/><path d="m115 91 10 10 21-23" fill="none" stroke="#f4d99e" stroke-linecap="round" stroke-linejoin="round" stroke-width="7"/><text x="130" y="157" text-anchor="middle" fill="#fff" font-family="Arial,sans-serif" font-size="12" font-weight="700" letter-spacing="2">PROFESSIONAL HUB</text><text x="130" y="184" text-anchor="middle" fill="#f6e5bf" font-family="Georgia,serif" font-size="18" font-weight="700">EXAM ACHIEVEMENT</text><text x="130" y="209" text-anchor="middle" fill="#d7e8ed" font-family="Arial,sans-serif" font-size="11" letter-spacing="1.5">PERSONAL RECORD</text></svg></div>
<div><p class="eyebrow">EXAMINATION ACHIEVEMENT</p><p class="issuer">Issued by <strong>Professional Hub · Open Exam Suite</strong></p><p class="awarded">This record is awarded to</p><div class="candidate">${certificate.photoDataUrl ? `<img src="${escape(certificate.photoDataUrl)}" alt="Candidate profile photo">` : ''}<span class="name">${escape(certificate.candidateName)}</span></div><div class="completed">for successfully passing the following examination</div><h1>${escape(certificate.examTitle)}</h1><div class="completed">Exam mode · ${escape(new Date(certificate.completedUtc).toLocaleDateString())}</div><div class="facts"><div><span class="label">RESULT</span><strong class="value">${escape(certificate.percent)}%</strong></div><div><span class="label">MARKS AWARDED</span><strong class="code">${escape(certificate.earnedMarks)} / ${escape(certificate.maximumMarks)}</strong></div><div><span class="label">PASS MARK</span><strong class="code">${escape(certificate.passMarkPercent)}%</strong></div><div><span class="label">CERTIFICATE NUMBER</span><strong class="code">${escape(certificate.certificateNumber)}</strong></div></div></div>
<div class="seal">PASSED<br>EXAM MODE</div><div class="fine"><span>Recorded: ${escape(new Date(certificate.completedUtc).toLocaleDateString())} · Exam code: ${escape(certificate.examCode)}</span><span>Attempt reference: ${escape(certificate.attemptId || 'Legacy record')}</span></div><div class="disclosure">Personal achievement record from Professional Hub; not a third-party certification or independently verified credential.</div>
</section><script>window.onload=()=>window.print();</script></body></html>`);
    popup.document.close();
}

export async function prepareResultEmail(result, recipient, password) {
    if (typeof password !== 'string' || password.length < 12) throw new Error('A password of at least 12 characters is required.');
    const salt = crypto.getRandomValues(new Uint8Array(16));
    const iv = crypto.getRandomValues(new Uint8Array(12));
    const key = await deriveProfileKey(password, salt);
    const encrypted = await crypto.subtle.encrypt({ name: 'AES-GCM', iv }, key, new TextEncoder().encode(window.professionalHub.yaml.stringify(result)));
    const file = {
        magic: 'PROFESSIONALHUB_RESULT', version: 1, algorithm: 'AES-256-GCM',
        kdf: 'PBKDF2-SHA-256', iterations: PROFILE_ITERATIONS,
        salt: toBase64(salt), iv: toBase64(iv), ciphertext: toBase64(new Uint8Array(encrypted))
    };
    const blob = new Blob([window.professionalHub.yaml.stringify(file) + '\n'], { type: 'application/yaml' });
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = `ProfessionalHub-Exam-Result-${new Date().toISOString().slice(0, 10)}.yaml`;
    anchor.click();
    setTimeout(() => URL.revokeObjectURL(url), 60_000);
    const certificate = result?.certificate;
    const achievementUrl = certificate?.certificateNumber
        ? new URL(`exams/certificate/${encodeURIComponent(certificate.certificateNumber)}`, document.baseURI).href
        : '';
    const subject = encodeURIComponent('Professional Hub exam result submission');
    const bodyText = [
        'Hello,', '',
        'I have attached my encrypted Professional Hub exam result. I will share its password separately.',
        certificate ? `Achievement page: ${achievementUrl}` : '',
        certificate ? 'This page is private and requires the matching signed-in Professional Hub profile and Data Source. It is a personal achievement record, not an independently verified public credential.' : '',
        '', 'Please review my submitted result and let me know if any additional information is needed.', '', 'Thank you.'
    ].filter(Boolean).join('\n');
    const body = encodeURIComponent(bodyText);
    // Open the mail app with a link click (no pop-up window, which browsers block after async work).
    const mail = document.createElement('a');
    mail.href = `mailto:${encodeURIComponent(recipient)}?subject=${subject}&body=${body}`;
    setTimeout(() => mail.click(), 300);
}
