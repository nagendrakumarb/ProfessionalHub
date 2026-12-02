from zipfile import ZipFile
from xml.etree import ElementTree as ET
path = r'src/bugs.docx'
ns = {'w':'http://schemas.openxmlformats.org/wordprocessingml/2006/main'}
with ZipFile(path) as z:
    root = ET.fromstring(z.read('word/document.xml'))
body = root.find('w:body', ns)
for child in body:
    if child.tag.endswith('}p'):
        txt = ''.join(t.text or '' for t in child.findall('.//w:t', ns))
        if txt.strip(): print(txt)
    elif child.tag.endswith('}tbl'):
        print('[TABLE]')
        for row in child.findall('w:tr', ns):
            cells=[]
            for cell in row.findall('w:tc', ns):
                cells.append(''.join(t.text or '' for t in cell.findall('.//w:t', ns)))
            print(' | '.join(cells))
