"""Read only a completed four-visit 1-1 diagnostic and its native mix captures."""
from pathlib import Path
import sys, csv, json, collections, math, wave, array

source = Path(sys.argv[1])
out = Path("Reports/R16")
out.mkdir(parents=True, exist_ok=True)

def read(path, delimiter=","):
    with path.open(encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f,delimiter=delimiter))

def save(name, rows):
    if not rows:
        return
    with (out/name).open("w",encoding="utf-8",newline="") as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]))
        w.writeheader()
        w.writerows(rows)

report=json.loads((source/"measurements.json").read_text(encoding="utf-8-sig"))
visits=report["visits"]
if len(visits)!=4 or report.get("errors") or any(v["stage"]!=2 for v in visits):
    raise ValueError("Incomplete or unexpected land run")
land=[]
delays=[]
groups=collections.Counter()
suspensions=[]
for v in visits:
    n=v["sequence"]
    trace=read(source/f"timing-{n}.csv")
    # Mirror EntryRoundTripProbe's five-second wall clock cutoff, retaining raw records.
    suspensions.extend(r for r in trace if float(r["gapMs"])>5000)
    trace=[r for r in trace if float(r["gapMs"])<=5000]
    gaps=[float(row["gapMs"]) for row in trace]
    row={k:round(v[k],3) for k in ("sequence","naturalWallSeconds","sampledFrames","naturalKills","latePrivateMiB",
        "lateUnityMiB","battleMono","battleReserved","menuPrivateMiB","menuUnityMiB","menuReserved","menuMono",
        "menuHeap","menuObjects","menuMaterials","menuMeshes","menuTextures")}
    row["suspendedSeconds"]=round(v["suspendedSeconds"],3)
    for threshold in (33.4,50,100):
        row[f"over{threshold}"]=sum(g>threshold for g in gaps)
    row["worst"]=max(gaps,default=0)
    land.append(row)
    for r in trace:
        gap=float(r["gapMs"])
        if gap<50:
            continue
        tag=max(("presentMs","renderMs","scriptMs","lateMs","physicsMs"),key=lambda key:float(r[key]))
        if float(r[tag])<gap*.5:
            tag="mixed"
        groups[tag]+=1
        delays.append(dict(majority=tag,**r))
save("Land.csv",land)
save("Suspensions.csv",suspensions)
save("Delays.csv",sorted(delays,key=lambda r:-float(r["gapMs"])))
print(">=50ms",groups,"gc",sum(int(r["gc"])>0 for r in delays))
for phase in ("menu","postBossSpawn"):
    series=collections.defaultdict(lambda:[0]*4)
    for i,v in enumerate(visits):
        for r in read(source/f"assets-{v['sequence']}-{phase}.tsv","\t"):
            series[(r["type"],r["name"])][i]+=int(r["count"])
    diffs=[dict(kind=k[0],name=k[1],first=a,second=b,third=c,last=d)
           for k,(a,b,c,d) in series.items() if len({a,b,c,d})>1]
    save(phase+"Changes.csv",diffs)
    print(phase,len(diffs),"changed groups")

audio=[]
for path in sorted(out.glob("Boss-*.wav")):
    rows=read(path.with_suffix(".csv"))
    with wave.open(str(path),"rb") as wav:
        rate=wav.getframerate()
        channels=wav.getnchannels()
        pcm=array.array("h",wav.readframes(wav.getnframes()))
    for cue,lo,hi in (("mini",30,210),("main",210,330)):
        segment=rows[lo:hi]
        data=pcm[lo*rate*channels//60:hi*rate*channels//60]
        audio.append(dict(stage=path.stem,cue=cue,minGain=min(float(r["gain"]) for r in segment),
            final=segment[-1]["gain"],ringFrames=sum(r["ring"]=="True" for r in segment),
            peakDb=round(20*math.log10(max(map(abs,data))/32768),2),
            rmsDb=round(10*math.log10(sum(x*x for x in data)/len(data)/32768**2),2)))
save("Mix.csv",audio)
