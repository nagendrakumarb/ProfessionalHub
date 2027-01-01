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
    const date = value => {
        const parsed = new Date(value);
        return Number.isNaN(parsed.getTime()) ? 'Date unavailable' : parsed.toLocaleDateString(undefined, { day: '2-digit', month: 'long', year: 'numeric' });
    };
    const popup = window.open('', '_blank', 'width=1100,height=820');
    if (!popup) throw new Error('Allow pop-ups to print your certificate.');
    const photoDataUrl = typeof certificate.photoDataUrl === 'string'
        && (/^data:image\/(?:jpeg|png);base64,[A-Za-z0-9+/]+=*$/.test(certificate.photoDataUrl) || /^https:\/\/[^\s\"'<>]+$/.test(certificate.photoDataUrl))
        ? certificate.photoDataUrl : '';
    const candidateInitials = String(certificate.candidateName || 'Candidate')
        .trim().split(/\s+/).filter(Boolean).slice(0, 2).map(part => part[0].toUpperCase()).join('') || 'C';
    popup.document.write(`<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>${escape(certificate.examTitle || 'Exam Achievement')} - ${escape(certificate.candidateName || 'Candidate')} - Professional Hub</title>
<style>
@page{size:A4 landscape;margin:8mm}
*{box-sizing:border-box}
html,body{margin:0;min-height:100%;font-family:Arial,Helvetica,sans-serif;color:#142b45;-webkit-print-color-adjust:exact;print-color-adjust:exact}
body{padding:0;background:#e9edf1}
.certificate{position:relative;width:281mm;height:194mm;margin:0 auto;padding:13mm 17mm 12mm;background:linear-gradient(135deg,#fff 0%,#fffdf8 54%,#f8f5ec 100%);border:1.4mm solid #b8944d;outline:1px solid #17344f;outline-offset:-4mm;overflow:hidden;text-align:center}
.certificate:before{content:"";position:absolute;inset:5mm;border:1px solid #d8c391;pointer-events:none}
.certificate:after{content:"";position:absolute;inset:9mm;border:1px solid rgba(184,148,77,.22);pointer-events:none}
.top-rule{position:absolute;top:0;left:0;right:0;height:3mm;background:linear-gradient(90deg,#102b46,#b8944d 50%,#102b46)}
.ornament{position:absolute;width:24mm;height:24mm;border:1px solid #c9ad70;transform:rotate(45deg);opacity:.65}
.ornament:after{content:"";position:absolute;inset:2mm;border:1px solid #d9c89f}
.ornament.tl{top:-12mm;left:-12mm}.ornament.tr{top:-12mm;right:-12mm}.ornament.bl{bottom:-12mm;left:-12mm}.ornament.br{bottom:-12mm;right:-12mm}
.brand{display:flex;align-items:center;justify-content:center;gap:3mm;margin:0 auto 2mm;color:#17344f;font-size:8pt;font-weight:800;letter-spacing:3pt}
.brand-mark{display:grid;place-items:center;width:9mm;height:9mm;border:1px solid #b8944d;border-radius:50%;color:#a47d35;font:700 12pt Georgia,serif}
.kicker{margin:1mm 0 1.5mm;color:#9a7839;font:700 8pt Arial,sans-serif;letter-spacing:3.2pt}
h1{margin:0;color:#142f4b;font:700 29pt/1.08 Georgia,'Times New Roman',serif;letter-spacing:1.2pt}
.rule{display:flex;align-items:center;justify-content:center;gap:3mm;margin:3mm auto 2mm;color:#b8944d}
.rule:before,.rule:after{content:"";width:25mm;height:1px;background:#cbb47e}
.rule span{font:12pt Georgia,serif}
.award-line{margin:0;color:#657487;font:italic 11pt Georgia,serif}
.candidate{display:flex;align-items:center;justify-content:center;gap:4mm;margin:2mm auto 1mm;min-height:17mm}
.candidate img{width:15mm;height:15mm;object-fit:cover;border:1px solid #c6a65e;border-radius:50%;padding:1mm;background:#fff}
.candidate-photo-fallback{display:grid;place-items:center;width:15mm;height:15mm;border:1px solid #c6a65e;border-radius:50%;background:#f5eedc;color:#173b5a;font:700 12pt Georgia,serif}.candidate-photo-fallback[hidden]{display:none}
.candidate-name{display:inline-block;max-width:210mm;min-width:0;padding:0 8mm 1.5mm;border-bottom:1px solid #c6a65e;color:#173b5a;font:700 25pt/1.15 Georgia,'Times New Roman',serif;overflow-wrap:anywhere}
.completion{margin:1.5mm 0 1mm;color:#667789;font:italic 10pt Georgia,serif}
.exam-title{max-width:220mm;margin:0 auto;color:#17344f;font:700 19pt/1.15 Georgia,'Times New Roman',serif;overflow-wrap:anywhere}
.exam-meta{margin:2mm 0 0;color:#8a7448;font-size:7.5pt;font-weight:700;letter-spacing:1.6pt;text-transform:uppercase}
.metrics{display:grid;grid-template-columns:1fr 1.25fr 1fr 1.5fr;width:235mm;margin:5mm auto 0;border-top:1px solid #d8c79e;border-bottom:1px solid #d8c79e;background:rgba(255,255,255,.56)}
.metric{min-width:0;padding:3mm 3mm 2.5mm}
.metric+.metric{border-left:1px solid #e3d8bd}
.metric-label{display:block;margin-bottom:1.5mm;color:#8a7957;font-size:6.5pt;font-weight:800;letter-spacing:1.5pt}
.metric-value{display:block;color:#183a56;font:700 13pt Georgia,'Times New Roman',serif;overflow-wrap:anywhere}
.metric:first-child .metric-value{color:#987435;font-size:16pt}
.metric:last-child .metric-value{font:700 8.5pt Arial,sans-serif}
.bottom{display:grid;grid-template-columns:1fr 25mm 1fr;align-items:end;gap:8mm;width:235mm;margin:4mm auto 0}
.signature{display:grid;justify-items:center;gap:1mm;color:#68798a;font-size:7pt}
.signature-line{width:48mm;border-top:1px solid #9cabb5}
.signature strong{color:#17344f;font:700 8pt Georgia,serif}
.seal{display:grid;place-items:center;width:22mm;height:22mm;margin:auto;border:1px solid #b8944d;border-radius:50%;outline:1px solid #d9c391;outline-offset:2px;color:#9a7839;background:radial-gradient(circle,#fff 45%,#f5eedc 100%);font:700 6.5pt/1.3 Georgia,serif;letter-spacing:.7pt;transform:rotate(-8deg)}
.seal b{font-size:12pt;line-height:1}
.footer{position:absolute;left:17mm;right:17mm;bottom:7mm;display:flex;justify-content:space-between;gap:8mm;color:#7e8b98;font-size:6.5pt}.footer span{max-width:32%;min-width:0;overflow-wrap:anywhere}
.disclaimer{position:absolute;left:17mm;right:17mm;bottom:3.5mm;color:#9aa3aa;font-size:5.8pt}
@media screen{.certificate{box-shadow:0 10mm 24mm rgba(18,42,63,.16)}}
@media print{html,body{width:281mm;height:194mm;background:#fff}.certificate{margin:0;box-shadow:none;break-inside:avoid}}
@media(max-width:850px){body{padding:10px}.certificate{width:100%;height:auto;min-height:680px;padding:28px 22px 80px}.metrics{width:100%;grid-template-columns:1fr 1fr}.metric:nth-child(3){border-left:0;border-top:1px solid #e3d8bd}.metric:nth-child(4){border-top:1px solid #e3d8bd}.bottom{width:100%;gap:8px}.footer{left:22px;right:22px;bottom:35px;flex-wrap:wrap}.disclaimer{left:22px;right:22px;bottom:15px}}
</style></head><body><main class="certificate"><div class="top-rule"></div><i class="ornament tl"></i><i class="ornament tr"></i><i class="ornament bl"></i><i class="ornament br"></i>
<div class="brand"><span class="brand-mark">P</span><span>PROFESSIONAL HUB</span></div>
<p class="kicker">OPEN EXAM SUITE · PERSONAL ACHIEVEMENT RECORD</p>
<h1>CERTIFICATE OF ACHIEVEMENT</h1><div class="rule"><span>✦</span></div>
<p class="award-line">This certificate is proudly presented to</p>
<div class="candidate">${photoDataUrl ? `<img src="${escape(photoDataUrl)}" alt="Candidate portrait" onerror="this.hidden=true;this.nextElementSibling.hidden=false"><span class="candidate-photo-fallback" aria-label="Candidate initials" hidden>${escape(candidateInitials)}</span>` : `<span class="candidate-photo-fallback" aria-label="Candidate initials">${escape(candidateInitials)}</span>`}<span class="candidate-name">${escape(certificate.candidateName || 'Candidate')}</span></div>
<p class="completion">in recognition of successfully passing the examination</p>
<h2 class="exam-title">${escape(certificate.examTitle || 'Examination')}</h2>
<p class="exam-meta">Exam mode · Version ${escape(certificate.examVersion || '—')} · Completed ${escape(date(certificate.completedUtc))}</p>
<section class="metrics">
<div class="metric"><span class="metric-label">FINAL RESULT</span><strong class="metric-value">${escape(certificate.percent)}%</strong></div>
<div class="metric"><span class="metric-label">MARKS AWARDED</span><strong class="metric-value">${escape(certificate.earnedMarks)} / ${escape(certificate.maximumMarks)}</strong></div>
<div class="metric"><span class="metric-label">PASS REQUIREMENT</span><strong class="metric-value">${escape(certificate.passMarkPercent)}%</strong></div>
<div class="metric"><span class="metric-label">CERTIFICATE NUMBER</span><strong class="metric-value">${escape(certificate.certificateNumber)}</strong></div>
</section>
<div class="bottom">
<div class="signature"><span class="signature-line"></span><strong>Professional Hub</strong><span>Issuing platform</span></div>
<div class="seal"><b>✓</b><span>EXAM<br>PASSED</span></div>
<div class="signature"><span class="signature-line"></span><strong>Open Exam Suite</strong><span>Achievement record</span></div>
</div>
<div class="footer"><span>Exam code: ${escape(certificate.examCode || '—')}</span><span>Attempt reference: ${escape(certificate.attemptId || 'Legacy record')}</span><span>Recorded: ${escape(date(certificate.completedUtc))}</span></div>
<div class="disclaimer">A Professional Hub personal achievement record. This is not a third-party certification, accredited qualification or independently verified public credential.</div>
</main><script>document.addEventListener('DOMContentLoaded',async()=>{const wait=ms=>new Promise(resolve=>setTimeout(resolve,ms));await Promise.all([...document.images].map(async image=>{await Promise.race([image.decode().catch(()=>{}),wait(1500)]);if(image.naturalWidth===0){image.hidden=true;const fallback=image.nextElementSibling;if(fallback?.classList.contains('candidate-photo-fallback'))fallback.hidden=false}}));if(document.fonts?.ready)await Promise.race([document.fonts.ready,wait(1000)]);setTimeout(()=>window.print(),250)},{once:true});</script></body></html>`);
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
