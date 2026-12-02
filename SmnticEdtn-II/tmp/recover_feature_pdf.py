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
from reportlab.platypus import BaseDocTemplate, Frame, PageBreak, PageTemplate, Paragraph, Spacer

ROOT = Path(r"F:\Local\MY-IAAS\ON-Prem\V3\ProfessionalHub\SmnticEdtn-II")
SOURCE = ROOT / "tmp" / "ProfessionalHub-V3-Features-source.txt"
OUTPUT = ROOT / "tmp" / "ProfessionalHub-V3-Features-old-reconstructed.pdf"

pdfmetrics.registerFont(TTFont("Nirmala", r"C:\Windows\Fonts\Nirmala.ttc", subfontIndex=0))
page_w, page_h = A4
styles = {
    "body": ParagraphStyle("body", fontName="Nirmala", fontSize=7.6, leading=9.4, textColor=colors.HexColor("#172b4d"), spaceAfter=2.1, alignment=TA_LEFT, wordWrap="CJK"),
    "h1": ParagraphStyle("h1", fontName="Nirmala", fontSize=12, leading=14, textColor=colors.HexColor("#123c56"), spaceBefore=4, spaceAfter=5, keepWithNext=True),
    "h2": ParagraphStyle("h2", fontName="Nirmala", fontSize=10, leading=12, textColor=colors.HexColor("#176a70"), spaceBefore=3, spaceAfter=4, keepWithNext=True),
    "h3": ParagraphStyle("h3", fontName="Nirmala", fontSize=8.6, leading=10.5, textColor=colors.HexColor("#405d73"), spaceBefore=2.5, spaceAfter=3, keepWithNext=True),
    "notice": ParagraphStyle("notice", fontName="Nirmala", fontSize=7.1, leading=8.5, textColor=colors.HexColor("#6b7280"), alignment=TA_CENTER),
}

class RecoveryDoc(BaseDocTemplate):
    pass

doc = RecoveryDoc(str(OUTPUT), pagesize=A4, leftMargin=17*mm, rightMargin=17*mm, topMargin=15*mm, bottomMargin=17*mm,
                  title="ProfessionalHub V3 Features — Reconstructed Previous Version",
                  author="Recovered from pre-replacement text extraction")
frame = Frame(doc.leftMargin, doc.bottomMargin, page_w-doc.leftMargin-doc.rightMargin, page_h-doc.topMargin-doc.bottomMargin, id="body")

def draw_footer(canvas, document):
    canvas.saveState()
    canvas.setFont("Nirmala", 6.5)
    canvas.setFillColor(colors.HexColor("#66788a"))
    canvas.drawString(doc.leftMargin, 8*mm, "RECONSTRUCTED FROM EXTRACTED TEXT · Original PDF formatting may differ")
    canvas.drawRightString(page_w-doc.rightMargin, 8*mm, f"Page {document.page}")
    canvas.restoreState()

doc.addPageTemplates([PageTemplate(id="recovery", frames=[frame], onPage=draw_footer)])

text = SOURCE.read_text(encoding="utf-8")
page_chunks = re.split(r"===== PAGE (\d+) =====\s*", text)
if len(page_chunks) < 3 or len(page_chunks) % 2 != 1:
    raise ValueError("The extracted source does not contain recognizable page sections.")

story = []
page_numbers = page_chunks[1::2]
page_bodies = page_chunks[2::2]
for index, (source_page, body) in enumerate(zip(page_numbers, page_bodies)):
    lines = body.splitlines()
    for raw in lines:
        line = raw.rstrip()
        if not line.strip():
            story.append(Spacer(1, 2.2))
            continue
        heading = re.match(r"^(#{1,3})\s+(.*)$", line)
        if heading:
            level = len(heading.group(1))
            content = html.escape(heading.group(2))
            story.append(Paragraph(content, styles[f"h{level}"]))
            continue
        line = html.escape(line, quote=False)
        line = re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", line)
        line = re.sub(r"`(.+?)`", r"<font name='Nirmala'>\1</font>", line)
        if re.match(r"^\s*[-*]\s+", raw):
            line = "&#8226; " + re.sub(r"^\s*[-*]\s+", "", line)
        story.append(Paragraph(line, styles["body"]))
    if index + 1 < len(page_bodies):
        story.append(PageBreak())

doc.build(story)
print(f"Wrote {OUTPUT}")
print(f"Extracted source pages: {len(page_bodies)}")
