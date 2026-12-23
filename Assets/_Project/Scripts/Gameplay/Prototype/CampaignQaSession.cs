#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Joseon.Core.Flow;
using Joseon.Gameplay.Persistence;
#if UNITY_EDITOR
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Pickups;
#endif
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace Joseon.Gameplay.Prototype
{
    // Opt-in Windows player QA. One isolated directory per experiment; the second
    // process can only compare the persisted profile with the first process's copy.
    public sealed class CampaignQaSession : MonoBehaviour
    {
        private static readonly string[] Args = Environment.GetCommandLineArgs();
        public static readonly bool Active = Array.IndexOf(Args, "--campaign-qa") >= 0;
        private static readonly bool Sweep = Array.IndexOf(Args, "--stage-sweep") >= 0;
        private static readonly bool Reload = Array.IndexOf(Args, "--verify-relaunch") >= 0;
        private static readonly bool Engage = Application.isEditor && Array.IndexOf(Args, "--engage-enemies") >= 0;
        private static string DirectoryPath => EntryRoundTripProbe.Requested ? EntryRoundTripProbe.DirectoryPath :
            Path.Combine(Path.GetFullPath("."), "Reports", "CampaignQA_20261122", Engage ? "engaged" : Sweep ? "sweep" : "soak");
        public static string SavePath => Path.Combine(DirectoryPath, "profile.json");
        public static Vector2 Movement { get; private set; }
        private static readonly int[] Rotation = { 2, 27, 21 };
        private const int Duration = 1800;
        private readonly List<float> frames = new List<float>(10000);
        private float start, nextWindow, windowStart, longestAnyFrame;
        private int errors;
        private bool finished;
        private CombatPrototypeController combat;

        [Serializable] private sealed class Sample
        {
            public float wall, span, p50, p95, p99, max, maxIncludingMenus;
            public int frames, over33, over50, over100, stage;
            public long allocated, reserved, mono;
        }
        [Serializable] private sealed class Checkpoint
        { public int target, level, enemies, kills; public float stageSeconds; }
        [Serializable] private sealed class Run
        {
            public int stage, sequence, runsBefore, runsAfter, currencyBefore, currencyAfter, reward, volume;
            public bool forcedExit, duplicateSaveStable;
            public float wallStart, wallEnd, bossEngagedAt = -1, bossFightSeconds = -1;
            public List<Checkpoint> checkpoints = new List<Checkpoint>();
            public PrototypeRunMetricsData metrics;
        }
        [Serializable] private sealed class Summary
        { public float wallSeconds; public int runs, errors, currency, volume; public string status, details; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            if (!Active) return;
            var host = new GameObject("Campaign QA");
            DontDestroyOnLoad(host);
            if (EntryRoundTripProbe.Requested) { host.AddComponent<EntryRoundTripProbe>(); return; }
            host.AddComponent<CampaignQaSession>();
        }
        private void Log(string message, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                errors++;
                if (errors <= 12) File.AppendAllText(Path.Combine(DirectoryPath,"errors.log"),message+"\n"+trace+"\n");
            }
        }
        private IEnumerator Start()
        {
            Directory.CreateDirectory(DirectoryPath);
            Application.runInBackground = true;
            Application.logMessageReceived += Log;
            start = Time.realtimeSinceStartup;
            var service = ProfileSaveService.CreateDefault();
            var snapshot = Path.Combine(DirectoryPath, "expected-profile.json");
            if (Reload)
            {
                var restored = service.Load();
                var ok = File.Exists(snapshot) && File.Exists(SavePath) &&
                    File.ReadAllText(snapshot) == File.ReadAllText(SavePath) &&
                    JsonUtility.ToJson(restored) == JsonUtility.ToJson(JsonUtility.FromJson<ProfileSaveData>(File.ReadAllText(snapshot))) &&
                    restored.TotalRuns > 0;
                End("relaunch", ok, restored, "disk and deserialized profile");
                yield break;
            }
            if (File.Exists(SavePath)) { End("refused", false, service.Load(), "QA profile already exists"); yield break; }
            var profile = service.Load();
            for (var i=2;i<31;i++) profile.RecordStageClear(i);
            profile.SetFullScreen(false);
            profile.SetResolutionIndex(1);
            profile.SetMasterVolumeStep(5);
            service.Save(profile);
            Screen.SetResolution(1280,720,false);
            windowStart = Time.realtimeSinceStartup;
            nextWindow = windowStart + 60;
            var seq = 0;
            while (Engage ? seq < Rotation.Length : Sweep ? seq < 30 : Time.realtimeSinceStartup-start < Duration)
            {
                var stage = Sweep && !Engage ? seq+2 : Rotation[seq%Rotation.Length];
                profile = service.Load();
                profile.SelectStage(stage);
                service.Save(profile);
                var run = new Run { sequence=++seq, stage=stage, runsBefore=profile.TotalRuns,
                    currencyBefore=profile.TemporaryCurrency, wallStart=Time.realtimeSinceStartup-start };
                if (combat != null && seq%2 == 0) combat.RestartRun();
                else
                {
                    if (combat != null)
                    {
                        combat.ReturnToFrontend();
                        yield return null;
                        while (PrototypeSceneTransition.IsBusy) yield return null;
                        if (SceneManager.GetActiveScene().name != "Frontend_Prototype") { Fail("frontend transition"); yield break; }
                    }
                    if (!PrototypeSceneTransition.TryLoad("Sandbox_Combat")) { Fail("combat transition"); yield break; }
                }
                yield return null;
                while (PrototypeSceneTransition.IsBusy) yield return null;
                combat=FindFirstObjectByType<CombatPrototypeController>();
                if (combat == null || combat.PlayerHealth == null || combat.SelectedStageIndex != stage)
                { Fail("wrong stage after transition "+stage); yield break; }
                combat.DismissStageIntro();
                UnityEngine.Random.InitState(61122+stage);
                combat.SetPaused(true);
                var volume = profile.MasterVolumeStep == 5 ? 6 : 5;
                combat.ChangeMasterVolume(volume-profile.MasterVolumeStep);
                combat.SetPaused(false);
                if (service.Load().MasterVolumeStep != volume) { Fail("pause setting save"); yield break; }
                var playClock = 0f;
                var nextMark = 180;
#if UNITY_EDITOR
                var rethinkAt = 0f;
#endif
                while (!combat.HasRunResult)
                {
                    if (combat.HasPendingRevive) combat.DeclineRevive();
                    else if (combat.PlayerProgression.HasSelectableChoices)
                    {
                        var choices = combat.PlayerProgression.Choices;
                        var best = 0;
                        float score = -1;
                        for (var i=0;i<choices.Length;i++)
                        {
                            var c=choices[i];
                            var rank=c.IsEvolution?100:c.Definition.Id.Value==combat.StartingWeaponId?80:
                                c.Definition.Id.Value=="passive.attack_power"?75:c.CurrentLevel+1;
                            if (rank>score) { score=rank; best=i; }
                        }
                        combat.PlayerProgression.Choose(best);
                    }
                    if (combat.CurrentFlowState == GameFlowState.Playing)
                    {
                        if (Sweep) Time.timeScale=Engage ? 5 : 12;
                        playClock+=Time.deltaTime;
#if UNITY_EDITOR
                        if (Engage)
                        {
                            if (playClock >= rethinkAt) { Movement=EngagementMove(playClock); rethinkAt=playClock+.12f; }
                        }
                        else
#endif
                            Movement = new Vector2(Mathf.Cos(playClock*.37f),Mathf.Sin(playClock*.37f));
                        if (combat.HasMainBossSpawned && run.bossEngagedAt<0) run.bossEngagedAt=playClock;
                        if (combat.StageElapsedSeconds>=nextMark && nextMark<=540)
                        {
                            run.checkpoints.Add(new Checkpoint { target=nextMark, stageSeconds=combat.StageElapsedSeconds,
                                level=combat.PlayerProgression.Level,enemies=combat.EnemyCount,kills=combat.Kills });
                            nextMark+=180;
                        }
                    }
                    if (!combat.HasRunResult && ((!Sweep && Time.realtimeSinceStartup-start>=Duration) || playClock>=750))
                    { run.forcedExit=true; combat.PrepareForQuit(); }
                    yield return null;
                }
                Time.timeScale=1;
                if (combat.Result.IsClear && run.bossEngagedAt>=0) run.bossFightSeconds=playClock-run.bossEngagedAt;
                run.metrics=combat.GetComponent<PrototypeRunTelemetry>().CreateSnapshot();
                profile=service.Load();
                run.runsAfter=profile.TotalRuns; run.currencyAfter=profile.TemporaryCurrency;
                run.reward=combat.RunCurrencyReward; run.volume=profile.MasterVolumeStep;
                var bytes=File.ReadAllText(SavePath);
                run.duplicateSaveStable=combat.TrySaveRunResult() && File.ReadAllText(SavePath)==bytes;
                run.wallEnd=Time.realtimeSinceStartup-start;
                File.WriteAllText(Path.Combine(DirectoryPath,"run-"+seq.ToString("000")+".json"),JsonUtility.ToJson(run,true));
                if (!run.duplicateSaveStable || run.runsAfter!=run.runsBefore+1 ||
                    run.currencyAfter-run.currencyBefore!=run.reward || run.volume!=volume)
                { Fail("result or reward mismatch at run "+seq); yield break; }
            }
            SaveWindow();
            File.Copy(SavePath,snapshot);
            End("complete",errors==0,service.Load(),"Campaign QA");
        }
        private void LateUpdate()
        {
            if (Reload || finished || nextWindow==0) return;
            var dt=Time.unscaledDeltaTime*1000;
            longestAnyFrame=Mathf.Max(longestAnyFrame,dt);
            if (combat != null && combat.CurrentFlowState==GameFlowState.Playing && !PrototypeSceneTransition.IsBusy)
                frames.Add(dt);
            if (Time.realtimeSinceStartup>=nextWindow) SaveWindow();
        }
        private void SaveWindow()
        {
            var now=Time.realtimeSinceStartup;
            frames.Sort();
            float P(float q) => frames.Count==0?0:frames[Mathf.CeilToInt(q*frames.Count)-1];
            var s=new Sample { wall=now-start,span=now-windowStart,frames=frames.Count,stage=combat==null?-1:combat.SelectedStageIndex,
                p50=P(.5f),p95=P(.95f),p99=P(.99f),max=P(1),maxIncludingMenus=longestAnyFrame,
                allocated=Profiler.GetTotalAllocatedMemoryLong(),reserved=Profiler.GetTotalReservedMemoryLong(),mono=Profiler.GetMonoUsedSizeLong() };
            foreach (var t in frames) { if (t>33.333) s.over33++; if (t>50) s.over50++; if (t>100) s.over100++; }
            File.AppendAllText(Path.Combine(DirectoryPath,"windows.jsonl"),JsonUtility.ToJson(s)+"\n");
            frames.Clear(); longestAnyFrame=0; windowStart=now; nextWindow=now+60;
        }
        private void Fail(string reason) => End("failed",false,ProfileSaveService.CreateDefault().Load(),reason);
        private void End(string file,bool ok,ProfileSaveData p,string details)
        {
            finished=true;
            File.WriteAllText(Path.Combine(DirectoryPath,file+".json"),JsonUtility.ToJson(new Summary {
                wallSeconds=Time.realtimeSinceStartup-start,runs=p.TotalRuns,currency=p.TemporaryCurrency,volume=p.MasterVolumeStep,
                errors=errors,status=ok?"pass":"fail",details=details },true));
            if (!Application.isEditor) Application.Quit(ok?0:2);
        }
#if UNITY_EDITOR
        private Vector2 EngagementMove(float clock)
        {
            var origin=(Vector2)combat.PlayerHealth.transform.position;
            var nearest=float.PositiveInfinity;
            EnemyActor target=null;
            foreach (var enemy in FindObjectsByType<EnemyActor>(FindObjectsSortMode.None))
            {
                if (!enemy.Health.IsAlive) continue;
                var squared=(enemy.Position-origin).sqrMagnitude;
                if (squared<nearest) { nearest=squared; target=enemy; }
            }
            var approach=target==null ? Vector2.right : (target.Position-origin).normalized;
            if (clock%9<2.5f)
            {
                var best=64f;
                foreach (var gem in FindObjectsByType<ExperienceGem>(FindObjectsSortMode.None))
                {
                    var delta=(Vector2)gem.transform.position-origin;
                    if (delta.sqrMagnitude>1 && delta.sqrMagnitude<best) { best=delta.sqrMagnitude; approach=delta.normalized; }
                }
                if (best<64) return Steer(origin,approach);
            }
            if (target==null) return Steer(origin,approach);
            var distance=Mathf.Sqrt(nearest);
            if (target.IsWindingUp && distance<(combat.IsNavalStage?4:1.6f))
                return Steer(origin,Vector2.Perpendicular(approach));
            var reach=combat.IsNavalStage?4.5f:1.12f;
            return distance>reach ? Steer(origin,approach) : approach*.06f;
        }
        private Vector2 Steer(Vector2 position,Vector2 towards)
        {
            var map=combat.World.Traversal;
            foreach (var angle in SteeringAngles)
            {
                var candidate=(Vector2)(Quaternion.Euler(0,0,angle)*towards);
                var actual=map.Move(position,candidate*.55f,.35f)-position;
                if (Vector2.Dot(actual,candidate)>.38f) return candidate;
            }
            return towards;
        }
        private static readonly float[] SteeringAngles={0,45,-45,90,-90,135,-135,180};
#endif
        private void OnDestroy() => Application.logMessageReceived-=Log;
    }
}
#endif
