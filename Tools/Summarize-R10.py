"""Use the diagnostics JSON, frame gap CSV and independently copied telemetry."""
from pathlib import Path
import json,csv,statistics,sys
base=Path(__file__).resolve().parents[1]/'Reports'
out=base/('R12' if '--r12' in sys.argv else 'R10')
trials=base/'ReleaseDenseTrips'
def read(path):
 return json.loads(path.read_text(encoding='utf-8-sig'))
def validate(folder,n):
 data=read(folder/'measurements.json')
 assert not data['development'] and data['complete'] and not data['errors'],data['errors']
 assert data['savedRuns']==data['expectedRuns']==n and len(data['visits'])==n
 assert [v['stage'] for v in data['visits']]==[2,21]*(n//2)
 return data['visits']
def export(name,rows):
 with (out/name).open('w',encoding='utf-8-sig',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def gaps(d,i):
 with (d/f'timing-{i}.csv').open(encoding='utf-8-sig') as f:return list(csv.DictReader(f))
def summarize(folder):
 visits=validate(folder,6)
 rows=[]
 for v in visits:
  n=v['sequence']
  t=read(out/f'Battle-{n}.json')
  assert t['selectedStageIndex']==v['stage'] and v['denseEnd']>=599.9 and t['elapsedSeconds']>=599.9
  assert v['roster']==visits[(n-1)%2]['roster'] and v['equipment']==visits[(n-1)%2]['equipment']
  trace=gaps(folder,n)
  # Match the probe's suspension cutoff. Retain any sub-5s recovery spike.
  active=[x for x in trace if float(x['gapMs'])<=5000]
  large=[x for x in active if float(x['gapMs'])>50]
  rows.append(dict(visit=n,stage=v['stage'],duration=round(v['denseEnd'],2),kills=t['kills'],frames=t['sampledFrames'],
    fps=round(t['averageFps'],2),p95ms=t['p95FrameMilliseconds'],unityMaxMs=round(t['longestFrameMilliseconds'],2),
    gapsOver50=len(large),gapsOver100=sum(float(x['gapMs'])>100 for x in large),
    suspendedSeconds=round(v['suspendedSeconds'],2),excludedGaps=len(trace)-len(active),
    longestGapMs=max((float(x['gapMs']) for x in active),default=0),
    latePrivate=round(v['latePrivateMiB'],2),menuPrivate=round(v['menuPrivateMiB'],2),
    lateUnity=round(v['lateUnityMiB'],2),menuUnity=round(v['menuUnityMiB'],2),menuObjects=v['menuObjects'],menuTextures=v['menuTextures'],
    menuMaterials=v['menuMaterials'],pools=v['pools'],equipment=v['equipment'],roster=v['roster']))
 export('Long.csv',rows)
 print('time',sum(r['duration'] for r in rows),'total frames',sum(r['frames'] for r in rows))
 for stage in [2,21]:
  print(stage)
  for field in ['kills','fps','p95ms','gapsOver50','gapsOver100','longestGapMs','latePrivate','menuPrivate','lateUnity','menuUnity','menuTextures','menuObjects','pools']:
   print(field,[r[field] for r in rows if r['stage']==stage])
rows=[]
benchmarks = ['20261215-133506-761','20261215-133807-527','20261215-144240-488','20261215-144334-081'] if '--r12' in sys.argv else ['20261215-112244-382','20261215-112621-753']
for label,run in zip(['before','after','repeat1','repeat2'],benchmarks):
 d=trials/run
 for v in validate(d,2):
  raw=gaps(d,v['sequence'])
  selection=[float(r['gapMs']) for r in raw if r['choice']=='True']
  worst=max(raw,key=lambda r:float(r['gapMs']),default={'phase':'','cost':''})
  rows.append(dict(build=label,trial=run,stage=v['stage'],fps=round((v['denseFrames']-v['limitedFrames']-1)/v['unrestrictedSeconds'],2),
    choices=len(selection),slowestSelectionMs=max(selection,default=None),maxMs=round(v['maxUnrestrictedMs'],2),
    over50ms=v['over50ms'],slowestPhaseOverall=worst['phase'],phaseMs=worst['cost']))
export('Burst.csv',rows)
if len(sys.argv)>1 and not sys.argv[1].startswith('-'):summarize(trials/sys.argv[1])
