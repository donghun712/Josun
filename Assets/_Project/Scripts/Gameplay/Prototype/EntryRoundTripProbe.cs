using System;
using System.Diagnostics;
#if DEVELOPMENT_BUILD || UNITY_EDITOR || JOSEON_RELEASE_DIAGNOSTICS
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Persistence;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
#endif

namespace Joseon.Gameplay.Prototype
{
    internal static class EntryTiming
    {
        internal static Action<string> Sink;
        [Conditional("DEVELOPMENT_BUILD"), Conditional("UNITY_EDITOR"), Conditional("JOSEON_RELEASE_DIAGNOSTICS")]
        internal static void Mark(string name) => Sink?.Invoke(name);
#if JOSEON_RELEASE_DIAGNOSTICS
        internal static Action<string> GuiPhase;
        internal static double SaveStarted,SaveMs,ApplyEnd,EventsEnd;
#endif
    }
#if DEVELOPMENT_BUILD || UNITY_EDITOR || JOSEON_RELEASE_DIAGNOSTICS
    internal sealed partial class EntryRoundTripProbe : MonoBehaviour
    {
        public static readonly bool Requested = Array.IndexOf(Environment.GetCommandLineArgs(),"--entry-roundtrips") >= 0;
        public static readonly bool DenseRelease = Requested && Array.IndexOf(Environment.GetCommandLineArgs(),"--dense-release") >= 0;
        public static readonly bool Natural = DenseRelease && Array.IndexOf(Environment.GetCommandLineArgs(), "--natural-roundtrips") >= 0;
        public static readonly bool FixedRoster = DenseRelease && Array.IndexOf(Environment.GetCommandLineArgs(), "--fixed-roster") >= 0;
        internal static readonly bool FieldTrial = DenseRelease && Array.IndexOf(Environment.GetCommandLineArgs(), "--field-trial") >= 0;
        internal static Vector2 NaturalMovement { get; private set; }
        static readonly bool Explore = FixedRoster && Array.IndexOf(Environment.GetCommandLineArgs(),"--trace-routes")>=0;
        static readonly bool LandOnly = Natural && FixedRoster && Array.IndexOf(Environment.GetCommandLineArgs(),"--land-only")>=0;
        static readonly bool OutputTrial = DenseRelease && Array.IndexOf(Environment.GetCommandLineArgs(),"--profile-output")>=0;
        static readonly bool ChoiceReview = OutputTrial && Array.IndexOf(Environment.GetCommandLineArgs(),"--choice-review")>=0;
        public static readonly string DirectoryPath = Path.Combine(Path.GetFullPath("."),"Reports", DenseRelease ? "ReleaseDenseTrips" : "EntryRoundTrips",
            DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
        [Serializable] private sealed class Mark { public string name; public int frame; public double ms; }
        [Serializable] private sealed class Visit
        {
            public int stage,sequence,frames,meshes,sprites,textures,materials,objects;
            public double readyMs,entryMaxMs,playingMaxMs,allocatedMiB,reservedMiB,monoMiB,privateMiB;
            public int denseCap, denseMin, denseMax, denseFrames, denseWave, menuMeshes, menuMaterials, menuTextures, menuObjects;
            public double menuPrivateMiB, denseSeconds, denseStart, denseEnd, denseMean;
            public double naturalWallSeconds, suspendedSeconds, latePrivateMiB, lateUnityMiB, menuUnityMiB;
            public int naturalKills;
            public int eventMask, eventSpawns, sampledFrames;
            public int limitedFrames, reducedFrames, recoveredFrames, over33ms, over50ms;
            public double unrestrictedSeconds, maxUnrestrictedMs;
            public string equipment, roster, pools;
            public double battleReserved, battleMono, battleHeap, menuReserved, menuMono, menuHeap;
            public List<Mark> marks = new List<Mark>();
        }
        [Serializable] private sealed class Report
        {
            public List<Visit> visits=new List<Visit>();
            public List<string> errors=new List<string>();
            public int expectedRuns,savedRuns,width,height;
            public bool complete;
            public bool development;
            public bool natural;
            public bool fixedRoster;
            public string graphics;
        }
        private const double MiB=1048576d;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct MemoryCounters
        {
            public uint length, faults;
            public UIntPtr peakWorking, working, peakPaged, paged, peakNonPaged, nonPaged, pagefile, peakPagefile, privateBytes;
        }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();
        [System.Runtime.InteropServices.DllImport("psapi.dll")]
        private static extern bool GetProcessMemoryInfo(IntPtr process, ref MemoryCounters counters, uint length);
#endif
        private static double PrivateMiB()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var counters = new MemoryCounters { length = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(MemoryCounters)) };
            if (GetProcessMemoryInfo(GetCurrentProcess(), ref counters, counters.length))
                return counters.privateBytes.ToUInt64() / MiB;
#endif
            return -1;
        }
        private readonly Report report=new Report();
        private readonly Stopwatch timer=new Stopwatch();
        private Visit visit;
        private double previousFrame;
        private bool playing;
#if JOSEON_RELEASE_DIAGNOSTICS
        private double lastSample, updateAt, lateAt;
        private int lastGc;
        private string longestPhase;
        private double phaseStart, longestMs;
        private double presentMs,renderMs,scriptMs,physicsMs,lateMs,previousCpu;
        private int fixedSteps;
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentThread();
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool GetThreadTimes(IntPtr thread,out long created,out long exited,out long kernel,out long user);
        private static double CpuMs() => Application.platform==RuntimePlatform.WindowsPlayer &&
            GetThreadTimes(GetCurrentThread(),out _,out _,out long kernel,out long user) ? (kernel+user)/10000.0 : -1;
        private void Instrument(ref UnityEngine.LowLevel.PlayerLoopSystem loop)
        {
            if(loop.subSystemList==null)return;
            var list=new List<UnityEngine.LowLevel.PlayerLoopSystem>();
            foreach(var system in loop.subSystemList)
            {
                var sub=system;
                if(sub.subSystemList!=null){Instrument(ref sub);list.Add(sub);continue;}
                string phase=sub.type?.Name;
                list.Add(new UnityEngine.LowLevel.PlayerLoopSystem{type=typeof(EntryRoundTripProbe),updateDelegate=()=>phaseStart=Time.realtimeSinceStartupAsDouble});
                list.Add(sub);
                list.Add(new UnityEngine.LowLevel.PlayerLoopSystem{type=typeof(EntryRoundTripProbe),updateDelegate=()=>{
                    double cost=(Time.realtimeSinceStartupAsDouble-phaseStart)*1000;
                    if(LandOnly || OutputTrial) switch(phase)
                    {
                        case "WaitForLastPresentationAndUpdateTime": presentMs+=cost;break;
                        case "FinishFrameRendering": renderMs+=cost;break;
                        case "ScriptRunBehaviourFixedUpdate": fixedSteps++;scriptMs+=cost;break;
                        case "ScriptRunBehaviourUpdate": scriptMs+=cost;break;
                        case "ScriptRunBehaviourLateUpdate": lateMs+=cost;break;
                        case "Physics2DFixedUpdate": physicsMs+=cost;break;
                    }
                    if(cost>longestMs){longestMs=cost;longestPhase=phase;}
                }});
            }
            loop.subSystemList=list.ToArray();
        }
        private readonly System.Text.StringBuilder trace=new System.Text.StringBuilder(32768);
        private static readonly bool ProfileOutput = OutputTrial || Array.IndexOf(Environment.GetCommandLineArgs(),"--check-budget")>=0;
        private readonly FrameTiming[] latest = new FrameTiming[1];
        private readonly FrameTiming[] recorded = new FrameTiming[ProfileOutput ? 4096 : 0];
        private int recordedCount;
        private void Update()
        {
            updateAt=Time.realtimeSinceStartupAsDouble;
            if (!ProfileOutput || recordedCount>=recorded.Length) return;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1,latest)==0) return;
            if (recordedCount>0 && latest[0].frameStartTimestamp==recorded[recordedCount-1].frameStartTimestamp) return;
            recorded[recordedCount++]=latest[0];
        }

        private void WriteOutputTiming(int sequence)
        {
            using var csv=new StreamWriter(Path.Combine(DirectoryPath,$"output-{sequence}.csv"));
            csv.WriteLine("timestamp,cpuMs,mainMs,renderThreadMs,presentWaitMs,gpuMs,sync");
            for(int i=0;i<recordedCount;i++)
            {
                var f=recorded[i];
                csv.WriteLine(FormattableString.Invariant($"{f.frameStartTimestamp},{f.cpuFrameTime:F3},{f.cpuMainThreadFrameTime:F3},{f.cpuRenderThreadFrameTime:F3},{f.cpuMainThreadPresentWaitTime:F3},{f.gpuFrameTime:F3},{f.syncInterval}"));
            }
        }
        private void TraceGap(Visit row,CombatPrototypeController combat,bool choice=false,double chooseMs=0)
        {
            var t=Time.realtimeSinceStartupAsDouble;
            var ms=1000*(t-lastSample);
            var cpu=LandOnly || OutputTrial ? CpuMs():0;
            if(LandOnly || OutputTrial) row.sampledFrames++;
            if(lastSample>0 && (ms>33.4 || choice))
            {
                trace.Append(FormattableString.Invariant($"{row.sequence},{Time.frameCount},{combat.StageElapsedSeconds:F3},{ms:F2},{1000*(updateAt-lastSample):F2},{1000*(t-updateAt):F2},{1000*(lateAt-lastSample):F2},{chooseMs:F2},{choice},{GC.CollectionCount(0)-lastGc},{combat.EnemyCount},{Time.unscaledDeltaTime*1000:F2},{longestPhase},{longestMs:F2}"));
                if(LandOnly || OutputTrial) trace.Append(FormattableString.Invariant($",{presentMs:F2},{renderMs:F2},{scriptMs:F2},{lateMs:F2},{physicsMs:F2},{fixedSteps},{(cpu<0?-1:cpu-previousCpu):F2}"));
                trace.AppendLine();
            }
            previousCpu=cpu;
            presentMs=renderMs=scriptMs=lateMs=physicsMs=0;
            fixedSteps=0;
            longestMs=0;
            lastSample=t;
            lastGc=GC.CollectionCount(0);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void LaunchReleaseProbe()
        {
            if (!DenseRelease) return;
            var runner = new GameObject("Isolated release diagnostics");
            DontDestroyOnLoad(runner);
            runner.AddComponent<EntryRoundTripProbe>();
        }
#endif
        private void LateUpdate()
        {
#if JOSEON_RELEASE_DIAGNOSTICS
            lateAt=Time.realtimeSinceStartupAsDouble;
#endif
            if (visit==null) return;
            var now=timer.Elapsed.TotalMilliseconds;
            var dt=now-previousFrame;
            previousFrame=now;
            if (DenseRelease && dt > 50)
                MarkPhase(playing ? "long-frame.play" : "long-frame.entry");
            if (playing) { visit.playingMaxMs=Math.Max(visit.playingMaxMs,dt); visit.frames++; }
            else visit.entryMaxMs=Math.Max(visit.entryMaxMs,dt);
        }
        private void MarkPhase(string name)
        {
            if (visit!=null) visit.marks.Add(new Mark {name=name,frame=Time.frameCount,ms=timer.Elapsed.TotalMilliseconds});
        }
        private IEnumerator Start()
        {
#if JOSEON_RELEASE_DIAGNOSTICS
            if(LandOnly || Explore || Natural && !FixedRoster || ProfileOutput){
                var loop=UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop();
                Instrument(ref loop);
                UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(loop);
            }
#endif
            Directory.CreateDirectory(DirectoryPath);
            if (FixedRoster)
                File.WriteAllText(Path.Combine(DirectoryPath, "minutes.tsv"),
                    "visit\tstage\tseconds\tenemies\tkills\tprivateMiB\tunityMiB\treservedMiB\tmonoMiB\theapMiB\tgems\tshots\titems\n");
            report.development=UnityEngine.Debug.isDebugBuild;
            report.natural=Natural;
            report.fixedRoster=FixedRoster;
            report.graphics=SystemInfo.graphicsDeviceType+" "+SystemInfo.graphicsDeviceName;
            Application.runInBackground=true;
            Application.logMessageReceived+=LogError;
            EntryTiming.Sink=MarkPhase;
#if JOSEON_RELEASE_DIAGNOSTICS
            if (Natural && Array.IndexOf(Environment.GetCommandLineArgs(),"--stove-review")>=0) { yield return RecordStoreReview(); yield break; }
            if (FieldTrial) { yield return RunFieldTrial(); yield break; }
            EntryTiming.GuiPhase = label =>
            {
                if (visit != null && visit.sequence == 1 && timer.ElapsedMilliseconds < 2500)
                    MarkPhase(label);
            };
#endif
            var service=ProfileSaveService.CreateDefault();
            var profile=service.Load();
            for (var i=2;i<21;i++) profile.RecordStageClear(i);
            profile.SetResolutionIndex(1);
            profile.SetFullScreen(false);
            service.Save(profile);
            PrototypeSettingsService.Apply(profile);
            yield return null;
            if (DenseRelease && !FindFirstObjectByType<PrototypeFrontendController>().TrySelectStage(2))
            { Finish("could not select 1-1 in the deployment menu"); yield break; }
            yield return new WaitForSecondsRealtime(3);
            var fixedProfile = FixedRoster ? JsonUtility.ToJson(service.Load()) : null;
            var budgetTest = DenseRelease && Array.IndexOf(Environment.GetCommandLineArgs(), "--check-budget") >= 0;
            var visitCount = Explore || LandOnly || OutputTrial ? 4 : budgetTest ? 2 : Natural ? 6 : FixedRoster ? 8 : DenseRelease && Array.IndexOf(Environment.GetCommandLineArgs(), "--cold-entry-only") >= 0 ? 1 : 13;
            for (var i=0;i<visitCount;i++)
            {
                var stage=LandOnly || i%2==0?2:21;
                profile=FixedRoster ? JsonUtility.FromJson<ProfileSaveData>(fixedProfile) : service.Load();
                profile.SelectStage(stage); service.Save(profile);
                yield return null;
                visit=new Visit { stage=stage,sequence=i+1 };
                playing=false; previousFrame=0; timer.Restart();
                UnityEngine.Random.InitState(179+stage);
                if (!PrototypeSceneTransition.TryLoad("Sandbox_Combat")) { Finish("combat transition failed"); yield break; }
                while (PrototypeSceneTransition.IsBusy) yield return null;
                var combat=FindFirstObjectByType<CombatPrototypeController>();
                if (combat==null || combat.SelectedStageIndex!=stage || combat.PlayerHealth==null) { Finish("wrong destination"); yield break; }
                if (combat.IsPreparingCombat || !combat.IsShowingStageIntro || combat.StageElapsedSeconds > .001f || Time.timeScale != 0f)
                { Finish("combat advanced before the briefing"); yield break; }
                combat.DismissStageIntro();
                yield return new WaitForEndOfFrame();
                visit.readyMs=timer.Elapsed.TotalMilliseconds;
                playing=true;
                yield return new WaitForSecondsRealtime(6);
                if (combat.StageElapsedSeconds < 1f) { Finish("combat did not resume after the briefing"); yield break; }
                var row=visit; visit=null;
#if JOSEON_RELEASE_DIAGNOSTICS
                lastSample=0;
                trace.Clear();
                recordedCount=0;
                trace.AppendLine("visit,frame,gameTime,gapMs,toUpdateMs,fromUpdateMs,toLateMs,choiceMs,choice,gc,enemies,unityMs,phase,cost"+
                    (LandOnly || OutputTrial?",presentMs,renderMs,scriptMs,lateMs,physicsMs,fixedSteps,threadCpuMs":""));
                if (FixedRoster)
                {
                    var finish = Explore ? (stage==2 ? 120 : 30) : Natural ? 600 : 30;
                    var wallStart = Time.realtimeSinceStartupAsDouble;
                    var lastWall = wallStart;
                    var lastCombatSecond = Mathf.FloorToInt(combat.StageElapsedSeconds);
                    var lastProgressActiveWall = 0d;
                    var nextMinute = 60;
                    var loadout = combat.PlayerProgression.Loadout;
                    var playerTransform = combat.PlayerProgression.transform;
                    var sword = playerTransform.GetComponent<Weapons.MeleeArcWeapon>();
                    var route = new System.Text.StringBuilder("seconds,x,y,travel,swings,nearby,hits,kills\n");
                    var prev = playerTransform.position;
                    float travel=0, sampleAt=Mathf.Ceil(combat.StageElapsedSeconds/2)*2;
                    var lastKillAt=combat.StageElapsedSeconds;
                    var lastKills=combat.Kills;
                    float sweepUntil=0;
                    string Equipment() => string.Join(",", loadout.Weapons.Concat(loadout.Passives).Select(item => item.Id.Value + "=" + item.Level));
                    row.equipment = Equipment();
                    combat.RefillControlledRoster();
                    while (combat.StageElapsedSeconds < finish)
                    {
                        var elapsed = combat.StageElapsedSeconds;
                        TraceGap(row,combat);
                        var now = Time.realtimeSinceStartupAsDouble;
                        var frameGap = now - lastWall;
                        lastWall = now;
                        // A suspended workstation produces no frames. Only the scaled
                        // combat clock can satisfy the ten-minute sample condition.
                        if (frameGap > 5) row.suspendedSeconds += Math.Max(0, frameGap - Time.deltaTime);
                        var activeWall = now - wallStart - row.suspendedSeconds;
                        var combatSecond = Mathf.FloorToInt(elapsed);
                        if (combatSecond > lastCombatSecond)
                        {
                            lastCombatSecond = combatSecond;
                            lastProgressActiveWall = activeWall;
                        }
                        // Preserve the straight baseline on the first comparison visit.
                        var waypoint = Vector2.right * (Mathf.PingPong((elapsed - 6f) * 2f, 16f) - 8f);
                        if ((Explore || Natural) && stage==2)
                        {
                            var p=playerTransform.position;
                            travel+=Vector3.Distance(prev,p);
                            prev=p;
                            if (elapsed>=sampleAt)
                            {
                                route.AppendLine(FormattableString.Invariant($"{elapsed:F2},{p.x:F2},{p.y:F2},{travel:F2},{sword.Swings},{sword.NearbyTargets},{sword.HitsApplied},{combat.Kills}"));
                                sampleAt+=2;
                            }
                        }
                        NaturalMovement = Vector2.ClampMagnitude((waypoint - (Vector2)playerTransform.position) * 2f, 1f);
                        if (stage==2 && (!Explore || i!=0))
                        {
                            if (combat.Kills!=lastKills) { lastKills=combat.Kills; lastKillAt=elapsed; }
                            // A crowd can push the player outside both endpoints. Sweep all
                            // headings for several strikes before steering back into the lane.
                            if (elapsed>=sweepUntil && elapsed-lastKillAt>6f)
                            {
                                sweepUntil=elapsed+6f;
                                lastKillAt=elapsed;
                            }
                            if (elapsed<sweepUntil)
                            {
                                var angle=(sweepUntil-elapsed)*Mathf.PI/3f;
                                NaturalMovement=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                            }
                        }
                        combat.PlayerHealth.Heal(combat.PlayerHealth.MaxHealth);
                        if (combat.HasRunResult || combat.HasPendingRevive || combat.PlayerProgression.IsSelecting ||
                            Time.timeScale != 1f || activeWall - lastProgressActiveWall > 120)
                        { Finish($"fixed combat stopped at {elapsed:F2}: result={combat.HasRunResult}, revive={combat.HasPendingRevive}, choice={combat.PlayerProgression.IsSelecting}, scale={Time.timeScale}, active={activeWall:F1}, stalled={activeWall-lastProgressActiveWall:F1}"); yield break; }
                        if (elapsed >= nextMinute)
                        {
                            File.AppendAllText(Path.Combine(DirectoryPath, "progress.tsv"),
                                FormattableString.Invariant($"{row.sequence}\t{stage}\t{elapsed:F1}\t{combat.EnemyCount}\t{combat.Kills}\t{PrivateMiB():F1}\n"));
                            File.AppendAllText(Path.Combine(DirectoryPath, "minutes.tsv"), FormattableString.Invariant(
                                $"{row.sequence}\t{stage}\t{elapsed:F1}\t{combat.EnemyCount}\t{combat.Kills}\t{PrivateMiB():F1}\t{Profiler.GetTotalAllocatedMemoryLong()/MiB:F1}\t{Profiler.GetTotalReservedMemoryLong()/MiB:F1}\t{Profiler.GetMonoUsedSizeLong()/MiB:F1}\t{Profiler.GetMonoHeapSizeLong()/MiB:F1}\t{combat.ActiveGems}\t{combat.ActiveEnemyProjectiles}\t{combat.ActiveFieldPickups}\n"));
                            nextMinute += 60;
                        }
                        if (elapsed >= finish - 1 && row.roster == null)
                        {
                            combat.RefillControlledRoster();
                            row.roster = combat.ControlledRosterSignature();
                            if (row.roster != null)
                            {
                                row.latePrivateMiB = PrivateMiB();
                                row.lateUnityMiB = Profiler.GetTotalAllocatedMemoryLong()/MiB;
                                row.battleReserved = Profiler.GetTotalReservedMemoryLong()/MiB;
                                row.battleMono = Profiler.GetMonoUsedSizeLong()/MiB;
                                row.battleHeap = Profiler.GetMonoHeapSizeLong()/MiB;
                                row.pools = combat.ControlledPoolCounts();
                                if (!LandOnly) WriteInventory(row.sequence, "fight");
                            }
                        }
                        yield return null;
                    }
                    NaturalMovement = Vector2.zero;
                    if (LandOnly) WriteInventory(row.sequence,"postBossSpawn");
                    if ((Explore || Natural) && stage==2) File.WriteAllText(Path.Combine(DirectoryPath,$"route-{row.sequence}.csv"),route.ToString());
                    row.naturalWallSeconds = timer.Elapsed.TotalSeconds - row.readyMs / 1000 - row.suspendedSeconds;
                    row.denseEnd = combat.StageElapsedSeconds;
                    row.naturalKills = combat.Kills;
                    if (row.roster == null || row.equipment != Equipment() || Natural && !combat.HasMainBossSpawned ||
                        report.visits.Any(p => p.stage == stage && (p.roster != row.roster || p.equipment != row.equipment)))
                    { Finish("fixed loadout/roster or end condition mismatch"); yield break; }
                }
                else if (Natural)
                {
                    var start = Time.realtimeSinceStartupAsDouble;
                    var nextSample = 60;
                    row.denseStart = 555;
                    row.denseMin = int.MaxValue;
                    long enemiesSampled = 0;
                    while (combat.StageElapsedSeconds < 600)
                    {
                        var elapsed = combat.StageElapsedSeconds;
                        var heading = elapsed * .21f;
                        if(combat.Encounter.Active) row.eventMask |= 1 << (combat.Encounter.Number-1);
                        row.sampledFrames++;
                        row.eventSpawns=combat.FormationSpawnCount;
                        NaturalMovement = new Vector2(Mathf.Cos(heading), Mathf.Sin(heading));
                        combat.PlayerHealth.Heal(combat.PlayerHealth.MaxHealth);
                        bool pending=combat.PlayerProgression.HasSelectableChoices;
                        double choiceStart=Time.realtimeSinceStartupAsDouble;
                        if (pending) combat.PlayerProgression.Choose(0);
                        TraceGap(row,combat,pending,(Time.realtimeSinceStartupAsDouble-choiceStart)*1000);
                        if (combat.HasRunResult || combat.HasPendingRevive || Time.realtimeSinceStartupAsDouble - start > 720 || Time.timeScale > 1.001f)
                        { Finish("natural battle ended early, stalled or accelerated at " + elapsed); yield break; }
                        if (elapsed >= nextSample)
                        {
                            File.AppendAllText(Path.Combine(DirectoryPath, "progress.tsv"),
                                FormattableString.Invariant($"{row.sequence}\t{stage}\t{elapsed:F1}\t{combat.EnemyCount}\t{combat.Kills}\t{PrivateMiB():F1}\n"));
                            nextSample += 60;
                        }
                        if (elapsed >= 555)
                        {
                            row.denseWave = combat.CurrentWaveNumber;
                            row.denseMin = Math.Min(row.denseMin, combat.EnemyCount);
                            row.denseMax = Math.Max(row.denseMax, combat.EnemyCount);
                            enemiesSampled += combat.EnemyCount;
                            row.denseFrames++;
                            if (elapsed >= 599 && row.latePrivateMiB == 0)
                            {
                                row.latePrivateMiB = PrivateMiB();
                                row.lateUnityMiB = Profiler.GetTotalAllocatedMemoryLong() / MiB;
                            }
                        }
                        yield return null;
                    }
                    NaturalMovement = Vector2.zero;
                    row.naturalWallSeconds = timer.Elapsed.TotalSeconds - row.readyMs / 1000;
                    row.naturalKills = combat.Kills;
                    row.denseEnd = combat.StageElapsedSeconds;
                    row.denseSeconds = row.denseEnd - row.denseStart;
                    row.denseMean = (double)enemiesSampled / Math.Max(1, row.denseFrames);
                    if (!combat.HasMainBossSpawned || row.denseFrames == 0 || row.naturalWallSeconds < 598 || row.latePrivateMiB <= 0)
                    { Finish("natural ten-minute end or final boss missing"); yield break; }
                }
                else if (DenseRelease)
                {
                    row.denseCap = combat.StartDenseReleaseSample();
                    row.denseWave = combat.CurrentWaveNumber;
                    row.denseStart = combat.StageElapsedSeconds;
                    row.denseMin = combat.EnemyCount;
                    var start = Time.realtimeSinceStartupAsDouble;
                    var samples = 0L;
                    double unrestrictedStart=0, lastFrame=0;
                    var choiceLog = new System.Text.StringBuilder("visit,stage,frame,item,level,evolution,applyMs,saveMs,eventsMs,finishMs,totalMs,nextFrameMs\n");
                    double previousChoice=0;
                    int choiceCount=0;
                    if (ChoiceReview) combat.PlayerProgression.GrantExperienceToLevel(30);
                    while (Time.realtimeSinceStartupAsDouble - start < (ChoiceReview ? 14 : OutputTrial ? 35 : budgetTest ? 14 : 10))
                    {
                        combat.PlayerHealth.Heal(combat.PlayerHealth.MaxHealth);
                        var pending= combat.PlayerProgression.HasSelectableChoices;
                        if (previousChoice>0)
                        {
                            choiceLog.AppendLine(FormattableString.Invariant($"{(Time.realtimeSinceStartupAsDouble-previousChoice)*1000:F3}"));
                            previousChoice=0;
                        }
                        var selected = pending ? combat.PlayerProgression.Choices[0] : default;
                        EntryTiming.SaveMs=0;
                        double before=Time.realtimeSinceStartupAsDouble;
                        if (pending) combat.PlayerProgression.Choose(0);
                        double after=Time.realtimeSinceStartupAsDouble;
                        TraceGap(row,combat,pending,1000*(after-before));
                        if (pending && ChoiceReview)
                        {
                            choiceCount++;
                            previousChoice=before;
                            choiceLog.Append(FormattableString.Invariant($"{row.sequence},{stage},{Time.frameCount},{selected.Definition.Id.Value},{selected.NextLevel},{selected.IsEvolution},{(EntryTiming.ApplyEnd-before)*1000:F3},{EntryTiming.SaveMs:F3},{(EntryTiming.EventsEnd-EntryTiming.ApplyEnd)*1000:F3},{(after-EntryTiming.EventsEnd)*1000:F3},{(after-before)*1000:F3},"));
                        }
                        if (budgetTest)
                        {
                            bool limit = Time.realtimeSinceStartupAsDouble - start < 4;
                            var cap = limit ? 30 : 60;
                            if (Application.targetFrameRate != cap) Application.targetFrameRate = cap;
                            if (limit) row.limitedFrames++;
                            else
                            {
                                double now=Time.realtimeSinceStartupAsDouble;
                                if(unrestrictedStart==0) unrestrictedStart=now;
                                else
                                {
                                    double ms=(now-lastFrame)*1000;
                                    if(ms>33.34)row.over33ms++;
                                    if(ms>50)row.over50ms++;
                                    row.maxUnrestrictedMs=Math.Max(row.maxUnrestrictedMs,ms);
                                }
                                lastFrame=now;
                                row.unrestrictedSeconds=now-unrestrictedStart;
                            }
                            if (DecorativeLoad.Constrained) row.reducedFrames++;
                            else if (!limit && row.reducedFrames>0) row.recoveredFrames++;
                        }
                        var count = combat.EnemyCount;
                        row.denseMin = Math.Min(row.denseMin, count);
                        row.denseMax = Math.Max(row.denseMax, count);
                        samples += count;
                        row.denseFrames++;
                        yield return null;
                    }
                    row.denseSeconds = Time.realtimeSinceStartupAsDouble - start;
                    if (ChoiceReview) File.WriteAllText(Path.Combine(DirectoryPath,$"choices-{row.sequence}.csv"),choiceLog.ToString());
                    row.denseEnd = combat.StageElapsedSeconds;
                    row.denseMean = (double)samples / row.denseFrames;
                    // A level-30 build can clear the opening pack faster than it refills.
                    // Test choices and resumption here. Normal Output still enforces the density budget.
                    if (ChoiceReview && (choiceCount<20 || combat.PlayerProgression.IsSelecting))
                    { Finish($"upgrade sequence stalled ({choiceCount})"); yield break; }
                    if ((!ChoiceReview && row.denseMean < row.denseCap * .8) || row.denseEnd - row.denseStart < 4 || row.denseWave != combat.WaveCount)
                    { Finish("late density or simulation time below target"); yield break; }
                }
#endif
#if JOSEON_RELEASE_DIAGNOSTICS
                File.WriteAllText(Path.Combine(DirectoryPath,"timing-"+row.sequence+".csv"),trace.ToString());
                if (ProfileOutput) WriteOutputTiming(row.sequence);
#endif
                row.allocatedMiB=Profiler.GetTotalAllocatedMemoryLong()/MiB;
                row.reservedMiB=Profiler.GetTotalReservedMemoryLong()/MiB;
                row.monoMiB=Profiler.GetMonoUsedSizeLong()/MiB;
                row.privateMiB=PrivateMiB();
                row.meshes=Resources.FindObjectsOfTypeAll<Mesh>().Length;
                row.sprites=Resources.FindObjectsOfTypeAll<Sprite>().Length;
                row.textures=Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                row.materials=Resources.FindObjectsOfTypeAll<Material>().Length;
                row.objects=Resources.FindObjectsOfTypeAll<GameObject>().Length;
                report.visits.Add(row);
                if (i==0 || i==2 || i==12)
                {
                    var meshes=Resources.FindObjectsOfTypeAll<Mesh>().GroupBy(m=>m.name).OrderByDescending(g=>g.Count());
                    File.WriteAllLines(Path.Combine(DirectoryPath,"meshes-"+i+".txt"),meshes.Select(g=>g.Count()+" "+g.Key));
                }
                if (!combat.PrepareForQuit()) { Finish("result save failed"); yield break; }
                report.expectedRuns++;
                combat.ReturnToFrontend();
                while (PrototypeSceneTransition.IsBusy) yield return null;
                if (SceneManager.GetActiveScene().name!="Frontend_Prototype") { Finish("return failed"); yield break; }
                if (FixedRoster)
                {
                    if (service.Load().TotalRuns != profile.TotalRuns + 1) { Finish("fixed run save mismatch"); yield break; }
                    report.savedRuns++;
                }
                else report.savedRuns=service.Load().TotalRuns;
                if (DenseRelease)
                {
                    yield return new WaitForSecondsRealtime(1);
                    row.menuPrivateMiB=PrivateMiB();
                    row.menuUnityMiB=Profiler.GetTotalAllocatedMemoryLong()/MiB;
                    if (FixedRoster)
                    {
                        row.menuReserved = Profiler.GetTotalReservedMemoryLong()/MiB;
                        row.menuMono = Profiler.GetMonoUsedSizeLong()/MiB;
                        row.menuHeap = Profiler.GetMonoHeapSizeLong()/MiB;
                        WriteInventory(row.sequence, "menu");
                    }
                    row.menuMeshes=Resources.FindObjectsOfTypeAll<Mesh>().Length;
                    row.menuMaterials=Resources.FindObjectsOfTypeAll<Material>().Length;
                    var retainedTextures = Resources.FindObjectsOfTypeAll<Texture2D>();
                    row.menuTextures=retainedTextures.Length;
                    var groups = retainedTextures.GroupBy(t => t.name + " " + t.width + "x" + t.height)
                        .OrderBy(g => g.Key).Select(g => g.Count() + " " + g.Key);
                    File.WriteAllLines(Path.Combine(DirectoryPath, "menu-textures-" + row.sequence + ".txt"), groups);
                    row.menuObjects=Resources.FindObjectsOfTypeAll<GameObject>().Length;
                }
                Write();
                yield return new WaitForSecondsRealtime(.5f);
            }
            report.complete=report.expectedRuns==report.savedRuns;
            Finish(null);
        }
        private static void WriteInventory(int sequence, string phase)
        {
            using var output = new StreamWriter(Path.Combine(DirectoryPath, $"assets-{sequence}-{phase}.tsv"));
            output.WriteLine("type\tname\tcount\tbytes");
            void ListAssets<T>() where T : UnityEngine.Object
            {
                foreach (var group in Resources.FindObjectsOfTypeAll<T>().GroupBy(asset => asset.name).OrderBy(g => g.Key))
                    output.WriteLine($"{typeof(T).Name}\t{group.Key}\t{group.Count()}\t{group.Sum(asset => Profiler.GetRuntimeMemorySizeLong(asset))}");
            }
            ListAssets<Texture2D>(); ListAssets<Mesh>(); ListAssets<Sprite>(); ListAssets<Material>(); ListAssets<AudioClip>();
        }
        private void LogError(string message,string trace,LogType type)
        {
            if ((type==LogType.Error || type==LogType.Exception || type==LogType.Assert) && report.errors.Count<12)
                report.errors.Add(message+"\n"+trace);
        }
        private void Write()
        {
            report.width=Screen.width; report.height=Screen.height;
            File.WriteAllText(Path.Combine(DirectoryPath,"measurements.json"),JsonUtility.ToJson(report,true));
        }
        private void Finish(string error)
        {
            if (error!=null) report.errors.Add(error);
            Write(); Application.Quit(report.complete&&report.errors.Count==0?0:2);
        }
        private void OnDestroy()
        {
            EntryTiming.Sink=null;
#if JOSEON_RELEASE_DIAGNOSTICS
            EntryTiming.GuiPhase=null;
#endif
            Application.logMessageReceived-=LogError;
        }
    }
#endif
}
