"""Summarize non-accelerated diagnostic runs and the campaign formation audit."""
import csv, json, sys
from pathlib import Path
from collections import Counter
out = Path('Reports/R15')
out.mkdir(exist_ok=True)
def read(path):
    with path.open(encoding='utf-8-sig') as f:
        return list(csv.DictReader(f))
def write(name, fields, rows):
    with (out / name).open('w', newline='', encoding='utf-8-sig') as f:
        w = csv.writer(f)
        w.writerow(fields.split())
        w.writerows(rows)
if len(sys.argv)>1:
    folder = Path(sys.argv[1])
    prefix = sys.argv[2] if len(sys.argv)>2 else ''
    data = json.loads((folder/'measurements.json').read_text(encoding='utf-8-sig'))
    print('saved',data['savedRuns'],'complete',data['complete'],'errors',data['errors'])
    results,slow = [],[]
    for v in data['visits']:
        n = v['sequence']
        frames = read(folder/f'timing-{n}.csv')
        gaps = [f for f in frames if float(f['gapMs'])>50]
        slow.extend(gaps)
        longest = max(gaps,key=lambda f:float(f['gapMs']),default={})
        results.append([n, v['stage'],v['eventMask'],v['eventSpawns'],v['naturalKills'],round(v['denseMean'],1),
            round(v['sampledFrames']/(v['naturalWallSeconds']-6),2),len(gaps),
            sum(float(f['gapMs'])>100 for f in gaps),longest.get('gapMs',0),longest.get('phase','-'),
            round(v['latePrivateMiB'],2),round(v['menuPrivateMiB'],2),round(v['menuUnityMiB'],2),
            v['menuObjects'],v['menuTextures'],v['menuMeshes'],v['menuMaterials']])
    write(prefix+'Long.csv','visit stage mask spawns kills lateCount approxFPS over50 over100 maxMs phase privateMiB menuPrivateMiB menuUnityMiB objects textures meshes materials',results)
    for r in results:print(*r)
    for threshold in [50,100]:
        subset=[f for f in slow if float(f['gapMs'])>threshold]
        print(threshold,len(subset),Counter(f['phase'] for f in subset).most_common(6),
              'gc',sum(int(f['gc'])>0 for f in subset),'choice>10ms',sum(float(f['choiceMs'])>10 for f in subset))
    if slow:
        write(prefix+'Slow.csv',' '.join(slow[0]),[list(f.values()) for f in slow])
if (out/'Events.csv').exists():
    events = read(out/'Events.csv')
    waves = read(out/'Waves.csv')
    assert len(events)==90 and len(waves)==300
    rows=[]
    for i in range(30):
        a,b,c=events[i*3:i*3+3]
        w9,w10=waves[i*10+8:i*10+10]
        assert a['stage']==b['stage']==c['stage']==w9['stage']==w10['stage']
        m,n=float(a['interval9']),float(a['interval10'])
        old9,old10=float(w9['interval']),float(w10['interval'])
        early=float(a['interval8'])
        old8=float(waves[i*10+7]['interval'])
        assert abs(60/early+60/m+60/n-60/old8-60/old9-60/old10)<.002
        rates=[float(r['hp'])/d for r,d in zip(waves[i*10+6:i*10+10],(float(waves[i*10+6]['interval']),early,m,n))]
        peak=max(100*(y/x-1) for x,y in zip(rates,rates[1:]))
        if i!=19: assert peak<46, (a['stage'],peak)
        hp=float(w10['hp'])/float(w9['hp'])
        rows.append([a['stage'],a['name'],*[f"{e['start']}s {e['bearing']} {e['formation']}" for e in [a,b,c]],
                    round(100*(hp*old9/old10-1),1),round(100*(hp*m/n-1),1),round(peak,1),round(60/early+60/m+60/n,1)])
    write('Campaign.csv','stage title first late final oldRisePct newRisePct peakRisePct lastThreeMinutes',rows)
    print('land changes',Counter(r[-2] for r in rows if r[0]!='4-5'))
