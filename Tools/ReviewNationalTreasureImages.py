"""QA contact sheet only. Does not edit or produce runtime art assets."""
import argparse, json, math
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

parser = argparse.ArgumentParser()
parser.add_argument('queue')
parser.add_argument('--offset', type=int, default=0)
parser.add_argument('--count', type=int, default=12)
parser.add_argument('--generated', action='store_true')
parser.add_argument('--only-generated', action='store_true')
parser.add_argument('--output', required=True)
args = parser.parse_args()
data = json.loads(Path(args.queue).read_text(encoding='utf-8-sig'))
available = [row for row in data['entries'] if row.get('generatedPath')] if args.only_generated else data['entries']
entries = available[args.offset:args.offset+args.count]
if not entries:
    raise SystemExit('No QA entries selected')
sheet = Image.new('RGB', (1600, 420*math.ceil(len(entries)/4)), (45,49,54))
draw = ImageDraw.Draw(sheet)
font = ImageFont.truetype('C:/Windows/Fonts/malgun.ttf', 16)
for i, row in enumerate(entries):
    x,y = (i%4)*400,(i//4)*420
    file = row.get('generatedPath') if args.generated else row.get('ref') or row['referencePaths'][0]
    with Image.open(file) as original:
        thumb = original.convert('RGBA')
        thumb.thumbnail((380,340))
        sheet.paste(thumb,(x+(400-thumb.width)//2,y+(340-thumb.height)//2),thumb)
    draw.text((x+8,y+347),f"{args.offset+i} {row['id']}\n{row.get('name',row.get('officialName',''))}",font=font,fill='white')
sheet.save(args.output)
print(args.output)
