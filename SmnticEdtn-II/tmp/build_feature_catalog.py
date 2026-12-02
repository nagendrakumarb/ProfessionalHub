from pathlib import Path
from xml.sax.saxutils import escape

from reportlab.lib import colors
from reportlab.lib.enums import TA_CENTER, TA_LEFT
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle, getSampleStyleSheet
from reportlab.lib.units import mm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import (
    KeepTogether,
    ListFlowable,
    ListItem,
    PageBreak,
    Paragraph,
    SimpleDocTemplate,
    Spacer,
    Table,
    TableStyle,
)


OUT = Path("tmp/ProfessionalHub-V3-Features-updated.pdf")
OUT.parent.mkdir(parents=True, exist_ok=True)

FONT_REGULAR = Path("C:/Windows/Fonts/arial.ttf")
FONT_BOLD = Path("C:/Windows/Fonts/arialbd.ttf")
if FONT_REGULAR.exists() and FONT_BOLD.exists():
    pdfmetrics.registerFont(TTFont("PHArial", str(FONT_REGULAR)))
    pdfmetrics.registerFont(TTFont("PHArial-Bold", str(FONT_BOLD)))
    REGULAR, BOLD = "PHArial", "PHArial-Bold"
else:
    REGULAR, BOLD = "Helvetica", "Helvetica-Bold"

NAVY = colors.HexColor("#10243B")
NAVY2 = colors.HexColor("#173A57")
TEAL = colors.HexColor("#117C78")
MINT = colors.HexColor("#E9F5F2")
PALE = colors.HexColor("#F3F6FA")
INK = colors.HexColor("#233344")
MUTED = colors.HexColor("#5B6B7A")
LINE = colors.HexColor("#D9E2EA")
GREEN = colors.HexColor("#166534")
GREEN_BG = colors.HexColor("#EAF5EE")
AMBER = colors.HexColor("#8A4B08")
AMBER_BG = colors.HexColor("#FFF4DC")
RED = colors.HexColor("#9B2C2C")
RED_BG = colors.HexColor("#FDECEC")
WHITE = colors.white

PAGE_W, PAGE_H = A4
LEFT = 16 * mm
RIGHT = 16 * mm
TOP = 19 * mm
BOTTOM = 17 * mm
CONTENT_W = PAGE_W - LEFT - RIGHT

styles = getSampleStyleSheet()
styles.add(ParagraphStyle(
    name="CoverKicker", fontName=BOLD, fontSize=9, leading=12,
    textColor=TEAL, spaceAfter=12, tracking=1.1,
))
styles.add(ParagraphStyle(
    name="CoverTitle", fontName=BOLD, fontSize=29, leading=35,
    textColor=NAVY, spaceAfter=12,
))
styles.add(ParagraphStyle(
    name="CoverSub", fontName=REGULAR, fontSize=13, leading=19,
    textColor=MUTED, spaceAfter=20,
))
styles.add(ParagraphStyle(
    name="H1x", fontName=BOLD, fontSize=19, leading=24,
    textColor=NAVY, spaceBefore=4, spaceAfter=10, keepWithNext=True,
))
styles.add(ParagraphStyle(
    name="H2x", fontName=BOLD, fontSize=12.5, leading=16,
    textColor=NAVY2, spaceBefore=12, spaceAfter=5, keepWithNext=True,
))
styles.add(ParagraphStyle(
    name="H3x", fontName=BOLD, fontSize=10, leading=13,
    textColor=TEAL, spaceBefore=7, spaceAfter=3, keepWithNext=True,
))
styles.add(ParagraphStyle(
    name="Bodyx", fontName=REGULAR, fontSize=9, leading=13,
    textColor=INK, spaceAfter=6,
))
styles.add(ParagraphStyle(
    name="Smallx", fontName=REGULAR, fontSize=7.7, leading=10.5,
    textColor=INK, spaceAfter=2,
))
styles.add(ParagraphStyle(
    name="TableHeadx", fontName=BOLD, fontSize=8, leading=10,
    textColor=WHITE,
))
styles.add(ParagraphStyle(
    name="TableCellx", fontName=REGULAR, fontSize=7.5, leading=10,
    textColor=INK,
))
styles.add(ParagraphStyle(
    name="TableStrongx", fontName=BOLD, fontSize=7.5, leading=10,
    textColor=NAVY,
))
styles.add(ParagraphStyle(
    name="Calloutx", fontName=REGULAR, fontSize=9, leading=13,
    textColor=NAVY, spaceAfter=3,
))
styles.add(ParagraphStyle(
    name="CenterSmallx", fontName=REGULAR, fontSize=8, leading=11,
    textColor=MUTED, alignment=TA_CENTER,
))


def para(text, style="Bodyx"):
    return Paragraph(text, styles[style])


def safe(text):
    # Keep content extraction and PDF punctuation predictable.
    return escape(str(text)).replace("\u2011", "-").replace("\u2013", "-").replace("\u2014", "-")


def bullets(items, compact=False):
    style = styles["Smallx"] if compact else styles["Bodyx"]
    children = [ListItem(Paragraph(safe(item), style), leftIndent=7) for item in items]
    return ListFlowable(
        children, bulletType="bullet", start="circle", leftIndent=15,
        bulletFontName=REGULAR, bulletFontSize=6, bulletColor=TEAL,
        spaceAfter=5, bulletDedent=5,
    )


def cell(text, strong=False):
    return Paragraph(safe(text), styles["TableStrongx" if strong else "TableCellx"])


def grid(headers, rows, widths, font_size=7.5):
    data = [[Paragraph(safe(h), styles["TableHeadx"]) for h in headers]]
    for row in rows:
        data.append([cell(v, i == 0) for i, v in enumerate(row)])
    t = Table(data, colWidths=widths, repeatRows=1, hAlign="LEFT")
    t.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (-1, 0), NAVY2),
        ("TEXTCOLOR", (0, 0), (-1, 0), WHITE),
        ("VALIGN", (0, 0), (-1, -1), "TOP"),
        ("LEFTPADDING", (0, 0), (-1, -1), 6),
        ("RIGHTPADDING", (0, 0), (-1, -1), 6),
        ("TOPPADDING", (0, 0), (-1, -1), 5),
        ("BOTTOMPADDING", (0, 0), (-1, -1), 5),
        ("GRID", (0, 0), (-1, -1), 0.35, LINE),
        ("ROWBACKGROUNDS", (0, 1), (-1, -1), [WHITE, PALE]),
    ]))
    return t


def callout(title, body, tone="teal"):
    bg = MINT if tone == "teal" else (AMBER_BG if tone == "amber" else RED_BG)
    accent = TEAL if tone == "teal" else (AMBER if tone == "amber" else RED)
    content = [[Paragraph(f"<b>{safe(title)}</b><br/>{safe(body)}", styles["Calloutx"])]]
    t = Table(content, colWidths=[CONTENT_W], hAlign="LEFT")
    t.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (-1, -1), bg),
        ("LINEBEFORE", (0, 0), (0, -1), 3, accent),
        ("BOX", (0, 0), (-1, -1), 0.4, LINE),
        ("LEFTPADDING", (0, 0), (-1, -1), 10),
        ("RIGHTPADDING", (0, 0), (-1, -1), 10),
        ("TOPPADDING", (0, 0), (-1, -1), 8),
        ("BOTTOMPADDING", (0, 0), (-1, -1), 8),
    ]))
    return t


def module(story, name, route, status, items, note=None):
    story.append(para(name, "H2x"))
    story.append(para(f"<b>Route:</b> {safe(route)} &nbsp;&nbsp; <b>Status:</b> {safe(status)}", "Smallx"))
    story.append(bullets(items, compact=True))
    if note:
        story.append(para(f"<b>Boundary:</b> {safe(note)}", "Smallx"))


def draw_page(canvas, doc):
    canvas.saveState()
    canvas.setFillColor(NAVY)
    canvas.rect(0, PAGE_H - 6 * mm, PAGE_W, 6 * mm, stroke=0, fill=1)
    canvas.setFont(BOLD, 7.5)
    canvas.setFillColor(NAVY2)
    canvas.drawString(LEFT, PAGE_H - 12.5 * mm, "PROFESSIONALHUB V3  /  FEATURE CATALOG")
    canvas.setFont(REGULAR, 7.5)
    canvas.setFillColor(MUTED)
    canvas.drawRightString(PAGE_W - RIGHT, 9 * mm, f"Application inventory  |  {doc.page}")
    canvas.setStrokeColor(LINE)
    canvas.line(LEFT, 13 * mm, PAGE_W - RIGHT, 13 * mm)
    canvas.restoreState()


def draw_cover(canvas, doc):
    canvas.saveState()
    canvas.setFillColor(NAVY)
    canvas.rect(0, PAGE_H - 52 * mm, PAGE_W, 52 * mm, stroke=0, fill=1)
    canvas.setFillColor(TEAL)
    canvas.rect(LEFT, PAGE_H - 41 * mm, 18 * mm, 2.2 * mm, stroke=0, fill=1)
    canvas.setFont(BOLD, 8)
    canvas.setFillColor(colors.HexColor("#A8DCD5"))
    canvas.drawString(LEFT, PAGE_H - 14 * mm, "PROFESSIONALHUB  /  PRODUCT DOCUMENTATION")
    canvas.setFont(REGULAR, 8)
    canvas.setFillColor(MUTED)
    canvas.drawString(LEFT, 11 * mm, "Feature inventory and traceable implementation map")
    canvas.drawRightString(PAGE_W - RIGHT, 11 * mm, "28 November 2026")
    canvas.restoreState()


features = [
    ("PH-01", "Dashboard", "Dashboard, site activity, recent exams, certificates, resume analysis, insights entry", "Present; acceptance pending"),
    ("PH-02", "Resume upload and archive", "PDF/DOCX resume parsing; current resume storage and replacement archive", "Present; acceptance pending"),
    ("PH-03", "ATS analysis", "Resume score, grade, checks, evidence and improvement guidance", "Present; user review required"),
    ("PH-04", "Resume correction and rebuild", "Reviewable correction actions, audit and supported DOCX output", "Present; validate output per file"),
    ("PH-05", "Resume templates and heading styles", "ATS-oriented presentation, built-in styling and DOCX heading styling", "Supported paths present; verify each option"),
    ("PH-06", "Resume-to-job matching", "Pasted description, supported public URL/search result, match terms and gaps", "Present; URL availability varies"),
    ("PH-07", "Job providers and search", "Public catalogs, optional credentialed providers, filters, cache and preferences", "Present; provider/network dependent"),
    ("PH-08", "Application tracking", "Saved/applied job ledger, status, search/filter and resume association", "Present; acceptance pending"),
    ("PH-09", "Medical spreadsheet entry", "Editable multi-record grid, monthly records and CSV template/export", "Present; acceptance pending"),
    ("PH-10", "Medical source import", "Paste/upload supported text, tabular files, images and PDFs for review", "Present; supported formats vary"),
    ("PH-11", "Medical OCR", "In-browser Rust/WASM English recognition for scanned/image source material", "Present; accuracy gate pending"),
    ("PH-12", "Family member health profiles", "Assign medical entries and prescriptions to named family members", "Present; persistence UAT pending"),
    ("PH-13", "Clinical categories and timeline", "Medical category, visit/lab/prescription records and date-based history", "Present; acceptance pending"),
    ("PH-14", "Medical record assignment", "Member assignment and reassignment in the health journal", "Present; acceptance pending"),
    ("PH-15", "Finance spreadsheet entry", "Multi-record income/expense grid and CSV/Excel-compatible workflow", "Present; acceptance pending"),
    ("PH-16", "Finance contributors and allocation", "Contributor management, whole-record, batch, equal/custom and bill-line shares", "Present; acceptance pending"),
    ("PH-17", "Finance statement and bill import", "CSV/Excel and supported text files; image/scanned input uses Rust/WASM OCR", "Present; review required"),
    ("PH-18", "Bill itemization and reconciliation", "Editable receipt lines, printed total, taxes/adjustments and difference", "Present; review required"),
    ("PH-19", "Monthly finance ledger", "Month/year navigation, monthly totals, edit/delete and exports", "Present; acceptance pending"),
    ("PH-20", "Insights and reports", "Resume, finance and medical data visualizations and report print views", "Present; local report engine"),
    ("PH-21", "Financial year configuration", "Start month, derived year boundaries and reporting configuration", "Present; acceptance pending"),
    ("PH-22", "Themes and accents", "Editor-inspired theme families, accent choices and saved appearance", "Present; visual UAT pending"),
    ("PH-23", "Application-wide visual surfaces", "Theme-aware pages, controls, charts, menus, dialogs and focus states", "Present; contrast UAT pending"),
    ("PH-24", "Global progress dialog", "Shared operation feedback and blocking progress overlay", "Present; integration UAT pending"),
    ("PH-25", "Global toast notifications", "Success/info/warning/error notices, dismissal and responsive stack", "Present; visual/accessibility UAT pending"),
    ("PH-26", "Data Source and feature switches", "Local folder or Drive mapping, YAML layout, feature enable/disable", "Present; browser permissions apply"),
    ("PH-27", "Browser profile isolation", "Google identity and local-only browser profiles with per-profile records", "Present; security/UAT verification pending"),
    ("PH-28", "Google Drive data isolation", "Separate Drive authorization and per-profile folder mapping", "Present; authorization verification pending"),
    ("PH-29", "Server-side OAuth token service", "Secure refresh-token exchange/storage for Google identity/Drive", "Not implemented; requires backend"),
    ("PH-30", "Protected settings backup/restore", "Password-protected export/restore for supported settings and records", "Present; defined backup scope only"),
    ("PH-31", "Sticky notes", "Color-coded note board, rich text/list editing and autosave", "Present; acceptance pending"),
    ("PH-32", "Reminder scheduling", "One-time/repeating schedules, five-field cron, date range and no-expiry", "Present; browser runtime limits apply"),
    ("PH-33", "OpenExam Creator", "Desktop exam authoring, structure, properties, questions and validation", "Present in desktop product"),
    ("PH-34", "OpenExam Simulator", "Desktop library, practice/real modes, timing, review, scoring and exports", "Present in desktop product"),
    ("PH-35", "Web exam library and attempts", "Candidate profile, library, practice and timed real exam workflow", "Present; acceptance pending"),
    ("PH-36", "Real exam scheduling", "Schedule slots, cancellation/reschedule rules and candidate workflows", "Present; policy UAT pending"),
    ("PH-37", "Exam policy configuration", "Author-side settings for eligibility, timing and schedule policy", "Present; integration UAT pending"),
    ("PH-38", "GitHub exam publishing", "Creator GitHub publishing for exams/listing and supported configuration", "Present; deployment verification pending"),
    ("PH-39", "Exam eligibility and cooldowns", "Passed/failed attempt eligibility and configured retry restrictions", "Present; rules UAT pending"),
    ("PH-40", "Exam reminders and notifications", "Upcoming exam reminders and no-show reconciliation while app executes", "Present; browser runtime limits apply"),
    ("PH-41", "Guaranteed closed-browser enforcement", "Server scheduler and trusted no-show processing when browser is closed", "Not implemented; requires backend"),
    ("PH-42", "Toast service integration", "Shared toast API used by records, settings and activity workflows", "Present; integration coverage varies"),
    ("PH-43", "Navigation and menu dismissal", "Primary navigation, More menu, active states and selection dismissal", "Present; retest UI behavior"),
    ("PH-44", "Exam schedule date/time handling", "Candidate date/time selection and local schedule display", "Present; timezone UAT required"),
    ("PH-45", "Medical family-save integrity", "Persist selected person identity with imported and manually entered records", "Present; regression UAT required"),
    ("PH-46", "Receipt OCR quality", "Read scanned English bill input and expose editable item/total suggestions", "Rust/WASM path present; accuracy gate pending"),
    ("PH-47", "OmniFlow Agent Chat", "Floating model chat, streamed responses, attachments and interaction cards", "Present; no domain data/actions"),
    ("PH-48", "Feedback and help", "Feedback widget, email/copy handoff and contextual help components", "Present; submission is user handoff"),
    ("PH-49", "Weather and regional news", "Current weather, seven-day forecast, cached forecast and regional headlines", "Present; network required for refresh"),
    ("PH-50", "People directory and address book", "Searchable contacts, relationships, birthday and contact/address details", "Present; acceptance pending"),
    ("PH-51", "Personal vault", "Categorized records, passphrase-protected fields/proofs and audit trail", "Present; local security boundaries apply"),
    ("PH-52", "Photo gallery", "Labeled images optionally linked to a directory person", "Present; IndexedDB only, not synced"),
    ("PH-53", "Household stock", "Quantities, thresholds, daily use, lead time, restock and snooze alerts", "Present; acceptance pending"),
    ("PH-54", "Quick capture", "Dated/undated key-value notes, custom keys, copy and delete", "Present; no automatic expiry"),
    ("PH-55", "Communications workspace", "Email drafts and LinkedIn post preparation/copy", "Present; external user handoff"),
    ("PH-56", "Rust/WASM OCR runtime", "Static browser OCR assets and cached English model for Finance/Medical", "Present; model/network and accuracy gate apply"),
    ("PH-57", "Private exam achievement page", "Owner-checked achievement page, print/PDF certificate and protected result draft", "Present; not a public credential"),
    ("PH-58", "Agent Chat responsive setup UX", "Resizable desktop drawer, compact composer and local model setup guidance", "Present; browser UAT pending"),
    ("PH-59", "Connectivity preference and offline state", "Online/disconnected preference and use of locally cached data where supported", "Present; offline capability varies by module"),
    ("PH-60", "Shared shell interaction polish", "Scroll-responsive footer, theme-aware notifications and menu interaction", "Present; responsive/accessibility UAT pending"),
]


story = []
story += [Spacer(1, 69 * mm), para("APPLICATION FEATURE INVENTORY", "CoverKicker")]
story += [para("ProfessionalHub V3<br/>Complete Feature Catalog", "CoverTitle")]
story += [para("Current application modules, shared services, platform boundaries, and traceable feature IDs", "CoverSub")]
story += [Spacer(1, 12 * mm)]
story += [callout("Snapshot date: 28 November 2026", "This catalog describes features present in the current project source and distinguishes them from items that still require acceptance testing or backend services.")]
story += [Spacer(1, 10 * mm)]
story += [para("Product scope", "H2x")]
story += [para("ProfessionalHub includes a static browser application for career tools, learning, personal records and productivity, plus separate OpenExam desktop products and shared application services. This catalog is an implementation inventory, not a claim that every feature has passed user acceptance testing.", "Bodyx")]
story += [Spacer(1, 20 * mm), para("Prepared from the current project structure, WebApp routes, README, requirement notes, and feature mapping history.", "CenterSmallx"), PageBreak()]

story += [para("How to read this catalog", "H1x")]
story += [para("The feature register preserves the original PH-01 through PH-49 identifiers and adds PH-50 through PH-60 for modules and enhancements added since that register was drafted. Existing identifiers remain stable to make follow-up requirement mapping easier.")]
status_rows = [
    ("Present; acceptance pending", "Implementation is visible in the codebase; browser or integration acceptance remains to be recorded."),
    ("Present with boundary", "The workflow exists but has a documented limit, external dependency, or browser-specific behavior."),
    ("UAT / accuracy gate", "Do not call the capability reliable until the named sample-based or cross-profile acceptance checks pass."),
    ("Not implemented", "The feature requires a service or product capability that is not in this static client."),
]
story += [grid(["Status label", "Meaning"], status_rows, [150, CONTENT_W - 150])]
story += [Spacer(1, 8), callout("Implementation is not the same as acceptance", "Code presence does not prove reliability, security, rendering quality, or deployment correctness. Use the manual UAT checklist for scenario execution and record PASS, FAIL, BLOCKED, or NOT RUN.", "amber")]

story += [para("Product architecture", "H1x")]
story += [para("The WebApp is a Blazor WebAssembly Progressive Web App designed for static hosting. Its UI, local browser logic, Rust/WASM OCR module and service-worker assets are deployed with the site. External APIs, user-selected local model endpoints and provider services are contacted from the browser as configured.")]
architecture = [
    ("ProfessionalHub WebApp", "Career tools, job search, exams, personal records, reporting, productivity, settings and optional chat."),
    ("OpenExam Creator", "Avalonia desktop exam authoring and GitHub publishing workflow."),
    ("OpenExam Simulator", "Avalonia desktop exam library, practice and examination workflow."),
    ("OpenExam shared engines", "Exam domain models, authoring/simulator engines, exam import/export and storage."),
    ("OmniFlow", "Reusable MAF agent runtime, chat UI, attachments, interaction cards and RAG building blocks."),
]
story += [grid(["Product / component", "Current responsibility"], architecture, [150, CONTENT_W - 150])]
story += [Spacer(1, 8), callout("Static-hosting boundary", "GitHub Pages serves static assets. It does not run Python, Ollama, a trusted application API, a server-side scheduler, or a secret vault. The application does not require users to install Python.", "amber")]

story += [para("WebApp route map", "H2x")]
routes = [
    ("/", "Resume tools, ATS analysis, job match and career recommendations"),
    ("/dashboard", "Personal dashboard and local activity"),
    ("/applications", "Saved/applied jobs and associated resumes"),
    ("/exams", "Candidate profile, exam library, attempts, practice and real exams"),
    ("/exams/certificate/{number}", "Private owner-checked achievement page"),
    ("/income-expenses", "Monthly household finance ledger and bill review"),
    ("/medical-records", "Personal/family health journal, prescriptions and reports"),
    ("/insights", "Local reports for enabled finance, medical and resume data"),
    ("/storage-settings", "Local/Drive Data Source and module feature switches"),
    ("/settings", "Connectivity, financial year and related personal preferences"),
    ("/configuration", "Job providers, AI connection, search choices and backup/restore"),
    ("/reminders", "Sticky notes and scheduled reminders"),
    ("/directory", "People, address book and photo gallery"),
    ("/vault", "Personal vault, proof files, protected details and audit trail"),
    ("/stock", "Household inventory and low-stock alerts"),
    ("/quick-capture", "Short reference notes and key-value capture"),
    ("/communications", "Email draft and LinkedIn post preparation"),
    ("/weather", "Regional conditions, seven-day forecast and news"),
    ("/signin", "Google sign-in and local-only browser profile"),
    ("Static help/legal pages", "About, support, privacy, cookies, terms, disclaimer and resume/job guides"),
]
story += [grid(["Route", "What users do there"], routes, [160, CONTENT_W - 160])]

story += [PageBreak(), para("1. Account, application shell and data", "H1x")]
module(story, "Identity and sign-in", "/signin and /auth/callback/{provider}", "Present; provider behavior must be verified", [
    "Google Identity Services sign-in identifies a browser profile. Completing Google sign-in does not automatically grant Google Drive access.",
    "A local-only profile can be created and used in the current browser. Its passphrase verifier is local to that browser; it is not a server account and cannot be recovered by the site.",
    "The sign-in callback validates the identity credential and nonce. Sign-out clears the Professional Hub session and remembered local profile selection; it does not sign the user out of Google itself.",
    "Account identity and feature records are separate concerns. Protected pages can return to the requested route after sign-in.",
], "No backend account service or secure server-side OAuth refresh-token store is included.")
module(story, "Data Sources and feature access", "/storage-settings and /settings", "Present; browser permissions and provider grants apply", [
    "Choose a browser-supported local folder or separately authorize Google Drive for the signed-in profile.",
    "Local Folder and Google Drive are separate stores. Switching does not migrate, merge or synchronize data automatically.",
    "Settings initialize and use YAML configuration and user-data files, including month-based finance/medical records and module-specific files.",
    "Feature switches enable or disable categories such as exams, resume, job search, finance, medical, personal vault, stock, quick capture, communications and sticky reminders.",
    "The browser may require local folder permission to be restored after refresh. Drive grants may expire or be revoked and require reconnecting.",
])
module(story, "Backup, restore and configuration", "/configuration", "Present; backup scope is bounded", [
    "Configure built-in public job sources and optional credential-based sources, personal roles/locations, cache behavior and freshness.",
    "Configure an optional local Ollama endpoint or direct Ollama Cloud model connection.",
    "Create and restore a password-protected backup for the supported settings, provider configuration, selected application records and tailored resumes.",
    "Dashboard activity has its own YAML backup flow; it is distinct from personal settings backup.",
], "Data Source YAML is not generally encrypted by ProfessionalHub. Protect the selected folder and Drive account; provider credentials stored there may be readable to people with access.")

story += [para("2. Career and job search", "H1x")]
module(story, "Resume tools", "/", "Present; content and output must be reviewed", [
    "Upload and parse PDF and DOCX resumes. Anonymous analysis is available for supported flows; signed-in resume storage requires a connected Data Source.",
    "Run ATS checks for contact details, sections, length, readability, skills and evidence. Review scores, grade, detailed checks and improvement guidance.",
    "Apply selected safe corrections and rebuild supported documents, inspect the audit, and download the result.",
    "Match resume content with pasted job-description text, supported public job URLs or selected search results. Review score, matched terms, gaps and suggestions.",
    "Create a tailored DOCX from selected suggestions while retaining source facts and presenting a tailoring audit.",
    "Replace a saved resume while archiving the previous copy. Apply available DOCX heading styles and check archive history.",
    "Generate exam recommendations from resume skills and job gaps; signed-in passed-exam history can filter already-passed exams.",
], "Scanned resume PDFs do not use the Finance/Medical Rust/WASM OCR module. Resume ownership checks and generated content need UAT against varied samples.")
module(story, "Job search and providers", "Resume tools and /configuration", "Present; external provider/network availability varies", [
    "Search the maintained job catalog and selected public or credential-based provider sources.",
    "Choose role, location and sources; apply filters for work mode, experience, category, pay, education, company, source, freshness and location where available.",
    "Use provider status, recent search cache and configured freshness settings. Site-wide snapshots and personal live-result cache are separate.",
    "Open a posting, compare it with a resume and save a selected result to application tracking.",
])
module(story, "Application tracker", "/applications and Configuration", "Present; acceptance pending", [
    "Review saved/applied jobs, status, job metadata and associated tailored resume.",
    "Search/filter application records, revisit related resumes and update or delete the selected record.",
    "Dashboard summaries and the protected settings backup can include supported application data.",
], "A full interview calendar, recruiter CRM, kanban pipeline and automated follow-up workflow are not established as current features.")

story += [para("3. OpenExam products", "H1x")]
module(story, "OpenExam Creator desktop", "Avalonia desktop application", "Present; publishing integration requires verification", [
    "Create, open, save and duplicate exam documents; manage recent files, outline structure, sections and question hierarchy.",
    "Author question text, instructions, explanations, choices, multiple-answer settings and question images; edit exam title, time limit, pass mark and instructions.",
    "Use validation, supported JSON/XML import/export, PDF export, undo/redo and unsaved-change handling.",
    "Use light/dark/system appearance, localization infrastructure and common dialogs/toasts.",
    "Configure and publish exams through the GitHub Publisher, including listing/manifest updates and supported publishing actions.",
])
module(story, "OpenExam Simulator desktop", "Avalonia desktop application", "Present", [
    "Browse/search the exam library, manage exam files and review recent attempts.",
    "Set candidate information and prepare practice or examination mode. Select sections/random subsets, shuffle questions/options and configure allowed timing.",
    "Navigate questions, answer, flag, pause/resume, review unanswered items and submit; handle timer expiry.",
    "View scoring, pass/fail, section breakdown, correct answers, missed-question practice and weakest sections; print/export results and inspect history/certificates.",
])
module(story, "ProfessionalHub Web exam suite", "/exams", "Present; acceptance and policy integration pending", [
    "Maintain candidate name, email, phone, address and profile photo required for exam/certificate flows.",
    "Browse/search the published library, view exam details and select practice or real exam mode.",
    "Practice with eligible section/random selection, shuffle and timer settings; distinguish practice results from real-exam certificates.",
    "Schedule real exams under the published policy, respect eligibility/cooldown rules, receive in-app reminders, review and submit, and inspect attempts and results.",
    "Use result email handoff to download a protected result artifact and open a draft; the app does not send the email itself.",
])
module(story, "Private achievement page", "/exams/certificate/{CertificateNumber}", "Present; private record, not an issuer credential", [
    "Open from results, certificates or Dashboard for the matching signed-in owner and connected Data Source.",
    "View exam, candidate, pass result, date, reference, section details and related achievements; omit private contact details from the printable artwork.",
    "Print/save a badge-style certificate as PDF and prepare a protected result file and email draft.",
], "A copied URL does not publish a public profile or provide independent third-party verification. Practice attempts do not issue certificates.")
story += [callout("Background scheduling boundary", "Static hosting cannot guarantee reminders or no-show enforcement after the browser is closed. A trusted persistent scheduler and backend database would be required for guaranteed delivery/enforcement.", "amber")]

story += [PageBreak(), para("4. Personal records and household workflows", "H1x")]
module(story, "Income and expenditure", "/income-expenses", "Present; OCR/extraction output remains reviewable", [
    "Record monthly income and expenses with date, category, merchant/person, reference, source and notes. Use manual entry or a spreadsheet-style multi-row grid.",
    "Import supported CSV/Excel rows, statements and supported text documents; download templates and export monthly CSV.",
    "Use common household categories and configure the financial-year start month through Settings.",
    "Create, order, archive and restore contributors. Assign one or multiple records by drag/drop or touch-friendly controls; split shares equally or by custom amounts, leaving any permitted remainder unassigned.",
    "Review imported bill/item suggestions, edit receipt lines, add tax/discount/rounding adjustments and compare line totals with the printed amount.",
    "Assign the whole bill or individual lines to contributors. Mismatch remains visible until corrected and saved.",
])
module(story, "Rust/WASM OCR for Finance and Medical", "Embedded WebApp module; finance and medical import flows", "Present; accuracy acceptance is a release gate", [
    "The Rust `ocrs` engine is the primary browser OCR implementation for scanned images and scanned PDFs used in Finance/Medical. The workflow does not require Python or a separate OCR server.",
    "English recognition model assets load from the configured static model source on first use and are cached in the browser. Subsequent offline behavior depends on that cache.",
    "The extracted text and fields remain a draft. Users review/edit/remove/cancel before saving. Finance reconciliation compares receipt details with the printed total.",
    "OCR is not presented as verified accounting or medical data. Handwriting, faint/skewed pages, phone photos and non-English content need separate accuracy reporting and may fail.",
], "Pass only after comparing a ground-truth corpus of at least 20 clean printed English samples: character error rate at or below 5%, and critical dates, amounts, values and units are exact or visibly flagged for correction before save. A silently wrong critical value is a release blocker.")
module(story, "Personal Health Journal", "/medical-records", "Present; health data must be reviewed by the user", [
    "Record doctor visits, lab results, prescriptions, procedures and other notes by date and family member.",
    "Use clinical categories, facility/test names, measurements, units, reference ranges and notes; review month history and delete/edit records.",
    "Import supported text, spreadsheet/CSV, image and PDF source into editable proposed rows; OCR uses the shared Rust/WASM English path for scanned material.",
    "Maintain multiple family members and assign/reassign entries to the appropriate person.",
    "Record medicine brand/generic name, composition, dosage, frequency and timing; prepare share handoffs by email or WhatsApp.",
    "Export monthly records and use templates for supported imports.",
], "Health records are for personal tracking, not diagnosis or medical advice. Verify OCR output, dates, clinical values, units and ranges before saving or sharing.")
module(story, "Directory and photo gallery", "/directory", "Present; gallery files are browser-local", [
    "Maintain searchable people/entities with relationship, mobile, WhatsApp, email, birthday, address and notes.",
    "Link directory people to vault, medical and household-finance workflows where supported.",
    "Store labeled photos in this browser's IndexedDB, optionally tagging a directory person; preview/open and delete gallery items.",
], "Gallery images are not synchronized to the selected Local Folder or Google Drive.")
module(story, "Personal vault", "/vault", "Present; local protection model has explicit limits", [
    "Store categorized identity, career, finance, household, vehicle, appliance and access records; search/filter by text, category and person.",
    "Protect selected details/proofs with passphrase-derived AES-GCM encryption. The passphrase stays in tab memory; forgotten-passphrase data cannot be recovered.",
    "Attach and open supported proof files from browser IndexedDB, with size/type limits and optional directory-person links.",
    "Track maturity, expiry and renewal at 30-day, 7-day, 1-day, due and overdue milestones; snooze or acknowledge alerts.",
    "Review the action audit and local SHA-256 hash-chain integrity status.",
], "The hash chain is local tamper evidence, not an independent signature. Proof files remain browser-local and do not sync with Drive.")

story += [PageBreak(), para("5. Personal productivity and reporting", "H1x")]
module(story, "Sticky notes and scheduled reminders", "/reminders", "Present; browser-runtime limits apply", [
    "Create multiple color-coded sticky notes with editable titles and rich text/list content; changes autosave to the selected Data Source.",
    "Schedule a note once or repeat daily, weekdays, weekly, monthly or with a valid five-field cron expression.",
    "Set start/end dates or no expiry, preview recurrence, open a schedule from an inline date link, enable browser notification permission and delete notes.",
], "A static browser cannot guarantee delivery while fully closed. Worker and catch-up behavior depends on the supported browser session and app runtime.")
module(story, "Household stock", "/stock", "Present; acceptance pending", [
    "Track category/custom type, item, unit, quantity, low-stock threshold, daily use, supplier lead days, owner/person and context.",
    "Alert when current or projected stock during lead time reaches the threshold.",
    "Update quantity, restock, snooze and dismiss alerts; connect medicine inventory to the medical journal.",
])
module(story, "Quick capture", "/quick-capture", "Present; no automatic expiry", [
    "Save short key/value references with optional date and standard or custom keys.",
    "Copy or delete an entry and retain values through refresh using the selected Data Source.",
], "Short-lived describes intended note use; entries do not expire automatically.")
module(story, "Communications", "/communications", "Present; delivery/publishing is handed off", [
    "Save sender display settings and compose email with recipient, subject and body using a mail-app `mailto:` handoff.",
    "Prepare Post/Newsletter/Article text for LinkedIn, copy it and open LinkedIn for the user to publish.",
])
module(story, "Weather and regional news", "/weather and Dashboard widget", "Present; network required for refresh", [
    "Search a region and request current conditions, a seven-day forecast and regional headlines/search link.",
    "Cache the last forecast in this browser and show it when offline; fresh information requires Online Mode and network access.",
])
module(story, "Dashboard and local activity", "/dashboard", "Present; activity is browser/device scoped", [
    "Welcome/profile context, Insights entry, recent exam attempts, certificates, resume analyses and local page-visit counts.",
    "Export/import supported dashboard activity YAML separately from personal settings backup.",
    "Use available widgets for exam, job and weather context; empty states explain when no records exist.",
])
module(story, "Insights and Power BI-style reports", "/insights", "Present; local report renderer", [
    "Select enabled Finance, Medical and Resume domains and view data from their source records without editing those records.",
    "Choose cards/KPI/gauge, table/matrix, bar/column, line/area/combo, pie/donut, scatter, waterfall, ribbon, treemap, funnel and local breakdown/narrative views.",
    "Use simple local Q&A aggregates and print or save report views as PDF.",
], "This is not the Microsoft Power BI engine or service. General natural-language AI analytics and map rendering without location fields are not included.")

story += [PageBreak(), para("6. AI, shared interface and platform limits", "H1x")]
module(story, "OmniFlow Agent Chat", "Floating shared-layout panel; Configuration", "Present; optional user-configured connection", [
    "Open a floating responsive drawer, resize on desktop with pointer or keyboard and use a compact composer on phones.",
    "Stream chat with a user-configured local Ollama model or direct Ollama Cloud connection. Show connection setup guidance when local service/model is missing.",
    "Send bounded text, PDF/DOCX/CSV and supported image attachments only after the user submits. Show file preview/removal and return structured interaction cards/forms when requested.",
    "Keep current conversation and attachments in component memory; refreshing ends the conversation.",
], "Chat does not read ProfessionalHub personal records or execute product actions. Hosted prompts/attachments are sent to the selected service; image interpretation depends on the model; scanned PDFs are not OCR'd in chat.")
story += [para("Shared UI and navigation", "H2x")]
story += [bullets([
    "Application-wide navigation, More menu, responsive route layout, theme variables and selected states.",
    "Theme and accent controls applied to backgrounds, navigation, forms, cards, tables, charts, dialogs, toasts and focus states.",
    "Global blocking progress dialog with operation-specific copy, separate from toast notifications.",
    "Global toast stack at the top-right below the sticky navigation, with safe-area phone layout, newest-first order, severity styling, dismiss control, timeout pause on hover/focus and status/alert announcements.",
    "Footer that begins below view and appears as the user scrolls, plus reduced-motion-aware animation and keyboard interactions where implemented.",
    "Help tips, feedback component, in-app status/error messages and accessible labels for core workflows.",
    "Static About, Support, Privacy Policy, Cookie Policy, Disclaimer, Terms and resume/job guidance pages.",
], compact=True)]
story += [para("Static deployment, connectivity and data boundaries", "H2x")]
story += [bullets([
    "The WebApp can be published as static files to GitHub Pages; nested routes and asset base paths must be verified on the published origin.",
    "The service worker/PWA can cache supported app assets. Installation, local-folder access, Google sign-in, notifications and offline capability vary by browser/platform.",
    "Manual/automatic Online or Disconnected Mode controls network-dependent actions. Weather, hosted AI and provider search need network access.",
    "External email, LinkedIn, WhatsApp, print, download, UPI intent or hosted checkout are handoffs. Opening a draft or payment intent does not prove delivery or settlement.",
    "Local Folder and Drive data are not moved or merged automatically. Gallery and vault proof binary files use IndexedDB and are browser-specific.",
], compact=True)]

story += [PageBreak(), para("7. Feature ID register", "H1x")]
story += [para("The register below combines the historical PH mapping with the current application inventory. Status is intentionally conservative: an implemented page or service still needs the applicable manual acceptance and deployment checks.")]
register_rows = [(a, b, c + " | " + d) for a, b, c, d in features]
story += [grid(["ID", "Feature area", "Current scope and status"], register_rows, [42, 132, CONTENT_W - 174])]

story += [PageBreak(), para("8. Not included or not guaranteed", "H1x")]
story += [para("These boundaries are part of the feature inventory. Do not describe these items as complete or verified unless the architecture is deliberately extended and the new behavior is accepted.")]
story += [bullets([
    "A secure backend for OAuth code exchange, refresh tokens, server-side user accounts, shared secrets or application APIs.",
    "A guaranteed server scheduler for sticky notes, exam reminders or no-show enforcement while every user browser is closed.",
    "Python installation, EasyOCR server deployment or a separate OCR service. Browser OCR uses the Rust/WASM English implementation; its accuracy must pass the stated corpus gate.",
    "Reliable OCR for every handwriting style, poor-quality image or non-English language; scanned-resume OCR through the Agent Chat processor.",
    "Automatic direct email delivery, LinkedIn publishing, verified payment receipt or UPI/checkout settlement from the static app.",
    "Microsoft Power BI service/DAX, general-purpose AI Q&A, causal analytics, or real maps without suitable location data.",
    "Public independent certificate verification, third-party accreditation or employer endorsement. Achievement pages are private ProfessionalHub records.",
    "Automatic cross-device synchronization for browser Local Folder, IndexedDB gallery images or vault proof files.",
    "A complete document recovery path for a forgotten vault passphrase or erased local browser data without a user-created supported backup.",
    "A complete candidate-profile export/restore control in the Web exam profile flow unless separately added and verified.",
], compact=False)]
story += [para("Acceptance and release notes", "H2x")]
story += [bullets([
    "Exercise sign-in/storage isolation with two test profiles and separate test Data Sources.",
    "For OCR, compare against ground truth; report clean-print character error rate and exact critical-field errors, not just whether text was returned.",
    "For static deployment, load/refresh nested routes and verify WASM, model, worker and theme assets under the actual GitHub Pages base path.",
    "For UI changes, review desktop and phone widths, theme contrast, keyboard focus and reduced-motion behavior.",
    "Keep current build/UAT evidence separate from this inventory. A status marked pending must remain pending until a tester records the result.",
], compact=False)]
story += [Spacer(1, 8), callout("Catalog maintenance", "When a module or integration changes, update the matching PH identifier, record the new capability and boundary, and add or update its manual UAT scenario. Do not create duplicate IDs for enhancements to an existing capability.")]


doc = SimpleDocTemplate(
    str(OUT), pagesize=A4,
    rightMargin=RIGHT, leftMargin=LEFT, topMargin=TOP, bottomMargin=BOTTOM,
    title="ProfessionalHub V3 Complete Feature Catalog",
    author="ProfessionalHub Project Documentation",
    subject="Current application features, limits and PH feature mapping",
    pageCompression=1,
)
doc.build(story, onFirstPage=draw_cover, onLaterPages=draw_page)
print(f"Created {OUT} ({OUT.stat().st_size} bytes)")
