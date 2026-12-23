from pathlib import Path
import csv,json,sys,itertools
root=Path('Reports/ReleaseDenseTrips')
out=Path('Reports/R14')
out.mkdir(exist_ok=True)
def save(name,header,rows):
 with (out/name).open('w',encoding='utf-8-sig',newline='') as f:
  w=csv.writer(f);w.writerow(header.split());w.writerows(rows)
def read(path):
 with path.open(encoding='utf-8-sig') as f:return list(csv.DictReader(f))
perf=[]
for d in sys.argv[1:]:
 folder=root/d
 run=json.loads((folder/'measurements.json').read_text(encoding='utf-8-sig'))
 assert run['complete'] and run['savedRuns']==2
 for v in run['visits']:
  trace=read(folder/f"timing-{v['sequence']}.csv")
  fps=(v['denseFrames']-v['limitedFrames']-1)/v['unrestrictedSeconds']
  peak=min(trace,key=lambda t:abs(float(t['gapMs'])-v['maxUnrestrictedMs']),default={})
  perf.append([d,v['stage'],round(v['denseMean'],1),round(fps,1),v['over33ms'],v['over50ms'],round(v['maxUnrestrictedMs'],1),peak.get('phase'),peak.get('cost'),peak.get('gapMs'),v['recoveredFrames']])
if perf:
 save('Performance.csv','run stage meanEnemies fps over33 over50 maxMs nearestTracePhase cost gap recovered',perf)
 for r in perf:print(*r)
if (out/'Waves.csv').exists():
 rows=read(out/'Waves.csv')
 print('wave count',len(rows),'actors',sum(int(r['types']) for r in rows))
 stages=[]
 for key,group in itertools.groupby(rows,key=lambda r:r['stage']):
  g=list(group)
  def rate(r):return float(r['hp'])/float(r['interval'])
  jumps=[(rate(b)/rate(a)-1,float(b['start'])) for a,b in zip(g,g[1:])]
  ratio,start=max(jumps)
  stages.append([key,len(g),round(rate(g[0]),2),round(rate(g[-1]),2),int(g[-1]['cap']),round(float(g[-1]['pressure'])),int(start),round(ratio*100,1),round(float(g[-1]['hp'])/float(g[-1]['xp']),2)])
 save('Stages.csv','stage waves firstHPperSec lastHPperSec lastCap lastPressure biggestJumpAtSec jumpPct lastHPperXP',stages)
 for r in stages:print(*r)
