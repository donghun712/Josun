"""Compare --choice-review and normal Output diagnostics. Pass two choice folders and one Output folder."""
from pathlib import Path
from statistics import median
import csv, json, sys

root = Path("Reports/ReleaseDenseTrips")
dest = Path("Reports/R18")
dest.mkdir(exist_ok=True, parents=True)

def data(file):
    return json.loads(file.read_text(encoding="utf-8-sig"))

def read(path):
    with path.open(encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))

def report(name, rows):
    with (dest/name).open("w", encoding="utf-8", newline="") as f:
        writer=csv.DictWriter(f, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)
    for row in rows:
        print(row)

def verify(folder):
    r=data(folder/"measurements.json")
    assert r["complete"] and not r["errors"] and not r["development"]
    assert r["expectedRuns"] == r["savedRuns"] == 4
    assert [v["stage"] for v in r["visits"]]==[2,21,2,21]
    return r["visits"]

def collect(folder):
    verify(folder)
    rows = [r for n in range(1,5) for r in read(folder/f"choices-{n}.csv")]
    progress = data(folder/"profile.json")["weaponCollectionProgress"]
    counts = {p["weaponId"]:len(set(p["runIds"])) for p in progress}
    assert all(counts[p["weaponId"]]==len(p["runIds"]) for p in progress)
    assert not (folder/"profile.json.tmp").exists()
    assert (folder/"profile.json.bak").exists()
    return rows, counts

def stats(label,rows):
    times=[float(r["totalMs"]) for r in rows]
    spans=[float(r["nextFrameMs"]) for r in rows if r["nextFrameMs"]]
    return dict(group=label,count=len(times),median=round(median(times),3),maximum=max(times),
                over16=sum(t>16.667 for t in times),nextMax=max(spans),nextOver33=sum(t>33.4 for t in spans))

before,after=[collect(root/f) for f in sys.argv[1:3]]
summary=[]
for version,(rows,counts) in zip(("before","after"),(before,after)):
    print(version, counts)
    summary.extend([stats(version,rows),stats(version+" collection",[r for r in rows if float(r["saveMs"])>0])])
report("Summary.csv",summary)
matched=[]
for a,b in zip(before[0],after[0]):
    if any(a[k]!=b[k] for k in ("visit","stage","item","level","evolution")):
        break
    matched.append(dict(step=len(matched)+1,item=a["item"],level=a["level"],
                        before=a["totalMs"],after=b["totalMs"],
                        beforeSave=a["saveMs"],afterSave=b["saveMs"],
                        beforeNext=a["nextFrameMs"],afterNext=b["nextFrameMs"]))
if matched:
    report("Matched.csv",matched)
changes=[]
for key in sorted(set(before[1]) | set(after[1])):
    row=dict(item=key)
    for label,(rows,counts) in zip(("before","after"),(before,after)):
        matches=[r for r in rows if r["item"]==key and float(r["saveMs"])>0]
        assert len({r["visit"] for r in matches})==counts.get(key,0), (key,label,counts)
        row[label+"Count"]=counts.get(key,0)
        row[label+"Max"]=max((float(r["totalMs"]) for r in matches),default=None)
        row[label+"SaveMax"]=max((float(r["saveMs"]) for r in matches),default=None)
    changes.append(row)
report("Weapons.csv",changes)
if len(sys.argv)==4:
    folder=root/sys.argv[3]
    tests=[]
    for v in verify(folder):
        n=v["sequence"]
        output=read(folder/f"output-{n}.csv")
        choices=[float(r["choiceMs"]) for r in read(folder/f"timing-{n}.csv") if r["choice"]=="True"]
        assert v["denseMean"] >= v["denseCap"]*.8
        slow=[r for r in output if float(r["cpuMs"])>50]
        tests.append(dict(visit=n,stage=v["stage"],count=len(output),enemies=round(v["denseMean"],1),
                          choiceCount=len(choices),choiceMax=max(choices,default=None),cpuOver50=len(slow),
                          waits=sum(float(r["presentWaitMs"])>float(r["cpuMs"])*.5 for r in slow)))
    report("Dense.csv",tests)
