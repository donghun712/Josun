"""Summarize the current appearance review without changing source artwork or saves."""
import hashlib
import json
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
REPORT = ROOT/'Reports/PlayerAppearance_20261023'


def main():
    issues = []
    before = json.loads((REPORT/'Before/Poses.json').read_text(encoding='utf-8-sig'))
    after = json.loads((REPORT/'After/Poses.json').read_text(encoding='utf-8-sig'))
    slots = json.loads((REPORT/'After/SkinSlots.json').read_text(encoding='utf-8-sig'))
    pose_keys = ['character','mounted','swordVariant','direction','bodyHeight','sourcePpu','heldPosition','heldScale']
    pose_consistent = len(before['rows']) == len(after['rows']) == 48 and all(
        all(a[key] == b[key] for key in pose_keys) for a,b in zip(before['rows'],after['rows']))
    if not pose_consistent:
        issues.append('Idle direction/normalization/held-sword anchor drift')
    sources = sorted({p['path'] for row in slots['rows'] for p in row['textures']})
    original_reference_time = (REPORT/'Before/Poses.json').stat().st_mtime
    source_rows = []
    for path in sources:
        file = ROOT/path
        row = {'path':path,'sha256':hashlib.sha256(file.read_bytes()).hexdigest(),
               'modifiedBeforeAudit':file.stat().st_mtime <= original_reference_time}
        source_rows.append(row)
        if not row['modifiedBeforeAudit']:
            issues.append('Unexpected source artwork modification: '+path)
    tests = []
    for name in ['EditMode','PlayMode','Native']:
        suite = ET.parse(REPORT/(name+'.xml')).getroot()
        row = {'suite':name,'passed':int(suite.attrib['passed']),'failed':int(suite.attrib['failed']),
               'skipped':int(suite.attrib['skipped']),
               'remainingSkippedTests':[c.attrib['fullname'] for c in suite.iter('test-case') if c.attrib.get('result') == 'Skipped']}
        tests.append(row)
        if row['failed'] or row['passed'] < 1:
            issues.append('Test failure: '+name)
    build = ROOT/'Build/Windows/JoseonPrototype_Data'
    assembly = build/'Managed/Joseon.Gameplay.dll'
    build_log = (REPORT/'Build.log').read_text(encoding='utf-8-sig',errors='replace')
    code_in_build = all(name in assembly.read_bytes() for name in [b'PlayerPortraitCatalog',b'PlayerVisualDirections'])
    resources = (build/'resources.assets').read_bytes().lower()
    music_preserved = all((theme+'_'+part).encode() in resources for theme in ['snow','palace','naval'] for part in ['intro','loop'])
    build_ok = 'Windows development prototype created:' in build_log and code_in_build and music_preserved and assembly.stat().st_mtime >= (REPORT/'After/Poses.json').stat().st_mtime
    if not build_ok:
        issues.append('Updated Windows payload missing or stale')
    required = [name+'_Motion.png' for name in ['Sword_Foot','Spear_Foot','Bow_Foot','Rifle_Foot','Sword_Mounted','Spear_Mounted','Bow_Mounted','Rifle_Mounted','YiSeongGye_Mounted']]
    required += ['Foot_Directions.png','Mounted_Directions.png','YiSunSin_Ship_Directions.png','Portrait_Source_Vs_Masked.png',
                 'Native_CharacterSelection.png','Native_SkinSelection.png','Native_HeroSelection.png']
    for image in required:
        if not (REPORT/'After'/image).exists():
            issues.append('Missing review capture: '+image)
    report = {
        'date':'2026-10-23','allChecksPassed':not issues,'issues':issues,
        'scope':{'footCharacters':4,'mountedRegularCharacters':4,'mountedHistoricalHero':1,'playerShipForms':2,
                 'motionSampleCaptures':576,'idleDirectionAndHeldSwordVariants':48,'shipDirections':8},
        'fixes':[
            'Resolve skin mapping by canonical source before name aliases; never by shared replacement texture.',
            'Cache replacement sprites by source AND composed texture to keep renderer-specific variants independent.',
            'Support explicit costume region masks while preserving equipment and source alpha.',
            'Use the same masked/composited portrait in character selection and the skin page.',
            'Use the same protected costume mask in editor preview and runtime.',
            'Use consistent near-diagonal visual direction hysteresis for walk and attack.',
            'Bridge the original hero preparation phase 2 with clean phase-1 art; contact timing unchanged.',
            'Restore stale applied texture overrides when a mapping stops matching.'
        ],
        'defaultIdlePoseAndHeldSwordGeometryPreserved':pose_consistent,
        'sourceArtwork':source_rows,'newSkinArtworkCreated':False,
        'skinGuide':'ArtTemplates/MotionSkins/README.md',
        'authoringSlotInventory':'Reports/PlayerAppearance_20261023/After/SkinSlots.json',
        'renderedReviewSheets':['Reports/PlayerAppearance_20261023/After/'+p for p in required],
        'validation':tests,'windowsBuildVerified':build_ok,'stageMusicAssetsPreservedInBuild':music_preserved,
        'userProfilePolicy':'Native UI tests and existing skin gameplay tests use isolated temporary profiles; real progress is not edited.',
        'scopeLimitations':[
            'Existing costume art is retained, not redrawn or historically re-certified.',
            'Most equipment and rider/horse pixels are baked into motion atlases, not independent skeletal parts.',
            'Direct skin swaps retain source alpha/frame layout. New silhouettes require a separate visual mesh/Metrics bake, never combat collider changes.',
            'No new purchasable skin content was registered or unlocked.',
            'Long-session subjective animation feel still benefits from a real gameplay check.'
        ]
    }
    (REPORT/'Validation.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({k:report[k] for k in ['allChecksPassed','issues','defaultIdlePoseAndHeldSwordGeometryPreserved','validation','windowsBuildVerified','stageMusicAssetsPreservedInBuild']},ensure_ascii=False,indent=2))
    if issues:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
