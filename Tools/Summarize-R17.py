"""Compare groups of cold launches and summarize the unthrottled-by-test Output trial."""
from pathlib import Path
import csv
import json
import math
import statistics
import sys

root = Path("Reports/ReleaseDenseTrips")
dest = Path("Reports/R17")
dest.mkdir(parents=True, exist_ok=True)

def load(folder):
    data = json.loads((folder/"measurements.json").read_text(encoding="utf-8-sig"))
    if not data["complete"] or data.get("errors") or data["development"]:
        raise ValueError(f"Not a completed release measurement: {folder}")
    return data["visits"]

def save(name, rows):
    with (dest/name).open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)

def pct(values, fraction):
    return sorted(values)[math.ceil(len(values)*fraction)-1]

def read(file):
    with file.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))

if len(sys.argv)!=8:
    sys.exit("Expected three baseline folder names, three revised folder names, one Output folder name")
launches = []
for i, name in enumerate(sys.argv[1:7]):
    visit, = load(root/name)
    assert visit["stage"] == 2
    launches.append(dict(run=name, version="before" if i<3 else "after",
                         **{k:round(visit[k],2) for k in ("readyMs","entryMaxMs","playingMaxMs")}))
save("Launch.csv",launches)
for group in (launches[:3],launches[3:]):
    print(group[0]["version"], {k:statistics.median(x[k] for x in group) for k in ("readyMs","entryMaxMs","playingMaxMs")})

trial=root/sys.argv[7]
rows=[]
for v in load(trial):
    n=v["sequence"]
    samples=read(trial/f"output-{n}.csv")
    gaps=read(trial/f"timing-{n}.csv")
    cpu=[float(s["cpuMs"]) for s in samples]
    gpu=[float(s["gpuMs"]) for s in samples if float(s["gpuMs"])>0]
    long=[s for s in samples if float(s["cpuMs"])>33.4]
    row=dict(visit=n,stage=v["stage"],enemies=round(v["denseMean"],1),seconds=round(v["denseSeconds"],2),
             frames=v["sampledFrames"],samples=len(samples),gpuValid=len(gpu),
             cpuP99=pct(cpu,.99),gpuP99=pct(gpu,.99) if gpu else None,
             cpuMax=max(cpu),gpuMax=max(gpu,default=None),cpuOver33=len(long),
             waitDominant=sum(float(s["presentWaitMs"])>.5*float(s["cpuMs"]) for s in long),
             cpuOver50=sum(x>50 for x in cpu),gapOver50=sum(float(s["gapMs"])>50 for s in gaps))
    rows.append(row)
    print(row)
assert [r["stage"] for r in rows]==[2,21,2,21]
save("Output.csv",rows)
