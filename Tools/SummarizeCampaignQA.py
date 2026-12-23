"""Read current Unity assets and isolated Windows QA results; no third-party packages."""
import ast
import html
import json
import re
import struct
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / "Assets/_Project/Data"
REPORT = ROOT / "Reports/CampaignQA_20261122"
MARKS = (180, 360, 540)


def read(path):
    return path.read_text(encoding="utf-8-sig")


def load(path):
    return json.loads(read(path))


def save(name, obj):
    (REPORT / name).write_text(json.dumps(obj, indent=2, ensure_ascii=False), encoding="utf-8")


def field(text, key):
    return re.search(r"^\s*" + key + r": (.+)$", text, re.M)[1]


def number(text, key):
    return float(field(text, key))


def guid(text, key):
    return re.search(r"guid: ([a-z0-9]{32})", field(text, key))[1]


def levels(curve, experience):
    table = [x[0] for x in struct.iter_unpack("<i", bytes.fromhex(field(curve, "levelRequirements")))]
    growth = number(curve, "quadraticGrowth")
    level = 1
    while True:
        extra = level - len(table)
        cost = table[level - 1] if extra <= 0 else int(table[-1] + max(1, table[-1]-table[-2])*extra + growth*extra**2)
        if experience < cost:
            return level
        level += 1
        experience -= cost


def stage_settings():
    assets = {field(read(meta), "guid"): meta.with_suffix("") for meta in DATA.rglob("*.asset.meta")}
    catalog = read(ROOT / "Assets/_Project/Scripts/Gameplay/Stage/CampaignStageCatalog.cs")
    names = dict((int(i), name) for i, name in re.findall(r'S\((\d+), "([^"]+)"', catalog))
    old = {s["id"]: s for s in load(ROOT/"Reports/ZeroExternalBalance_20261023/After.json")["stages"]}
    records = []
    for index in range(2, 32):
        chapter, pos = divmod(index-2, 5)
        filename = f"Stage_Chapter{chapter+1:02}_{pos+1:02}.asset"
        stage = read(DATA / "Prototype" / filename)
        wave_file = assets[guid(stage, "wave")]
        wave = read(wave_file)
        base = read(assets[guid(stage, "infantry")])
        curve = read(assets[guid(stage, "experienceCurve")])
        segments = wave.split("  segments:\n", 1)[1].split("  miniBossEvent:", 1)[0].split("  - debugName:")[1:]
        events = {}
        for key in ("miniBossEvent", "secondMiniBossEvent", "mainBossEvent"):
            block = re.search(rf"^  {key}:\n((?:    [^\n]*\n?)+)", wave, re.M)
            enemy = read(assets[guid(block[1], "enemy")])
            events[key] = {"start": number(block[1], "triggerSeconds"), "hp": number(enemy, "maxHealth")}
        rows = []
        total_xp = 0
        for k, seg in enumerate(segments):
            begin = number(seg, "startSeconds")
            end = number(segments[k+1], "startSeconds") if k+1<len(segments) else number(wave, "durationSeconds")
            weighted = re.findall(r"enemy: \{[^}]*guid: ([0-9a-f]+)[^}]*\}\s*\n\s*weight: ([\d.]+)", seg)
            multiplier = number(seg, "experienceMultiplier")
            weights = sum(float(w) for _, w in weighted)
            per_enemy = sum(float(w)*max(1,round(number(read(assets[g]),"experienceValue")*multiplier)) for g,w in weighted)/weights
            interval = number(seg, "spawnInterval")
            total_xp += (end-begin)/interval*per_enemy
            rows.append({"begin": begin, "end": end, "interval": interval, "cap": int(number(seg,"maximumAliveEnemies")),
                         "baseEnemyHP": round(number(base,"maxHealth")*number(seg,"healthMultiplier"),4),
                         "supplyModelLevelAtEnd": levels(curve,total_xp*.75)})
        expected = old[field(stage, "id")]
        match = len(rows) == len(expected["cap"]) and all(
            row["cap"] == expected["cap"][i] and abs(row["baseEnemyHP"]-expected["infantryHealth"][i])<.01
            and abs(row["interval"]-expected["interval"][i])<.001 for i,row in enumerate(rows))
        match = match and abs(events["mainBossEvent"]["hp"]-expected["bossHealth"])<.01 and rows[-1]["supplyModelLevelAtEnd"]==expected["levelAt75PercentSupply"]
        records.append({"index": index, "stageId":field(stage,"id"), "label":f"{chapter+1}-{pos+1}",
                        "name":names[index],"wave":wave_file.relative_to(ROOT).as_posix(),"naval":field(stage,"navalStage")=="1",
                        "initialEnemies":int(number(wave,"initialEnemyCount")), "waves":rows, "bosses":events,
                        "matchesOctoberBaseline":match})
    return records


def weapon_labels():
    loc = ROOT / "Assets/_Project/Localization"
    keys = dict(re.findall(r"m_Id: (\d+)\n    m_Key: (.+)", read(loc/"Prototype UI Shared Data.asset")))
    result = {}
    for key, value in re.findall(r"m_Id: (\d+)\n    m_Localized: ([^\n]+)", read(loc/"Prototype UI_ko.asset")):
        name = keys.get(key,"")
        if name.startswith("weapon.") and name.endswith(".name"):
            if value.startswith('"') and value.endswith('"'):
                value = ast.literal_eval(value)
            result[name[:-5]] = value
    return result


def run_record(path, labels):
    run = load(path)
    m = run["metrics"]
    total = sum(w["totalDamage"] for w in m["weaponMetrics"])
    damage = sorted(({"id":w["sourceId"], "name":labels.get(w["sourceId"],w["sourceId"]),
                      "damage":w["totalDamage"], "share":100*w["totalDamage"]/total} for w in m["weaponMetrics"] if total),key=lambda w:-w["share"])
    evolution = next((u for u in m["upgradeTimeline"] if u["evolution"]),None)
    return {"stage":run["stage"],"stageId":m["stageId"], "mode":path.parent.name,"run":run["sequence"],
            "file":path.relative_to(REPORT).as_posix(), "result":"측정 종료" if run["forcedExit"] else ("클리어" if m["outcome"]=="Cleared" else "패배"),
            "level":m["level"],"elapsed":m["elapsedSeconds"],"kills":m["kills"],"peakEnemies":m["peakEnemies"],
            "checkpoints":run["checkpoints"], "firstEvolution":evolution,"bossEngaged":run["bossEngagedAt"]>=0,
            "bossFightSeconds":run["bossFightSeconds"] if run["bossFightSeconds"]>=0 else None,
            "damage":damage, "reward":run["reward"], "volume":run["volume"],"stable":run["duplicateSaveStable"]}


def stamp(seconds):
    return f"{int(seconds)//60}:{int(seconds)%60:02}"


def table(headings, body):
    return "<table><thead><tr>"+"".join("<th>"+h+"</th>" for h in headings)+"</tr></thead><tbody>"+"".join(
        "<tr>"+"".join("<td>"+str(v)+"</td>" for v in row)+"</tr>" for row in body)+"</tbody></table>"


def performance_report(stages, runs, template):
    windows_path=REPORT/"soak/windows.jsonl"
    if not windows_path.exists():
        return
    windows=[json.loads(line) for line in read(windows_path).splitlines()]
    os_path=REPORT/"os-soak.jsonl"
    os_rows=[json.loads(line) for line in read(os_path).splitlines()] if os_path.exists() else []
    frames=sum(w["frames"] for w in windows)
    full=[w for w in windows if w["span"]>=58 and w["frames"]]
    budgets={key:sum(w[key] for w in windows) for key in ("over33","over50","over100")}
    load_phases=[r for r in runs if r["mode"]=="soak"]
    evidence={}
    for mode in ("soak","sweep","engaged"):
        for result in ("complete","relaunch","failed"):
            path=REPORT/mode/(result+".json")
            if path.exists():
                evidence[mode+"/"+result]=load(path)
    tests={}
    for mode in ("EditMode","PlayMode","BossFinal"):
        path=REPORT/(mode+".xml")
        if path.exists():
            node=ET.parse(path).getroot()
            tests[mode]={key:node.get(key) for key in ("result","passed","failed","skipped","total")}
    summary={"wallSeconds":windows[-1]["wall"],"frames":frames,"overBudget":budgets,
             "fullMinuteP95RangeMs":[min(w["p95"] for w in full),max(w["p95"] for w in full)],
             "fullMinuteP99RangeMs":[min(w["p99"] for w in full),max(w["p99"] for w in full)],
             "worstPlayingSampleMs":max(w["max"] for w in windows),"worstIncludingTransitionsMs":max(w["maxIncludingMenus"] for w in windows),
             "memoryAllocatedBytes":{"first":windows[0]["allocated"],"peakSample":max(w["allocated"] for w in windows),"end":windows[-1]["allocated"]},
             "evidence":evidence,"tests":tests}
    integrity_path=REPORT/"profile-integrity.json"
    if integrity_path.exists():
        summary["userFiles"]=load(integrity_path)
    save("performance-and-save.json",summary)
    mib=1024**2
    sections=["<p>Windows 개발 빌드를 1배속으로 유지하고 전투·결과·재시작·메뉴 복귀를 자동으로 밟았다. 프레임 시간은 실제 경과 시간이고 전장 순회의 가속 프레임은 집계에서 제외했다. 게임 설정은 창모드, 해상도 설정 1600×900, 피해 숫자 적게, 목표 60 FPS다.</p>"]
    sections.append(table(["1배속 경과","전투 프레임","33.3 ms 초과","50 ms 초과","100 ms 초과","최장 전투 / 전체 프레임"],[[
        stamp(windows[-1]["wall"]),f"{frames:,}",*(f"{n:,} ({100*n/frames:.2f}%)" for n in budgets.values()),
        f'{summary["worstPlayingSampleMs"]:.0f} / {summary["worstIncludingTransitionsMs"]:.0f} ms']]))
    lo,hi=summary["fullMinuteP95RangeMs"]
    sections.append(f'<p>1분 구간별 P95는 {lo:.1f}~{hi:.1f}ms였다. 가장 느린 전투 표본은 {summary["worstPlayingSampleMs"]/1000:.2f}초이고, 전환 포함 최장 프레임은 {summary["worstIncludingTransitionsMs"]/1000:.2f}초였다. 첫 전투 진입을 Unity Profiler 타임라인에서 분리해 로딩과 전투 초기화 비용을 확인할 필요가 있다.</p>')
    memory=summary["memoryAllocatedBytes"]
    sections.append(f'<p>Unity 사용 메모리는 첫 1분 {memory["first"]/mib:.0f}MiB에서 마지막 {memory["end"]/mib:.0f}MiB로 바뀌었다. 해전의 리소스를 읽은 뒤 처음 전장에 재진입해도 할당량이 높은 상태로 유지됐다. 같은 전장 전환을 반복하며 캐시에 남는 에셋과 계속 증가하는 객체를 구분하는 것이 후속 검증 항목이다.</p>')
    sections.append("<h2>저장과 재실행</h2><p>정산 직후 다시 저장하여 파일 내용이 같은지 확인했고, 매 전투의 실제 재화 증분과 결과 보상, 전적 +1, 음량 변경값을 대조했다. 프로세스 재실행에서는 저장 원문과 역직렬화한 전체 프로필을 각각 비교한다. 누적 전적에는 측정 종료를 위해 결과를 정산한 전투도 포함된다.</p>")
    sections.append(table(["세션","판정","전적","재화","음량","오류"],[[name,v["status"],v["runs"],v["currency"],v["volume"],v["errors"]] for name,v in evidence.items()]))
    if tests:
        sections.append(table(["별도 Unity 검증","결과","통과","실패","건너뜀"],[[k,t["result"],t["passed"],t["failed"],t["skipped"]] for k,t in tests.items()]))
    if "userFiles" in summary:
        checked=summary["userFiles"]
        sections.append(f'<p>사용자 프로필 및 기존 전투 기록 {len(checked)}개 중 {sum(f["match"] and f["lastWriteUnchanged"] for f in checked)}개의 SHA-256과 수정 시각이 일치했다. <a href="profile-integrity.json">파일별 확인 결과</a> · <a href="player-identity.json">계측 빌드 식별값</a></p>')
    sections.append("<h2>시간대별 프레임과 메모리</h2><p>P95와 P99는 해당 구간 전투 프레임의 95%, 99%가 그 값 이내였다는 뜻이다. 전체 최댓값에는 장면 불러오기와 전환도 포함된다. 한 프레임의 시작·끝 사이에 전환이 끝나면 전투 집계에도 걸칠 수 있다. Unity 수치는 각 구간 끝의 스냅샷이다.</p>")
    detail=[]
    for w in windows:
        stage=next((s["label"] for s in stages if s["index"]==w["stage"]),"전환")
        detail.append([stamp(w["wall"]),stage,w["frames"],f'{w["p50"]:.1f} / {w["p95"]:.1f} / {w["p99"]:.1f}',
                       f'{w["max"]:.0f} / {w["maxIncludingMenus"]:.0f}', f'{w["allocated"]/mib:.1f} / {w["reserved"]/mib:.1f}',f'{w["mono"]/mib:.1f}'])
    sections.append(table(["경과","구간 끝 전장","전투 프레임","P50 / P95 / P99 (ms)","최장 전투 / 전체 (ms)","Unity 사용 / 예약 (MiB)","관리 힙 사용 (MiB)"],detail))
    if os_rows:
        sections.append("<h3>Windows 프로세스</h3><p>30초마다 운영체제가 보고한 값을 읽었다. 아래 최대값은 표본 중 최대이며, Unity 할당량과 프로세스 전용 메모리는 범위가 다르다.</p>")
        sections.append(table(["지표","첫 표본","최대","마지막"],[[name,*[f"{n/divisor:,.1f}" if divisor!=1 else n for n in (os_rows[0][key],max(x[key] for x in os_rows),os_rows[-1][key])]]
            for name,key,divisor in (("전용 메모리 (MiB)","privateBytes",mib),("작업 집합 (MiB)","workingSet",mib),("핸들","handles",1),("스레드","threads",1))]))
    sections.append("<h3>1배속 정산 내역</h3>")
    sections.append(table(["전장","정산","레벨","획득 재화","재저장 시 파일 동일"],[
        [stages[r["stage"]-2]["name"],r["result"],r["level"],r["reward"],"확인" if r["stable"] else "실패"] for r in load_phases]))
    sections.append('<p><a href="StageBalance.html">전장별 밸런스와 전투 원본</a> · <a href="soak/windows.jsonl">프레임 기록</a> · <a href="os-soak.jsonl">프로세스 기록</a></p>')
    (REPORT/"PerformanceAndSave.html").write_text(template.replace("전장별 밸런스 기록","장시간 성능과 저장 검증")+"".join(sections)+"</html>",encoding="utf-8")


def main():
    stages = stage_settings()
    labels=weapon_labels()
    runs=[run_record(p,labels) for mode in ("soak","sweep","engaged") for p in sorted((REPORT/mode).glob("run-*.json"))]
    for r in runs:
        assert stages[r["stage"]-2]["stageId"]==r["stageId"]
    boss_file=REPORT/"boss/stationary.json"
    stationary=load(boss_file)["bosses"] if boss_file.exists() else []
    save("balance.json",{"stages":stages,"runs":runs,"stationaryBossBenchmarks":stationary})
    sections = []
    settings = []
    for s in stages:
        waves = s["waves"]
        checkpoints = " / ".join(str(next(w["supplyModelLevelAtEnd"] for w in waves if w["end"]==m)) for m in MARKS)
        caps = " / ".join(str(next(w["cap"] for w in waves if w["begin"]==m)) for m in MARKS)
        settings.append([s["label"]+" "+s["name"],s["initialEnemies"],f'{waves[0]["baseEnemyHP"]:.1f} → {waves[-1]["baseEnemyHP"]:.1f}',
                         checkpoints,caps,int(s["bosses"]["mainBossEvent"]["hp"])])
    sections.append("<h2>정규 전장 30곳의 설정값</h2><p>레벨 모델은 매 구간 생성 가능 횟수에 적별 추첨 비율과 경험치를 곱한 뒤 그 공급량의 75%를 얻는다고 가정했다. 초기 배치·보스·패시브·생성 제한·길 찾기는 계산에서 제외했다. 동시 적 상한은 3·6·9분 경계 직후 웨이브 설정이다. 4-5의 체력은 기본 적선 기준이다.</p>"+table(
        ["전장","초기 배치","첫 → 마지막 기본 적 HP","3 / 6 / 9분 모델 레벨","3 / 6 / 9분 적 상한","최종 보스 HP"],settings))
    sections.append(f"<p>10월 기록과 처음부터 마지막까지 각 웨이브의 기본 적 체력·상한·생성 간격, 최종 보스 체력, 10분 공급 모델 레벨이 일치한 전장은 {sum(x['matchesOctoberBaseline'] for x in stages)}/30곳이다.</p>")
    if stationary:
        by_id={s["stageId"]:s for s in stages}
        sections.append("<h2>고정 표적 보스 처치 시간</h2><p>전장마다 새 프로필에서 최종 보스를 직접 소환해 움직임을 정지시켰다. 육상에서는 정면 1유닛 거리에서 환도 Lv5와 공격력 Lv3, 해상에서는 3.5유닛 거리에서 시작 주포 Lv5와 해상 피해 패시브 Lv3 및 나머지 시작 무장 Lv1로 공격했다. 실제 무기 판정과 보스 체력으로 측정한 게임 시간이며 회피·추격·성장 시간은 제외했다. 한도는 180초다.</p>"+
            table(["전장","보스 HP","명중","고정 표적 처치 시간"],[[by_id[r["stage"]]["label"]+" "+by_id[r["stage"]]["name"],int(r["health"]),r["hits"],f'{r["seconds"]:.1f}초' if r["killed"] else "180초 내 미처치"] for r in stationary]))
    sections.append("<h2>실제 전투 기록</h2><p>1배속 장시간 세션과 최대 12배속 전장 순회에서는 검병 또는 해전 고정 함선이 원형으로 이동했다. 별도 Unity 에디터 표본은 최대 5배속으로 적에게 접근해 공격하고, 공격 예고에 반응하며 주기적으로 가까운 경험치를 회수한다. 모두 진화, 시작 무기, 공격력 순으로 카드를 선택한다. 유료 부활은 거절했다. 누적 도감은 세션별로 유지되며 전장 해금은 미리 준비했다. 배속에서는 프레임당 판정 빈도가 달라질 수 있다. 계측은 게임 시간 750초 또는 1배속 세션의 전체 시간 한도에서 종료했다.</p>")
    for mode,title in (("soak","1배속 연속 플레이"),("engaged","접근·교전 조작 비교"),("sweep","전장별 가속 플레이")):
        entries=[]
        for r in [r for r in runs if r["mode"]==mode]:
            stage=stages[r["stage"]-2]
            marks={c["target"]:f'Lv{c["level"]} · {c["enemies"]}명' for c in r["checkpoints"]}
            ev=r["firstEvolution"]
            damage="<br>".join(f'{html.escape(w["name"])} {w["share"]:.1f}%' for w in r["damage"]) or "명중 없음"
            boss=stamp(r["bossFightSeconds"]) if r["bossFightSeconds"] is not None else ("교전 후 미처치" if r["bossEngaged"] else "미도달")
            entries.append([f'<a href="{r["file"]}">{stage["label"]} {stage["name"]}</a>',f'{r["result"]} {stamp(r["elapsed"])}<br>Lv{r["level"]} · {r["kills"]}처치',
                            *(marks.get(m,"미도달") for m in MARKS),r["peakEnemies"],
                            stamp(ev["stageSeconds"]) if ev else "미발생",boss,damage])
        sections.append("<h3>"+title+"</h3>"+table(["전장 / 원본","결과 · 전투 시계","3분 Lv · 적","6분 Lv · 적","9분 Lv · 적","최대 적","첫 진화","보스 처치 소요","유효 피해 비중"],entries))
    sections.append("<p>보스 처치 소요는 보스 등장부터 처치까지의 게임 시간이다. 전투 시계는 10분에서 멈춘다. 튜토리얼은 명나라 추격병 2분 생존 뒤 고려군 100명 처치, 자유 전투와 Lv30 시험장은 별도 규칙이어서 정규 전장 집계에서 제외했다.</p>")
    coverage=[]
    for mode, title in (("soak","Windows 1배속 회피"),("sweep","Windows 가속 회피"),("engaged","에디터 가속 교전")):
        group=[r for r in runs if r["mode"]==mode]
        reach=[sum(any(c["target"]==m for c in r["checkpoints"]) for r in group) for m in MARKS]
        coverage.append([title,len(group)," / ".join(map(str,reach)),sum(r["firstEvolution"] is not None for r in group),
                         sum(r["bossEngaged"] for r in group),sum(r["bossFightSeconds"] is not None for r in group)])
    overview="<h2>관측 범위</h2>"+table(["조건","전투 수","3 / 6 / 9분에 도달한 전투","진화 선택","최종 보스 교전","최종 보스 처치"],coverage)
    sweeps=[r for r in runs if r["mode"]=="sweep"]
    early=sorted((r for r in sweeps if r["result"]=="패배"),key=lambda r:r["elapsed"])[:3]
    if early:
        overview+="<p>원형 주행에서 가장 먼저 패배한 전장은 "+", ".join(stages[r["stage"]-2]["label"]+" "+stages[r["stage"]-2]["name"]+" ("+stamp(r["elapsed"])+")" for r in early)+"였다. 엄폐·방향 전환을 쓰는 손 조작에서도 같은 구간이 어려운지 우선 비교할 수 있다.</p>"
    comparison=[]
    for r in runs:
        if r["mode"]!="engaged": continue
        other=next((x for x in runs if x["mode"]=="soak" and x["stage"]==r["stage"]),None)
        if other:
            def describe(x):
                return f'{x["result"]} {stamp(x["elapsed"])} · Lv{x["level"]} · {x["kills"]}처치'
            comparison.append([stages[r["stage"]-2]["name"],describe(other),describe(r)])
    if comparison:
        overview+="<h3>입력 방식에 따른 차이</h3>"+table(["전장","원형 회피 (1배속)","접근·교전 (가속)"],comparison)
        overview+="<p>입력 정책과 실행 환경이 함께 달라진 탐색용 표본이다. 사람의 승률을 추정하거나 두 조건의 차이를 무기 성능에만 돌릴 수 없다.</p>"
    sections.insert(0,overview)
    page = '''<!doctype html><html lang="ko"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>전장별 밸런스 기록</title><style>body{font:16px/1.55 "Malgun Gothic",sans-serif;margin:32px auto;padding:0 20px;max-width:1400px;color:#182b26}h1,h2{color:#164838}h2{margin-top:2em}table{border-collapse:collapse;width:100%;font-size:14px}th,td{padding:7px 8px;text-align:left;border-bottom:1px solid #cdd9d3}th{background:#e3eee7}tbody tr:nth-child(even){background:#f6f9f7}a{color:#145c50}p{max-width:95ch}</style>
<h1>전장별 밸런스 기록</h1>'''
    (REPORT/"StageBalance.html").write_text(page+"".join(sections)+"</html>",encoding="utf-8")
    performance_report(stages,runs,page)
    print(f"{len(stages)} stages, {len(runs)} observed runs")


if __name__ == "__main__":
    main()
