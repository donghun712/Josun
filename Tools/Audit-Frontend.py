"""Read-only completion gates for the non-combat menu revision."""
from pathlib import Path
import hashlib
import json
import re
import xml.etree.ElementTree as ET
from datetime import datetime, timezone

ROOT = Path(__file__).resolve().parents[1]
REPORT = ROOT / 'Reports/Frontend_20261103'
checks = []


def check(name, passed, evidence):
    checks.append({'name': name, 'passed': bool(passed), 'evidence': str(evidence)})


for name, minimum in [('EditFinal', 1192), ('FinalPlay', 18), ('NativeFinal', 2)]:
    path = REPORT / (name + '.xml')
    if not path.exists():
        check(name, False, 'Missing result')
        continue
    result = ET.parse(path).getroot()
    check(name, int(result.get('failed', 1)) == 0 and int(result.get('passed', 0)) >= minimum,
          f"passed={result.get('passed')} failed={result.get('failed')} skipped={result.get('skipped')}")

review_path = REPORT / 'NativeReview.json'
review = json.loads(review_path.read_text(encoding='utf-8-sig')) if review_path.exists() else {}
captures = review.get('captures', [])
check('Native language/resolution layouts', len(captures) >= 59 and not review.get('errors', ['missing']),
      f'{len(captures)} captures; overflow/primary-action rendering errors={review.get("errors")}')
check('Every capture exists', bool(captures) and all((REPORT / (n + '.png')).exists() for n in captures), REPORT)
check('Browsing leaves isolated save unchanged', review.get('savedProfileUnchanged', False), review_path)

art_root = ROOT / 'Assets/_Project/Resources/Frontend'
previews = list((art_root / 'Stages').glob('Stage_*.png'))
check('32 clean stage previews', len(previews) == 32, len(previews))
metas = [p for p in art_root.rglob('*.png.meta') if 'Portraits' not in p.parts]
check('Original image aspect ratios preserved', len(metas) == 33 and all(re.search(r'nPOTScale:\s+0', p.read_text()) for p in metas), len(metas))
check('Generated background and exact prompt persisted', (art_root / 'InkLandscape_v1.png').exists() and (ROOT / 'ArtDirection/Frontend_20261103_Prompt.txt').exists(), art_root)

before_path = REPORT / 'ProfileBefore.json'
before = json.loads(before_path.read_text(encoding='utf-8-sig')) if before_path.exists() else {}
profile = Path(before.get('Path', 'missing-profile'))
current_hash = hashlib.sha256(profile.read_bytes()).hexdigest().upper() if profile.is_file() else ''
check('User profile unchanged', bool(current_hash) and current_hash == before.get('Hash'), current_hash)

source_root = ROOT / 'Assets/_Project/Scripts/Gameplay/Prototype'
sources = [source_root / name for name in ['PrototypeFrontendController.cs', 'PrototypeFrontendPresentation.cs',
    'PrototypeFrontendCatalogScreens.cs', 'FrontendTheme.cs', 'PrototypeExitDialog.cs']]
latest = max(p.stat().st_mtime for p in sources)
native = REPORT / 'NativeFinal.xml'
check('Latest frontend source rendered', native.exists() and native.stat().st_mtime >= latest, native)
assembly = ROOT / 'Build/Windows/JoseonPrototype_Data/Managed/Joseon.Gameplay.dll'
check('Latest frontend included in player build', assembly.exists() and assembly.stat().st_mtime >= latest, assembly)
build = REPORT / 'Build.log'
build_text = build.read_text(encoding='utf-8-sig', errors='replace') if build.exists() else ''
check('Windows build succeeded', bool(re.search(r"Build completed with a result of 'Succeeded'|Build succeeded|Windows development prototype created:", build_text)), build)

snapshot = {'generatedAtUtc': datetime.now(timezone.utc).isoformat(), 'passed': sum(c['passed'] for c in checks),
            'failed': sum(not c['passed'] for c in checks), 'checks': checks,
            'remaining': ['User review of menu image scale, text size and information hierarchy.',
                          'Previously deferred chapter-final stage production and special-weapon balance.']}
(REPORT / 'Validation.json').write_text(json.dumps(snapshot, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps(snapshot, ensure_ascii=False, indent=2))
raise SystemExit(1 if snapshot['failed'] else 0)
