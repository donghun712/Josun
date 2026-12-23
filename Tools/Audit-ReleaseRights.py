"""Offline release inventory. Use --notices before building and --packed after."""
from pathlib import Path
from collections import Counter
import hashlib,json,csv,sys
root=Path(__file__).resolve().parents[1]
import os
os.chdir(root)
out=Path('Reports/R11')
out.mkdir(exist_ok=True)
resources=Path("Assets/_Project/Resources")
notice=Path('Assets/StreamingAssets/ThirdPartyNotices')
def read(p):return json.loads(Path(p).read_text(encoding='utf-8-sig'))
def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def save(name,rows):
 with (out/name).open("w",encoding="utf-8-sig",newline="") as f:
  w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
sfx={e['name']:e for p in ['Reports/QualityPass_20261103/Audio/AudioManifest.json',out/'ImpactSources.json'] for e in read(p)}
sounds=read(resources/'PrototypeAudio/Quality/Credits.json')
records={}
for file in ['Reports/NationalTreasurePhotoSources_v1.json','Reports/NationalTreasureAlternativePhotoSources_v1.json']:
 for row in read(file)['entries']:
  for a in row['candidates']:
   records[row['id'],a['url'],a['licenseCode']]=a
art=read(resources/'Collectibles/NationalTreasureArtManifest.json')['entries']
by_path={resources/(e['resourcePath']+'.png'):e for e in art}
assert len(by_path)==353 and len(set(e['id'] for e in art))==353
assert set((resources/'Collectibles/PixelArt').glob('*.png'))==set(by_path)
labels={'A':'공공누리 제1유형 (출처표시)','E':'공공누리 제0유형','ORIGINAL':'독립 제작 대체화','PD-Art':'PD-Art (국가별 확인)'}
lines=['조선 / Joseon · 미술 및 음향 출처','',
'국보 도트 일러스트는 아래 자료를 참고하여 게임용으로 새로 그리거나 변형했습니다.',
'공공누리 이용 조건 https://www.kogl.or.kr/info/license.do',
'사진·자료의 권리는 각 권리자에게 있으며 자료 제공 기관은 게임을 보증하지 않습니다.','']
for e in art:
 code=e['licenseCode']
 if code in ('A','E'):
  row=records[e['id'],e['imageUrl'],code]
  if code=='E':assert '제0유형' in row['licenseEvidence']
  if e['provider']=='국가유산청':assert row['allowedForCommercialDerivative']
  assert e['photoSourcePage']
 if code=='ORIGINAL':assert e['independentCreationConfirmed'];continue
 lines.extend([e['officialName']+' · '+labels[code],
             ' / '.join(filter(None,[e['provider'],e['copyrightHolder'],e['photoDescription']])),
             e['photoSourcePage'],e['imageUrl'],''])
lines+=['국립고궁박물관 소장 영친왕 곤룡포 참고',read('SourceArt/RoyalAura/Art_Manifest.json')['historical_reference']['page'],
        '국립중앙박물관 소장 신수8552 참고',read('ArtDirection/Choice_Art_Review_20261019.json')['reference']['url'],
        '', 'Effects · mixed, edited and resampled · CC0 1.0 https://creativecommons.org/publicdomain/zero/1.0/']
for author in sounds['sources']:lines.extend([author['author'],*author['pages']])
lines+=['','Roboto Mono 3.000 · Copyright 2015 The Roboto Mono Project Authors (https://github.com/googlefonts/robotomono)',
        'Apache License 2.0 · RobotoMono-LICENSE.txt']
if '--notices' in sys.argv:
 (notice/'Art-Audio-Credits.txt').write_text('\n'.join(lines)+'\n',encoding='utf-8-sig')
 notices=['Perfect DOS VGA 437 (Zeh Fernando) · included in Unity Core RP Debug UI. Not for separate sale.',
          'Unity Companion License · https://unity.com/legal/licenses/unity-companion-license']
 for suffix in ['burst','localization','nuget.newtonsoft-json','render-pipelines.core','render-pipelines.universal']:
  pkg='com.unity.'+suffix
  version=read('Packages/packages-lock.json')['dependencies'][pkg]['version']
  folder,=[d for d in Path('Library/PackageCache').glob(pkg+'@*') if read(d/'package.json')['version']==version]
  notices.append(pkg+' '+version)
  if (folder/'LICENSE.md').exists(): notices.append((folder/'LICENSE.md').read_text(encoding='utf-8-sig'))
  notices.append((folder/'Third Party Notices.md').read_text(encoding='utf-8-sig'))
 (notice/'Unity-Package-Notices.txt').write_text('\n\n'.join(notices),encoding='utf-8-sig')
if '--packed' in sys.argv:
 pack=set((out/'PackedPaths.txt').read_text(encoding='utf-8-sig').splitlines())
 assert all(p.as_posix() in pack for p in by_path)
 assert not any('heritage.1113601170000_v1' in p for p in pack)
 assert 'Assets/_Project/Resources/PrototypeArt/Weapon_Jujakung.png' not in pack
 assert 'Assets/_Project/Resources/PrototypeArt/ItemIcons_v2/Jujakung.png' in pack
else:pack=None
reviews={p.as_posix():p.read_text(encoding='utf-8-sig') for p in list(Path('ArtDirection').glob('*.json'))+[Path('SourceArt/RoyalAura/Art_Manifest.json')]}
for pattern in ['*prompt*','*Art_Review*','*Art_Production*','*Ship_Visual_Revision*','*Icon_Revision*','*Generation_Prompts*']:
 for p in Path('Reports').glob(pattern):
  if p.suffix in ('.txt','.md','.json'):reviews[p.as_posix()]=p.read_text(encoding='utf-8-sig')
supplied={e['path']:e['sha256'].lower() for e in read('Reports/Supplied_Art_Integrity_v1.8.json')['files']}
music={}
for track in read('Reports/StageMusic_20261023/Preparation.json')['tracks']:
 for part in ['intro','loop']:
  music[track[part+'Asset']]=track[part+'Sha256']
originals=[(Path(t['source']),t['sourceSha256']) for t in read('Reports/StageMusic_20261023/Preparation.json')['tracks']]
honor=resources/'PrototypeAudio/Honor_at_the_Frozen_Gate.mp3'
music[honor.as_posix()]=next(x for x in Path('Reports/combat-music-2026-10-07.txt').read_text().splitlines() if len(x)==64).lower()
originals.append((honor,music[honor.as_posix()]))
audio=[]
for original,expected in originals:
 exists=original.is_file()
 data=original.read_bytes()[:65536] if exists else b''
 audio.append(dict(file=original.name,platform='Gemini (사용자 확인)',sha256=expected,matched=exists and digest(original)==expected,
  google_ai_marker=b'Created by Google Generative AI' in data,synthid_marker=b'Applied imperceptible SynthID watermark' in data))
save('MusicEvidence.csv',audio)
generated=Path.home()/'.codex/generated_images/01a0e809-a14e-7291-8dd9-5cf32c8dae18'
sources=out/'GenerationHashes.json'
if '--reindex' in sys.argv:
 assert generated.is_dir()
 index={digest(p):p.name for p in generated.glob('*.png')}
 sources.write_text(json.dumps(index,indent=1))
index=read(sources)
regions={'CoastalRuin':(486,610),'GaegyeongGate':(32,80),'HansanPine':(57,546),
 'NightGate':(1050,107),'PalaceHall':(485,133),'SnowGate':(1026,567)}
atlas='exec-0e7197f5-41b5-40e7-adb3-414023657301.png'
if '--reindex' in sys.argv:
 from PIL import Image
 import numpy as np
 sheet=np.asarray(Image.open(generated/atlas))
 verified={}
 for key,(x,y) in regions.items():
  target=resources/('Presentation/Landmark_'+key+'.png')
  pixels=np.asarray(Image.open(target)); height,width=pixels.shape[:2]
  assert np.array_equal(pixels[:,:,:3],sheet[y:y+height,x:x+width,:3])
  verified[key]=dict(x=x,y=y,width=width,height=height,sha256=digest(target),atlas=atlas,atlasHash=digest(generated/atlas))
 (out/'LandmarkMatches.json').write_text(json.dumps(verified,indent=1))
verified=read(out/'LandmarkMatches.json')
inventory=[]
for p in sorted(resources.rglob('*')):
 if p.suffix.lower() not in ('.png','.wav','.mp3','.ttf'):continue
 f=p.as_posix()
 k=p.stem
 h=digest(p)
 source=''; ref=''; kind='graphic';rights='출처 증빙 필요';credit=''
 if p in by_path:
  e=by_path[p]; code=e['licenseCode']
  kind="treasure";rights=labels[code];source=e['photoSourcePage'];ref=e['imageUrl']
  credit=' / '.join(filter(None,[e['officialName'],e['provider'],e['copyrightHolder']]))
 elif p.suffix=='.ttf':
  assert b'\0R\0o\0b\0o\0t\0o\0 \0M\0o\0n\0o' in p.read_bytes()
  kind='font';source='Roboto Mono 3.000 · name table';rights='Apache-2.0';ref='RobotoMono-LICENSE.txt'
 elif k in sfx and p.parent.name=='Quality':
  kind='sound';rights='CC0-1.0';source=' | '.join(sfx[k]['sources']);ref='PrototypeAudio/Quality/Credits.json'
  assert sfx[k]['sha256']==h and all(Path(x).is_file() for x in sfx[k]['sources'])
 elif p.suffix in ('.wav','.mp3'):
  assert music[f]==h
  kind='music';source={'Snow':'Across_the_Frozen_Pass.mp3','Palace':'보이지_않는_칼날.mp3','Naval':'Iron_Shell_Upon_The_Tide.mp3','Honor':'Honor_at_the_Frozen_Gate.mp3'}[k.split('_')[0]]
  rights='Gemini 제작 확인 · 입력물 권리와 제작 당시 계약 보존'
 else:
  source=' | '.join(fn for fn,txt in reviews.items() if p.name in txt or f[:-4] in txt or '"'+k+'"' in txt)
  if f in supplied and h==supplied[f]:source='Reports/Supplied_Art_Integrity_v1.8.json (SHA256 일치)'
  if '/Frontend/Stages/' in f:
   source='ArtDirection/Frontend_20261103.json (Unity 카메라 렌더)'
  if '/ItemIcons_v2/' in f and not source:source='Reports/Historical_Item_Icon_Revision_v2.json (묶음 기록)'
  if '/EnemyMotion/Enemy_Boss' in f:source='Tools/MakeChapterBosses.cjs | Reports/BossReview-R3.md'
  if '/MountedMotion/' in f and not source:source='Reports/mounted-image-prompts-2026-10-07.txt (묶음 기록)'
  if source:rights='관련 제작 기록 · 원본 권리 확인 필요'
  if k in ('TitleInk','AtlasInk'):source='R8 imagegen';rights='AI 생성 · 상점 고지 검토'
  if '/Frontend/Stages/' in f:rights='게임 렌더 · 배경 원본과 연동'
  if k.startswith(('Player_', 'Weapon_', 'MotionReference_')):ref='초기 시트 및 참고 이미지의 권리 이력 확인'
 if k.startswith('MotionReference_'):
  source='Assets/_Project/Scripts/Editor/MotionSkinTemplateBuilder.cs · GeneratedSlot';rights='코드 생성 참조'
 if k.startswith('Landmark_'):
  assert verified[k[9:]]['sha256']==h
  source='LandmarkMatches.json (RGB 일치)';rights='AI 원본 파생 · 상점 고지 검토'
 if k=='Weapon_Jujakung':
  source='사용자 제공 주작궁 참고 이미지 (codex-clipboard-1d8c02db-9499-4afe-b7ec-85a27c6bdb05.png) · 원본 대조 불가'
  rights='사용자 이미지의 권리 증빙 필요'
 if '/EnemyMotion/Enemy_Boss' in f: rights='코드 제작 · 제작 기록 보존'
 if h in index:
  source=(source+' | ' if source else '')+index[h]
  if kind=='graphic':rights='AI 원본 일치 · 입력물 권리 확인'
 inventory.append(dict(path=f,kind=kind,rights=rights,source=source,reference=ref,credit=credit,sha256=h,
   packed='검사 전' if pack is None else 'yes' if f in pack else '미확인'))
if pack is not None:
 for f in sorted(pack-{r['path'] for r in inventory}):
  if Path(f).suffix.lower() in ('.png','.jpg','.jpeg','.tga','.psd','.wav','.mp3','.ogg','.ttf','.otf','.mp4','.webm','.fbx'):
   p=Path(f)
   kind,rights,source='additional','추가 확인',''
   if f.startswith('Packages/com.unity.render-pipelines.core/Runtime/Debugging/Prefabs/'):
    pkg=p.parts[1]
    v=read('Packages/packages-lock.json')['dependencies'][pkg]['version']
    d,=[x for x in Path('Library/PackageCache').glob(pkg+'@*') if read(x/'package.json')['version']==v]
    p=d.joinpath(*p.parts[2:])
    kind,rights,source='unity-ui','Unity Companion License',pkg+' '+v+' / LICENSE.md'
    if p.name=='PerfectDOSVGA437.ttf':
     rights,source='폰트 권리 원문 보존 권장',pkg+' '+v+' / Zeh Fernando · https://bitfonts.com/fonts/perfect-dos-vga-437'
   inventory.append(dict(path=f,kind=kind,rights=rights,source=source,reference='',credit='',sha256=digest(p) if p.is_file() else '',packed='yes'))
save('AssetRights.csv',inventory)
save('Pending.csv',[r for r in inventory if r['kind'] in ('additional','music') or '권리' in r['rights'] or r['packed']=='미확인' or 'PD-Art' in r['rights'] or '증빙' in r['rights']])
print(Counter(r['kind'] for r in inventory),Counter(r['packed'] for r in inventory))
print(Counter(r['rights'] for r in inventory))
