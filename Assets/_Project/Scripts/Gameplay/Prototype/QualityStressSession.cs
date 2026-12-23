using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Weapons;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace Joseon.Gameplay.Prototype
{
    // Explicit development-only launcher. Runs the real AI/physics/arsenal/world in
    // a separate save file; never substitutes empty objects for a combat workload.
    public sealed class QualityStressSession : MonoBehaviour
    {
        private static readonly string[] arguments = Environment.GetCommandLineArgs();
        public static readonly bool Active = (Debug.isDebugBuild || Application.isEditor) && Array.IndexOf(arguments,"--quality-stress") >= 0;
        public static readonly bool Naval = Array.IndexOf(arguments,"--quality-naval") >= 0;
        public static readonly string IsolatedSavePath = Path.Combine(Application.temporaryCachePath,"JoseonQualityQA",Guid.NewGuid().ToString("N"),"profile.json");
        public static Vector2 Movement { get; private set; }
        private static string Argument(string name, string fallback)
        { var i = Array.IndexOf(arguments,name); return i >= 0 && i+1 < arguments.Length ? arguments[i+1] : fallback; }
        private readonly List<float> frames = new List<float>(40000), cpu = new List<float>(40000), gpu = new List<float>(40000);
        private readonly List<string> errors = new List<string>();
        private readonly FrameTiming[] timings = new FrameTiming[1];
        private CombatPrototypeController controller;
        private Transform player;
        private List<EnemyActor> enemies;
        private ProfilerRecorder gc, batches, triangles;
        private long memoryStart, memoryEnd, peakMemory, gcSum, gcPeak, maximumTriangles, maximumBatches;
        private float started, sampleStarted, duration;
        private int skip, errorCount;
        private bool ready, sampled, captured, written;
        private const float Warmup = 20;
        private string reportPath;

        [Serializable] private sealed class Result
        {
            public string version, mode, comparison, device, graphics, processor, unity, scene, savePath;
            public int width, height, enemies, sampledFrames, errors, activeVfx, meshVertices;
            public float warmupSeconds, measuredSeconds, fps, p50Ms,p95Ms,p99Ms,maxMs,cpuP95Ms,gpuP95Ms,framesUnder16_67Percent;
            public long allocatedBytesPerFrame, peakGcBytesPerFrame, memoryStartBytes,memoryEndBytes,peakMemoryBytes,peakTriangles,peakBatches;
            public bool gpuTimingAvailable, uncapped, baseline;
            public string[] errorMessages;
            public string[] loadout;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            if (!Active) return;
            var go = new GameObject("Development quality stress session"); DontDestroyOnLoad(go); go.AddComponent<QualityStressSession>();
        }
        private IEnumerator Start()
        {
            Application.runInBackground=true;
            Application.logMessageReceived += Log;
            reportPath = Path.GetFullPath(Argument("--quality-report", "Reports/QualityPass_20261103/Stress-"+(Naval?"Naval":"Land")+(QualityPresentationStyle.Baseline?"-Baseline":"-After")+".json"));
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            duration = float.TryParse(Argument("--quality-duration","60"),out var value) ? Mathf.Clamp(value,15,600) : 60;
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":11,\"selectedStageIndex\":"+(Naval?21:2)+",\"unlockedCharacterMask\":15,\"fullScreen\":false,\"resolutionIndex\":1,\"masterVolumeStep\":5}");
            for (var i=2;i<32;i++) profile.RecordStageClear(i);
            ProfileSaveService.CreateDefault().Save(profile);
            yield return null; yield return SceneManager.LoadSceneAsync("Sandbox_Combat");
            for (var i=0;i<600;i++)
            { controller=FindFirstObjectByType<CombatPrototypeController>(); if (controller != null && controller.PlayerHealth != null) break; yield return null; }
            if (controller == null || controller.PlayerHealth == null) { Debug.LogError("Quality stress combat failed to initialize"); Finish(); yield break; }
            controller.DismissStageIntro(); controller.enabled=false;
            player=controller.PlayerHealth.transform;
            var tracker=player.GetComponent<WeaponCollectionRunTracker>(); if (tracker != null) Destroy(tracker);
            controller.PlayerHealth.Initialize(CombatTeam.Player,1000000,.45f);
            var stage=(PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(controller);
            ConfigureLoadout(stage);
            enemies=(List<EnemyActor>)typeof(CombatPrototypeController).GetField("enemies",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(controller);
            var spawn=typeof(CombatPrototypeController).GetMethod("SpawnEnemy",BindingFlags.Instance|BindingFlags.NonPublic);
            var targetCount=Naval?56:160;
            UnityEngine.Random.InitState(171803);
            var wave=new WaveSegmentData("Quality late crowd",0,.1f,targetCount,10000,1.1f,1,1);
            for (var i=0;i<targetCount*3 && enemies.Count<targetCount;i++)
                spawn.Invoke(controller,new object[] {i*2.399963f,5f+(i%9)*.5f,wave,stage.EnemyPool[i%stage.EnemyPool.Length]});
            foreach (var enemy in enemies) enemy.Health.Initialize(CombatTeam.Enemy,1000000);
            controller.PlayerProgression.enabled=false;
            Screen.SetResolution(1280,720,false); QualitySettings.vSyncCount=0; Application.targetFrameRate=-1;
            yield return null;
            gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            batches=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Batches Count");
            triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count");
            started=Time.realtimeSinceStartup; ready=true;
        }
        private void ConfigureLoadout(PrototypeStageData stage)
        {
            var apply=typeof(Joseon.Gameplay.Progression.PlayerProgression).GetMethod("ApplyPreviewItem",BindingFlags.Instance|BindingFlags.NonPublic);
            apply.Invoke(controller.PlayerProgression,new object[] {stage.StartingWeapon.ToUpgradeDefinition(),5});
            var ids=Naval ? new[] {"weapon.naval.cannon","weapon.naval.archers","weapon.naval.scatter"} :
                new[] {"weapon.sword","weapon.bow","weapon.fire","weapon.explosive","weapon.coins"};
            foreach (var weapon in stage.WeaponPool)
            {
                if (weapon == null || Array.IndexOf(ids,weapon.Id.Value)<0) continue;
                controller.PlayerArsenal.RegisterDefinition(weapon);
                apply.Invoke(controller.PlayerProgression,new object[] {weapon.ToUpgradeDefinition(),5});
            }
            var passives=Naval ? new[] {"passive.naval.range","passive.naval.reload","passive.naval.damage","passive.naval.speed","passive.naval.hull"} :
                new[] {"passive.attack_power","passive.attack_speed","passive.area","passive.duration","passive.experience_gain"};
            foreach (var passive in stage.PassivePool)
                if (passive != null && (Naval || Array.IndexOf(passives,passive.Id.Value)>=0))
                    apply.Invoke(controller.PlayerProgression,new object[] {passive.ToUpgradeDefinition(),5});
            if (Naval)
            {
                player.GetComponent<NavalShipVisual>().SetTurtle();
                controller.PlayerArsenal.RegisterDefinition(stage.ShipInnateWeapon);
                controller.PlayerArsenal.AcquireOrUpgrade(stage.ShipInnateWeapon.Id,true);
            }
            else foreach (var evolution in stage.EvolutionPool)
                if (evolution != null && (evolution.EvolvedWeapon.Id.Value=="weapon.fire.evolved" || evolution.EvolvedWeapon.Id.Value=="weapon.bow.evolved" || evolution.EvolvedWeapon.Id.Value=="weapon.sword.long"))
                    if (controller.PlayerProgression.Loadout.TryEvolve(evolution.ToEvolutionDefinition()))
                        controller.PlayerArsenal.Evolve(evolution.SourceWeapon.Id,evolution.EvolvedWeapon.Id);
        }
        private void Update()
        {
            if (!ready || written) return;
            Time.timeScale=1;
            var elapsed=Time.realtimeSinceStartup-started;
            Movement=new Vector2(Mathf.Cos(elapsed*.36f),Mathf.Sin(elapsed*.36f))*.6f;
            FrameTimingManager.CaptureFrameTimings();
            if (elapsed<Warmup)
            {
                // Capture outside the measured interval: PNG readback/encoding must
                // not be mistaken for a late-combat frame hitch.
                if (!captured && elapsed>Warmup-6)
                { captured=true; ScreenCapture.CaptureScreenshot(Path.ChangeExtension(reportPath,".png")); }
                return;
            }
            if (!sampled) { sampled=true; sampleStarted=Time.realtimeSinceStartup; memoryStart=Profiler.GetTotalAllocatedMemoryLong(); }
            memoryEnd=Profiler.GetTotalAllocatedMemoryLong(); peakMemory=Math.Max(peakMemory,memoryEnd);
            if (skip>0) skip--;
            else
            {
                frames.Add(Time.unscaledDeltaTime*1000);
                if (gc.Valid) { gcSum+=gc.LastValue; gcPeak=Math.Max(gcPeak,gc.LastValue); }
                if (batches.Valid) maximumBatches=Math.Max(maximumBatches,batches.LastValue);
                if (triangles.Valid) maximumTriangles=Math.Max(maximumTriangles,triangles.LastValue);
                if (FrameTimingManager.GetLatestTimings(1,timings)>0)
                { if (timings[0].cpuFrameTime>0) cpu.Add((float)timings[0].cpuFrameTime); if (timings[0].gpuFrameTime>0) gpu.Add((float)timings[0].gpuFrameTime); }
            }
            if (Time.realtimeSinceStartup-sampleStarted>=duration) Finish();
        }
        private void Log(string message,string trace,LogType type)
        {
            if (type!=LogType.Exception && type!=LogType.Error && type!=LogType.Assert) return;
            errorCount++; if (errors.Count<12) errors.Add(message+"\n"+trace);
        }
        private static float Percentile(List<float> data,float fraction)
        { if (data.Count==0) return 0; data.Sort(); return data[Mathf.Clamp(Mathf.CeilToInt(data.Count*fraction)-1,0,data.Count-1)]; }
        private void Finish()
        {
            if (written) return; written=true; Movement=Vector2.zero;
            var sum=0f; var under=0; foreach(var f in frames) {sum+=f;if(f<=16.667f)under++;}
            var meshes=Resources.FindObjectsOfTypeAll<Mesh>(); var verts=0; foreach(var mesh in meshes) verts+=mesh.vertexCount;
            var loadout=new List<string>();
            if(controller != null && controller.PlayerProgression != null)
            {
                foreach(var item in controller.PlayerProgression.Loadout.Weapons) loadout.Add(item.Id.Value+" Lv"+item.Level);
                foreach(var item in controller.PlayerProgression.Loadout.Passives) loadout.Add(item.Id.Value+" Lv"+item.Level);
            }
            var result=new Result {version="20261103",mode=Naval?"naval":"land",comparison="Controlled same-build baseline disables row merging, new art grading, atmosphere and particle budget; gameplay/content identical.",
                baseline=QualityPresentationStyle.Baseline,uncapped=true,unity=Application.unityVersion,device=SystemInfo.deviceModel,graphics=SystemInfo.graphicsDeviceName,processor=SystemInfo.processorType,
                scene=SceneManager.GetActiveScene().name,savePath=ProfileSaveService.DefaultSavePath,width=Screen.width,height=Screen.height,enemies=enemies?.Count??0,
                sampledFrames=frames.Count,warmupSeconds=Warmup,measuredSeconds=sampled?Time.realtimeSinceStartup-sampleStarted:0,fps=sum>0?frames.Count*1000/sum:0,
                p50Ms=Percentile(frames,.5f),p95Ms=Percentile(frames,.95f),p99Ms=Percentile(frames,.99f),maxMs=Percentile(frames,1),cpuP95Ms=Percentile(cpu,.95f),gpuP95Ms=Percentile(gpu,.95f),
                framesUnder16_67Percent=frames.Count>0?under*100f/frames.Count:0,gpuTimingAvailable=gpu.Count>0,allocatedBytesPerFrame=frames.Count>0?gcSum/frames.Count:0,peakGcBytesPerFrame=gcPeak,
                memoryStartBytes=memoryStart,memoryEndBytes=memoryEnd,peakMemoryBytes=peakMemory,peakBatches=maximumBatches,peakTriangles=maximumTriangles,meshVertices=verts,
                activeVfx=QualityVfxBudget.RegisteredEffects,errors=errorCount,errorMessages=errors.ToArray(),loadout=loadout.ToArray()};
            File.WriteAllText(reportPath,JsonUtility.ToJson(result,true));
            Debug.Log("QUALITY_STRESS_REPORT "+reportPath);
            Application.Quit(errorCount==0 && frames.Count>0?0:2);
        }
        private void OnDestroy()
        { Application.logMessageReceived-=Log; gc.Dispose();batches.Dispose();triangles.Dispose(); Movement=Vector2.zero; }
    }
}
