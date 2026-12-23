"""Verify music provenance, PCM outputs, Unity test results and refreshed Windows build."""
import hashlib
import json
from pathlib import Path
import wave
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
REPORTS = ROOT/'Reports/StageMusic_20261023'


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    preparation = json.loads((REPORTS/'Preparation.json').read_text(encoding='utf-8'))
    integration = json.loads((REPORTS/'Integration.json').read_text(encoding='utf-8-sig'))
    issues, sources, assets, tests = [], [], [], []
    for track in preparation['tracks']:
        original = Path(track['source'])
        intact = original.exists() and sha(original) == track['sourceSha256']
        sources.append({'theme': track['theme'], 'sourceUnchanged': intact})
        if not intact:
            issues.append('Source integrity: '+track['theme'])
        for part in ['intro', 'loop']:
            asset = ROOT/track[part+'Asset']
            matched = asset.exists() and sha(asset) == track[part+'Sha256']
            with wave.open(str(asset), 'rb') as pcm:
                valid = pcm.getnchannels() == 2 and pcm.getframerate() == 44100 and pcm.getsampwidth() == 2
                seconds = pcm.getnframes()/pcm.getframerate()
            assets.append({'asset': str(asset.relative_to(ROOT)), 'manifestHashMatches': matched, 'validStereoPcm': valid, 'seconds': seconds})
            if not matched or not valid:
                issues.append('Prepared asset mismatch: '+str(asset))
        if abs(track['finalLoop']['integratedLufs']-preparation['targetLoopLufs']) > .35:
            issues.append('Loudness target: '+track['theme'])
        if max(track['finalLoop']['truePeakDbtp'], track['finalIntro']['truePeakDbtp']) > preparation['maxTruePeakDbtp']:
            issues.append('Peak headroom: '+track['theme'])
    for label in ['EditMode', 'PlayMode', 'Native']:
        tree = ET.parse(REPORTS/(label+'.xml')).getroot()
        row = {'suite': label, 'passed': int(tree.attrib['passed']), 'failed': int(tree.attrib['failed']),
               'skipped': int(tree.attrib['skipped']), 'result': tree.attrib['result'],
               'skippedTests': [n.attrib['fullname'] for n in tree.iter('test-case') if n.attrib.get('result') == 'Skipped']}
        tests.append(row)
        if row['failed'] or not row['passed']:
            issues.append('Unity tests: '+label)
    build = ROOT/'Build/Windows/JoseonPrototype.exe'
    # Unity's launcher EXE is copied unchanged from the editor with its original timestamp.
    # Freshness must be checked on the rebuilt game assembly and serialized/audio data.
    data = build.parent/'JoseonPrototype_Data'
    payloads = [data/'Managed/Joseon.Gameplay.dll', data/'resources.assets', data/'resources.resource']
    log = (REPORTS/'Build.log').read_text(encoding='utf-8-sig', errors='replace')
    reference_time = (REPORTS/'Preparation.json').stat().st_mtime
    payloads_fresh = all(p.exists() and p.stat().st_mtime >= reference_time for p in payloads)
    resource_bytes = (data/'resources.assets').read_bytes().lower()
    music_names_present = all((theme+'_'+part).encode() in resource_bytes for theme in ['snow','palace','naval'] for part in ['intro','loop'])
    build_valid = build.exists() and 'Windows development prototype created:' in log and payloads_fresh and music_names_present
    if not build_valid:
        issues.append('Windows build not freshly verified')
    themes = {}
    for stage in integration['stages']:
        themes.setdefault(stage['theme'], []).append(stage['stageId'])
    if not all(c['available'] for c in integration['clips']):
        issues.append('Missing imported music resource')
    report = {'date': '2026-10-23', 'allAutomatedChecksPassed': not issues, 'issues': issues,
              'originals': sources, 'preparedAssets': assets, 'unityTests': tests,
              'stageCoverage': themes, 'windowsBuildVerified': build_valid,
              'windowsExecutable': str(build), 'windowsExecutableSha256': sha(build) if build.exists() else '',
              'freshGameAndResourcePayloads': payloads_fresh, 'allSixMusicClipsInBuiltResources': music_names_present,
              'humanChecksPending': ['Listen to the new intro/body/cyclic joins for musical continuity.',
                                    'Review historical instrument/cultural character and musical arrangement by listening.',
                                    'Check music versus weapons, cannon/explosion and warning cues during real gameplay.'],
              'userProfilePolicy': 'Added tests use isolated temporary profiles. No profile unlock, stage or balance changes were implemented.'}
    (REPORTS/'Validation.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    print(json.dumps(report, ensure_ascii=False, indent=2))
    if issues:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
