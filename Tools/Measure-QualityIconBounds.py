"""Analyze alpha bounds; does not edit or regenerate any image."""
from pathlib import Path
import json
import re
from PIL import Image

root = Path(__file__).resolve().parents[1]
catalog = (root/'Assets/_Project/Scripts/Gameplay/Prototype/HistoricalItemIconCatalog.cs').read_text(encoding='utf-8-sig')
entries = []
for filename in sorted(set(re.findall(r'new Entry\("[^"]+", "([^"]+)"', catalog))):
    resource = 'PrototypeArt/ItemIcons_v2/' + filename
    path = root/'Assets/_Project/Resources'/ (resource + '.png')
    im = Image.open(path).convert('RGBA')
    alpha = im.getchannel('A').point(lambda x: 255 if x >= 32 else 0)
    box = alpha.getbbox()
    if box is None: raise ValueError('Empty icon: '+filename)
    l,t,r,b = box
    # Keep a small transparent guard band to protect thin tips and tassels.
    pad = round(max(r-l,b-t)*.035)
    l=max(0,l-pad); t=max(0,t-pad); r=min(im.width,r+pad); b=min(im.height,b+pad)
    entries.append(dict(resource=resource, x=l/im.width, y=1-b/im.height, width=(r-l)/im.width, height=(b-t)/im.height))
out = root/'Assets/_Project/Resources/Presentation/IconBounds.json'
out.parent.mkdir(parents=True,exist_ok=True)
out.write_text(json.dumps({'entries':entries},indent=2),encoding='utf-8')
report=root/'Reports/QualityPass_20261103/IconBounds.json'
report.write_text(out.read_text(encoding='utf-8'),encoding='utf-8')
print('Measured icons:',len(entries))
