"""Compare fixed roster runs launched with -TraceRoutes."""
from pathlib import Path
import csv,json,sys
base=Path(__file__).resolve().parents[1]/'Reports'
trial=base/'ReleaseDenseTrips'/sys.argv[1]
out=base/'R11'
def rows(name):
 with (trial/name).open(encoding='utf-8-sig') as f:
  return list(csv.DictReader(f))
def save(name,items):
 with (out/name).open('w',encoding='utf-8-sig',newline='') as f:
  writer=csv.DictWriter(f,fieldnames=list(items[0]))
  writer.writeheader()
  writer.writerows(items)
data=json.loads((trial/'measurements.json').read_text(encoding='utf-8-sig'))
assert data['complete'] and not data['development'] and not data['errors'] and data['savedRuns']==4
assert [v['stage'] for v in data['visits']]==[2,21,2,21]
results=[]
segments=[]
for i,v in enumerate(data['visits'],1):
 assert v['denseEnd']>=(119.99 if i%2 else 29.99)
 for key in ['equipment','roster']:
  assert v[key]==data['visits'][(i-1)%2][key]
 trace=rows(f'timing-{i}.csv')
 worst=max(trace,key=lambda x:float(x['gapMs']),default=None)
 results.append(dict(visit=i,stage=v['stage'],seconds=round(v['denseEnd'],2),kills=v['naturalKills'],
  over50=sum(float(t['gapMs'])>50 for t in trace),over100=sum(float(t['gapMs'])>100 for t in trace),
  maxGap=worst['gapMs'] if worst else '<=33.4',phase=worst['phase'] if worst else '',cost=worst['cost'] if worst else '',
  menuUnity=round(v['menuUnityMiB'],2),menuPrivate=round(v['menuPrivateMiB'],2)))
 if i%2:
  route=rows(f'route-{i}.csv')
  prev=dict.fromkeys(route[0],0)
  for end in range(20,121,20):
   r=max((s for s in route if float(s['seconds'])<end+.5),key=lambda s:float(s['seconds']))
   segments.append(dict(visit=i,until=r['seconds'],**{k:round(float(r[k])-float(prev[k]),2)
      for k in ['travel','swings','nearby','hits','kills']}))
   prev=r
save('Trace.csv',results)
save('Routes.csv',segments)
