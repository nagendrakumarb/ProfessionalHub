from pathlib import Path
import html
import re

from reportlab.lib import colors
from reportlab.lib.enums import TA_CENTER, TA_LEFT
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.units import mm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import BaseDocTemplate, Frame, PageBreak, PageTemplate, Paragraph, Spacer, Table, TableStyle

ROOT = Path(r"F:\Local\MY-IAAS\ON-Prem\V3\ProfessionalHub\SmnticEdtn-II")
SOURCE = ROOT / "tmp" / "ProfessionalHub-V3-Features-source.txt"
OUTPUT = ROOT / "tmp" / "ProfessionalHub-V3-Features-old-reconstructed.pdf"
FONT = r"C:\Windows\Fonts\Nirmala.ttc"
NAVY = colors.HexColor("#17324d")
TEAL = colors.HexColor("#147d72")
MUTED = colors.HexColor("#627d98")
PALE = colors.HexColor("#eef5f5")

pdfmetrics.registerFont(TTFont("Nirmala", FONT, subfontIndex=0))
page_w, page_h = A4

class FormattedCatalog(BaseDocTemplate):
    pass

doc = FormattedCatalog(str(OUTPUT), pagesize=A4, leftMargin=20*mm, rightMargin=20*mm,
                       topMargin=21*mm, bottomMargin=18*mm,
                       title="ProfessionalHub — Complete Application Feature Inventory and Enhancement Mapping",
                       author="ProfessionalHub project documentation")
frame = Frame(doc.leftMargin, doc.bottomMargin, page_w-doc.leftMargin-doc.rightMargin,
              page_h-doc.topMargin-doc.bottomMargin, id="body")

def draw_page(canvas, document):
    if document.page > 2:
        canvas.saveState()
        canvas.setStrokeColor(colors.HexColor("#d7e0ea"))
        canvas.setLineWidth(.5)
        canvas.line(doc.leftMargin, page_h-14*mm, page_w-doc.rightMargin, page_h-14*mm)
        canvas.setFont("Nirmala", 7.5)
        canvas.setFillColor(MUTED)
        canvas.drawString(doc.leftMargin, page_h-11*mm, "PROFESSIONALHUB  /  FEATURE INVENTORY")
        canvas.drawRightString(page_w-doc.rightMargin, 9*mm, f"{document.page}")
        canvas.drawString(doc.leftMargin, 9*mm, "Reformatted from recovered PDF text; original layout was unavailable")
        canvas.restoreState()
    elif document.page == 2:
        canvas.saveState()
        canvas.setFont("Nirmala", 7.5)
        canvas.setFillColor(MUTED)
        canvas.drawRightString(page_w-doc.rightMargin, 9*mm, "Contents")
        canvas.restoreState()

doc.addPageTemplates([PageTemplate(id="catalog", frames=[frame], onPage=draw_page)])

styles = {
    "cover_title": ParagraphStyle("cover_title", fontName="Nirmala", fontSize=26, leading=32, textColor=NAVY, alignment=TA_LEFT, spaceAfter=12),
    "cover_subtitle": ParagraphStyle("cover_subtitle", fontName="Nirmala", fontSize=12, leading=18, textColor=TEAL, spaceAfter=14),
    "cover_note": ParagraphStyle("cover_note", fontName="Nirmala", fontSize=9, leading=14, textColor=MUTED, spaceAfter=8),
    "toc_heading": ParagraphStyle("toc_heading", fontName="Nirmala", fontSize=20, leading=25, textColor=NAVY, spaceAfter=15),
    "toc_item": ParagraphStyle("toc_item", fontName="Nirmala", fontSize=10, leading=16, textColor=NAVY, leftIndent=5, spaceAfter=4),
    "body": ParagraphStyle("body", fontName="Nirmala", fontSize=9.3, leading=13.2, textColor=NAVY, spaceAfter=5.5, alignment=TA_LEFT),
    "list": ParagraphStyle("list", fontName="Nirmala", fontSize=9.1, leading=12.5, textColor=NAVY, leftIndent=15, firstLineIndent=-10, spaceAfter=3),
    "h1": ParagraphStyle("h1", fontName="Nirmala", fontSize=17, leading=21, textColor=NAVY, spaceBefore=2, spaceAfter=10, keepWithNext=True),
    "h2": ParagraphStyle("h2", fontName="Nirmala", fontSize=12, leading=15, textColor=TEAL, spaceBefore=11, spaceAfter=5, keepWithNext=True),
    "h3": ParagraphStyle("h3", fontName="Nirmala", fontSize=10, leading=13, textColor=NAVY, spaceBefore=7, spaceAfter=4, keepWithNext=True),
    "label": ParagraphStyle("label", fontName="Nirmala", fontSize=8.5, leading=11, textColor=MUTED, spaceBefore=4, spaceAfter=3, keepWithNext=True),
}

section_titles = [
    "Application architecture and major products",
    "WebApp – Complete functional inventory",
    "Open Exam Suite – Complete feature inventory",
    "Shared and reusable infrastructure",
    "Other application pages and utilities",
    "Consolidated status register",
    "Technical limitations – consolidated",
    "Features that should be combined instead of developed independently",
    "How I recommend mapping your new requirements",
    "My suggested master development roadmap",
    "One important recommendation before your next change list",
]
toc_titles = [re.sub(r"^\d+\.\s*", "", title) for title in section_titles]

def inline_markup(raw):
    safe = html.escape(raw, quote=False)
    safe = re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", safe)
    safe = re.sub(r"`(.+?)`", r"<font name='Nirmala'>\1</font>", safe)
    return safe

def clean_source():
    raw = SOURCE.read_text(encoding="utf-8")
    chunks = re.split(r"===== PAGE \d+ =====\s*", raw)
    cleaned = []
    for chunk in chunks:
        skip_title_continuation = False
        for line in chunk.splitlines():
            line = line.strip().replace("\ufffd", "–")
            if skip_title_continuation:
                skip_title_continuation = False
                if line == "Enhancement Mapping":
                    continue
            if not line:
                cleaned.append("")
                continue
            if line.startswith("11/28/26, 2:28 PM ChatGPT") or line.startswith("ChatGPT"):
                continue
            if line.startswith("https://chatgpt.com/s/") or re.fullmatch(r"\d+/47", line):
                continue
            if line.startswith("ProfessionalHub – Complete Application Feature Inventory"):
                skip_title_continuation = True
                continue
            # Remove the PDF export's suggested-prompt buttons after the actual report conclusion.
            if line.startswith("మీకు కావాలంటే"):
                break
            cleaned.append(line)
    return cleaned

lines = clean_source()
story = []

# Cover page
story.append(Spacer(1, 45*mm))
story.append(Paragraph("PROFESSIONALHUB", ParagraphStyle("brand", fontName="Nirmala", fontSize=10, leading=13, textColor=TEAL, spaceAfter=12)))
story.append(Paragraph("Complete Application<br/>Feature Inventory &amp;<br/>Enhancement Mapping", styles["cover_title"]))
story.append(Paragraph("Legacy feature document · Reformatted edition", styles["cover_subtitle"]))
accent = Table([[""]], colWidths=[36*mm], rowHeights=[2.2*mm])
accent.setStyle(TableStyle([("BACKGROUND", (0,0), (-1,-1), TEAL), ("LINEBELOW", (0,0), (-1,-1), 0, TEAL)]))
story.append(accent)
story.append(Spacer(1, 12*mm))
story.append(Paragraph("This edition preserves the recovered feature inventory and enhancement mapping while presenting it as a standalone project document. Chat export headers, page links, and interface suggestions have been removed. The original PDF binary was unavailable, so its exact typography and pagination could not be restored.", styles["cover_note"]))
story.append(Spacer(1, 6*mm))
story.append(Paragraph("Scope", ParagraphStyle("scope_title", fontName="Nirmala", fontSize=10, leading=13, textColor=NAVY, spaceAfter=3)))
story.append(Paragraph("Application architecture · WebApp modules · Open Exam Suite · Shared infrastructure · Feature status · Technical limitations · Requirement mapping · Development roadmap", styles["cover_note"]))
story.append(PageBreak())

# Contents page
story.append(Paragraph("Contents", styles["toc_heading"]))
for index, title in enumerate(toc_titles, 1):
    story.append(Paragraph(f"<font color='#147d72'>{index:02d}</font> &nbsp; {html.escape(title)}", styles["toc_item"]))
story.append(Spacer(1, 9*mm))
note = Table([[Paragraph("Document note: feature statuses and implementation claims are retained from the recovered source text; this formatting pass does not independently revalidate them against the current application.", styles["cover_note"])]], colWidths=[page_w-doc.leftMargin-doc.rightMargin])
note.setStyle(TableStyle([("BACKGROUND", (0,0), (-1,-1), PALE), ("BOX", (0,0), (-1,-1), .5, colors.HexColor("#cfdfdf")), ("LEFTPADDING", (0,0), (-1,-1), 10), ("RIGHTPADDING", (0,0), (-1,-1), 10), ("TOPPADDING", (0,0), (-1,-1), 8), ("BOTTOMPADDING", (0,0), (-1,-1), 8)]))
story.append(note)
story.append(PageBreak())

for line in lines:
    if not line:
        continue
    stripped = line.strip()
    match = re.match(r"^(\d{1,2})\.\s+(.+)$", stripped)
    if match and any(stripped == title for title in section_titles):
        story.append(Paragraph(inline_markup(stripped), styles["h1"]))
        continue
    if re.match(r"^[A-Z]\d{0,2}\.\s+", stripped):
        story.append(Paragraph(inline_markup(stripped), styles["h2"]))
        continue
    if re.match(r"^\d+\.\s+", stripped):
        story.append(Paragraph("• &nbsp;" + inline_markup(re.sub(r"^\d+\.\s+", "", stripped)), styles["list"]))
        continue
    if re.match(r"^[-*•]\s+", stripped):
        story.append(Paragraph("• &nbsp;" + inline_markup(re.sub(r"^[-*•]\s+", "", stripped)), styles["list"]))
        continue
    if stripped in {"Potential related enhancements", "Potential enhancements", "Features worth combining with Resume Tools", "Shared infrastructure", "Integration requirement", "Required functionality", "Important limitations", "Existing functions", "Existing features", "Potential integration", "Primary module", "Related existing feature", "Requirement or problem", "Expected behaviour", "Capabilities", "Feature Data access area", "Application components"}:
        story.append(Paragraph(inline_markup(stripped), styles["h3"]))
        continue
    if len(stripped) < 58 and stripped.endswith(":"):
        story.append(Paragraph(inline_markup(stripped), styles["label"]))
        continue
    story.append(Paragraph(inline_markup(stripped), styles["body"]))

doc.build(story)
print(f"Wrote {OUTPUT}")
print(f"Recovered content lines: {len(lines)}")
