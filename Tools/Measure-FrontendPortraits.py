"""Measure source alpha for UI framing; never modifies the generated PNGs."""
from pathlib import Path
import hashlib
import json
from PIL import Image

root = Path(__file__).resolve().parents[1]
directory = root / 'Assets/_Project/Resources/Frontend/Portraits'
entries, evidence = [], []
for path in sorted(directory.glob('*.png')):
    image = Image.open(path)
    assert image.mode == 'RGBA', f'Missing alpha: {path}'
    alpha = image.getchannel('A')
    histogram = alpha.histogram()
    assert histogram[0] > image.width * image.height * .2, f'Background is not transparent: {path}'
    bounds = alpha.point(lambda value: 255 if value >= 128 else 0).getbbox()
    assert bounds is not None, f'Empty portrait: {path}'
    x0, y0, x1, y1 = bounds
    padding = round(max(x1 - x0, y1 - y0) * .025)
    left, top = max(0, x0 - padding), max(0, y0 - padding)
    right, bottom = min(image.width, x1 + padding), min(image.height, y1 + padding)
    entries.append({'name': path.stem, 'x': left / image.width, 'y': (image.height - bottom) / image.height,
                    'width': (right - left) / image.width, 'height': (bottom - top) / image.height})
    if path.stem in {'Sword_v1', 'Spear_v1', 'Bow_v1', 'Rifle_v1'}:
        # Analyze the top of the silhouette for a readable waist-up card crop.
        # This records UV metadata only; it does not crop or resave the artwork.
        card_bottom = round(y0 + (y1 - y0) * .57)
        card_mask = alpha.point(lambda value: 255 if value >= 128 else 0).crop((0, y0, image.width, card_bottom))
        cx0, _, cx1, _ = card_mask.getbbox()
        card_left, card_right = max(0, cx0 - padding), min(image.width, cx1 + padding)
        card_bottom = min(image.height, card_bottom + padding)
        entries.append({'name': path.stem + '_Card', 'x': card_left / image.width, 'y': (image.height - card_bottom) / image.height,
                        'width': (card_right - card_left) / image.width, 'height': (card_bottom - top) / image.height})
    evidence.append({'asset': str(path.relative_to(root)), 'width': image.width, 'height': image.height,
                     'transparentPixels': histogram[0], 'bodyBoundsTopLeft': bounds,
                     'sha256': hashlib.sha256(path.read_bytes()).hexdigest()})
assert len(evidence) == 6 and len(entries) == 10
(directory / 'Bounds.json').write_text(json.dumps({'entries': entries}, indent=2), encoding='utf-8')
report = root / 'Reports/FrontendPortraits_20261103'
report.mkdir(parents=True, exist_ok=True)
(report / 'SourceImageAudit.json').write_text(json.dumps(evidence, indent=2), encoding='utf-8')
print(f'Analyzed {len(evidence)} transparent portraits and four card crops; source PNGs unchanged.')
