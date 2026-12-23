using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class CampaignStagesPlayModeTests
    {
        private string previousPath;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        [SetUp] public void IsolateSave()
        {
            previousPath = ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "JoseonCampaignStageQA", System.Guid.NewGuid().ToString("N"), "profile.json");
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = 1f; yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            ProfileSaveService.EditorTestSavePath = previousPath;
        }
        private static void SelectFixture(int index)
        {
            var previousStages = string.Join(",", Enumerable.Range(2, index - 2).Select(i => "\"" + TemporaryStageCatalog.Id(i) + "\""));
            var json = "{\"schemaVersion\":8,\"selectedStageIndex\":" + index + ",\"selectedCharacterIndex\":0,\"clearedStageIds\":[" + previousStages + "]}";
            ProfileSaveService.CreateDefault().Save(JsonUtility.FromJson<ProfileSaveData>(json));
        }
        private static void FreezeCombat(CombatPrototypeController controller)
        {
            foreach (var weapon in controller.PlayerProgression.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            controller.PlayerProgression.GetComponent<PlayerMotor>().enabled = false;
            foreach (var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)) enemy.enabled = false;
            controller.DismissStageIntro(); controller.SetPaused(true);
        }

        [UnityTest] public IEnumerator WaveRoster()
        {
            var rows = new List<string> { "stage,id,wave,start,interval,cap,damage,speed,pressure,hp,xp,types" };
            var events = new List<string> { "stage,name,event,start,formation,bearing,interval9,interval10,interval8" };
            var type = typeof(CombatPrototypeController);
            var spawn = type.GetMethod("SpawnEnemy", Private);
            var clear = type.GetMethod("ClearEnemiesForBossPhase", Private);
            for (int index = 2; index < TemporaryStageCatalog.Count; index++)
            {
                SelectFixture(index);
                Time.timeScale = 1;
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
                var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
                FreezeCombat(controller);
                var stage = (PrototypeStageData)type.GetField("stageData", Private).GetValue(controller);
                Assert.That(stage.RawId, Is.EqualTo(CampaignStageCatalog.Get(index).Id));
                var enemies = (List<EnemyActor>)type.GetField("enemies", Private).GetValue(controller);
                var timeline = stage.Wave.CreateTimeline();
                var summary = WaveBalanceAnalyzer.Analyze(stage.Wave.DurationSeconds, stage.Wave.Segments);
                Assert.That(summary.Warnings, Is.Empty, stage.RawId);
                for (int i = 0; i < stage.Wave.Segments.Length; i++)
                {
                    clear.Invoke(controller, null);
                    var w = stage.Wave.Segments[i];
                    timeline.Advance(w.StartSeconds - timeline.ElapsedSeconds);
                    Assert.That(timeline.CurrentWaveIndex, Is.EqualTo(i));
                    float hp = 0, xp = 0, weight = 0;
                    foreach (var e in w.EnemyWeights.Where(e => e.Weight > 0))
                    {
                        Assert.That(e.Enemy, Is.Not.Null, stage.RawId);
                        var before = enemies.Count;
                        for (int a = 0; a < 20 && enemies.Count == before; a++)
                            spawn.Invoke(controller, new object[] { a * 2.399963f, stage.Wave.MinimumSpawnDistance, w, e.Enemy });
                        Assert.That(enemies.Count, Is.EqualTo(before + 1), $"{stage.RawId} wave {i+1}");
                        var actor = enemies[before];
                        Assert.That(actor.Health.MaxHealth, Is.EqualTo(e.Enemy.MaxHealth * w.HealthMultiplier).Within(.01f), stage.RawId);
                        Assert.That(actor.ExperienceValue, Is.Positive);
                        hp += actor.Health.MaxHealth * e.Weight;
                        xp += actor.ExperienceValue * e.Weight;
                        weight += e.Weight;
                    }
                    Assert.That(weight, Is.Positive, stage.RawId);
                    rows.Add(System.FormattableString.Invariant($"{(index-2)/5+1}-{(index-2)%5+1},{stage.RawId},{i+1},{w.StartSeconds},{w.SpawnInterval},{w.MaximumAliveEnemies},{w.DamageMultiplier},{w.SpeedMultiplier},{WaveBalanceAnalyzer.CalculatePressureIndex(w)},{hp/weight},{xp/weight},{enemies.Count}"));
                }
                var live = (WaveTimeline)type.GetField("waveTimeline", Private).GetValue(controller);
                var waves=stage.Wave.Segments;
                float eighth=CampaignEncounter.LateInterval(index,8,waves[7].SpawnInterval,waves[9].SpawnInterval);
                float ninth=CampaignEncounter.LateInterval(index,9,waves[8].SpawnInterval,waves[9].SpawnInterval);
                float tenth=CampaignEncounter.LateInterval(index,10,waves[9].SpawnInterval,waves[9].SpawnInterval);
                controller.SetPaused(false);
                for(int n=1;n<=3;n++)
                {
                    clear.Invoke(controller,null);
                    var start=n==3?540:(n==1?224:462)+(index-2)%5*2;
                    live.Advance(start-live.ElapsedSeconds);
                    var e=controller.Encounter;
                    Assert.True(e.Active,stage.RawId);
                    Assert.AreEqual(n,e.Number);
                    var prior=controller.FormationSpawnCount;
                    for(int attempt=0;attempt<8 && prior==controller.FormationSpawnCount;attempt++)
                    {
                        type.GetField("nextSpawnStageSeconds",Private).SetValue(controller,0f);
                        yield return null;
                    }
                    Assert.Greater(controller.FormationSpawnCount, prior,stage.RawId+" "+n);
                    events.Add(System.FormattableString.Invariant($"{(index-2)/5+1}-{(index-2)%5+1},{e.Title(false)},{n},{start},{e.Cue(false)},{e.Bearing(false)},{ninth},{tenth},{eighth}"));
                }
                controller.SetPaused(true);
            }
            System.IO.Directory.CreateDirectory("Reports/R15");
            System.IO.File.WriteAllLines("Reports/R15/Waves.csv", rows);
            System.IO.File.WriteAllLines("Reports/R15/Events.csv", events);
        }

        [UnityTest] public IEnumerator AllThirtyStagesLoadDistinctDataSpawnOfficersClearAndPersistNextUnlock()
        {
            // One isolated new account, no injected clear flags between stages.
            var service = ProfileSaveService.CreateDefault();
            var selection = new StageSelectionService(service);
            var fresh = service.Load();
            Assert.That(fresh.TotalRuns, Is.Zero);
            Assert.That(fresh.IsStageUnlocked(0) && fresh.IsStageUnlocked(1), Is.True);
            Assert.That(TemporaryStageCatalog.Count, Is.EqualTo(32));
            for (var index = 2; index < 32; index++)
            {
                var before = service.Load();
                Assert.That(before.IsStageUnlocked(index), Is.True);
                Assert.That(before.HasStageCleared(index), Is.False);
                if (index+1 < TemporaryStageCatalog.Count)
                    Assert.Throws<System.InvalidOperationException>(() => selection.Select(index+1));
                selection.Select(index);
                Assert.That(service.Load().SelectedStageIndex, Is.EqualTo(index));
                Time.timeScale = 1f;
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
                var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); var spec = CampaignStageCatalog.Get(index);
                var stage = (PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", Private).GetValue(controller);
                Assert.That(controller.StageId, Is.EqualTo(spec.Id)); Assert.That(controller.IsHistoricalTutorial, Is.False);
                Assert.That(controller.PlayerProgression.IsMounted, Is.False);
                Assert.That(controller.StartingWeaponId, Is.EqualTo(stage.IsNavalStage ? stage.StartingWeapon.Id.Value : "weapon.sword"));
                Assert.That(controller.IsShowingStageIntro, Is.EqualTo(spec.Number == 1 || spec.Number == 5));
                var enemies = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None);
                Assert.That(enemies.Length, Is.GreaterThan(0));
                if (stage.IsNavalStage)
                    Assert.That(enemies.All(e => e.Definition.Id.Value.StartsWith("enemy.naval.") && e.GetComponent<NavalShipVisual>() != null), Is.True);
                else
                {
                    Assert.That(enemies.All(e => e.Definition.Id.Value.StartsWith($"enemy.campaign{spec.Chapter:00}.")), Is.True);
                    Assert.That(enemies.All(e => e.Behaviour == EnemyBehaviourType.InfantryContact || e.Behaviour == EnemyBehaviourType.SpearThrust), Is.True);
                    Assert.That(enemies.All(e => e.GetComponent<EnemySpriteAnimation>().HasFrames), Is.True);
                    foreach (var enemy in enemies)
                    {
                        Assert.That(enemy.GetComponent<SpriteRenderer>().sprite.texture.name,
                            Does.StartWith("Enemy_" + CampaignEnemyArtCatalog.Faction(spec.Chapter) + "_"));
                        Assert.That(enemy.GetComponent<EnemySpriteAnimation>().RenderedBodyHeight, Is.EqualTo(1f).Within(.001f));
                        Assert.That(enemy.GetComponent<CircleCollider2D>().radius * enemy.transform.lossyScale.x, Is.EqualTo(.35f).Within(.001f));
                    }
                }
                FreezeCombat(controller);
                Assert.That(controller.TrySpawnMiniBoss(), Is.True, spec.Id);
                Assert.That(controller.TrySpawnMiniBoss(), Is.False);
                Assert.That(controller.TrySpawnMiniBoss(1), Is.True); Assert.That(controller.MiniBossSpawnCount, Is.EqualTo(2));
                Assert.That(Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Count(e => e.IsMiniBoss), Is.EqualTo(2));
                Assert.That(controller.TryBeginMainBossPhase(), Is.True); Assert.That(controller.TryBeginMainBossPhase(), Is.False);
                Assert.That(controller.EnemyCount, Is.EqualTo(1));
                var boss = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Single(e => e.IsMainBoss);
                Assert.That(boss.Definition.Id, Is.EqualTo(stage.Wave.MainBossEvent.Enemy.Id));
                if (stage.IsNavalStage) Assert.That(boss.GetComponent<NavalShipVisual>(), Is.Not.Null);
                else Assert.That(boss.GetComponent<EnemySpriteAnimation>().HasFrames, Is.True);
                Assert.That(controller.MainBossName, Does.Not.Contain("No translation"));
                boss.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 999999f), Time.time);
                Assert.That(controller.Result.IsClear, Is.True); Assert.That(controller.HasPendingResultSave, Is.False);
                var saved = ProfileSaveService.CreateDefault().Load();
                Assert.That(saved.TotalRuns, Is.EqualTo(index-1), spec.Id);
                for (var n=2; n<TemporaryStageCatalog.Count; n++)
                {
                    Assert.That(saved.HasStageCleared(n), Is.EqualTo(n<=index), spec.Id);
                    Assert.That(saved.IsStageUnlocked(n), Is.EqualTo(n<=index+1), spec.Id);
                }
                var imjin = index>=16;
                Assert.That(saved.IsCharacterUnlocked(3), Is.EqualTo(imjin), spec.Id);
                foreach (var id in new[]{"weapon.matchlock","weapon.matchlock.evolved","weapon.explosive","weapon.explosive.evolved"})
                    Assert.That(WeaponUnlockRules.IsUnlocked(saved,id), Is.EqualTo(imjin), id);
                Debug.Log($"CampaignChain {index} {spec.Id} runs={saved.TotalRuns} gunner={imjin}");
                Assert.That(saved.HasStageCleared(index), Is.True); if (index < 31) Assert.That(saved.IsStageUnlocked(index + 1), Is.True);
                Assert.That(controller.RunCollectibles.Count(r => r.Source == CollectibleRewardSource.ChapterBoss), Is.EqualTo(spec.Number == 5 ? 1 : 0));
                Assert.That(saved.SelectedCharacterIndex, Is.Zero, "Stage content must not alter the regular character selection.");
            }
        }

        [UnityTest] public IEnumerator AllSixClimaxBossesEmitTheirConfiguredVolleyAndChangePhase()
        {
            for (var chapter = 1; chapter <= 6; chapter++)
            {
                SelectFixture(1 + chapter * 5); Time.timeScale = 1f;
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
                var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); FreezeCombat(controller);
                Assert.That(controller.TryBeginMainBossPhase(), Is.True);
                var boss = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Single(e => e.IsMainBoss);
                var shots = new List<Vector2>();
                typeof(EnemyActor).GetField("projectileSpawner", Private).SetValue(boss,
                    new System.Action<Vector2, Vector2, float, float, float, float>((o, d, damage, speed, life, radius) => shots.Add(d)));
                typeof(EnemyActor).GetField("navalProjectileSpawner", Private).SetValue(boss,
                    new System.Action<EnemyActor, Vector2, Vector2, float, float, float, float>((actor, o, d, damage, speed, life, radius) => shots.Add(d)));
                typeof(EnemyActor).GetField("committedDirection", Private).SetValue(boss, Vector2.right);
                for (var phase = 1; phase <= 3; phase++)
                {
                    Assert.That(boss.BossPhase, Is.EqualTo(phase)); shots.Clear();
                    typeof(EnemyActor).GetMethod("BeginWindup",Private).Invoke(boss,new object[]{Vector2.right});
                    var preview=boss.PreparedVolley;
                    Assert.IsTrue(boss.ShowingVolley);
                    if (phase < 3) boss.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, boss.Health.MaxHealth * .34f), Time.time + phase * 2f);
                    typeof(EnemyActor).GetMethod("FireBossFan", Private).Invoke(boss, null);
                    Assert.AreEqual(preview.Count,shots.Count);
                    for(int k=0;k<shots.Count;k++) Assert.Less(Vector2.Distance(preview.Direction(k),shots[k]),.001f);
                    Assert.IsFalse(boss.ShowingVolley);
                    Assert.That(shots.Count, Is.EqualTo(boss.LastBossPatternShotCount)); Assert.That(shots.Count, Is.InRange(3, 12));
                    Assert.That(shots.All(d => Mathf.Abs(d.magnitude - 1f) < .001f), Is.True);
                    Assert.That(shots.Distinct().Count(), Is.EqualTo(shots.Count));
                    if (boss.Definition.BossPatternStyle == BossPatternStyle.Cross) Assert.That(shots.Count, Is.EqualTo(phase == 3 ? 8 : 4));
                    if(boss.Definition.BossPatternStyle==BossPatternStyle.Radial || boss.Definition.BossPatternStyle==BossPatternStyle.RotatingRadial)
                        Assert.AreEqual(6+phase*2,shots.Count);
                }
            }
        }

        [UnityTest] public IEnumerator AllAuthoredDistrictsKeepCollisionSpawnsAndChunkReuseStable()
        {
            foreach (var index in Enumerable.Range(2, 30).Where(i => (i - 2) % 5 < 4))
            {
                SelectFixture(index); Time.timeScale = 1;
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
                var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); FreezeCombat(controller);
                var arena = controller.GetComponent<PrototypeArenaPresentation>(); var traversal = StageWorld.Current.Traversal;
                Assert.That(controller.Environment.HasAuthoredScenery, Is.True); Assert.That(arena.ChunkCount, Is.EqualTo(9));
                Assert.That(arena.PerChunkSceneryCount, Is.InRange(35, 100));
                foreach (var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None))
                    Assert.That(traversal.IsWalkable(enemy.Position, enemy.CollisionRadius), Is.True);
                var count = arena.SceneryCount;
                foreach (var position in new[] { new Vector2(24.1f, 0), new Vector2(49, -49), new Vector2(-96, 96), Vector2.zero })
                {
                    arena.UpdateVisibleChunks(position); Physics2D.SyncTransforms();
                    Assert.That(arena.SceneryCount, Is.EqualTo(count)); Assert.That(arena.ChunkCount, Is.EqualTo(9));
                    Assert.That(traversal.IsWalkable(position, .55f), Is.True);
                    var colliders = arena.EnvironmentRoot.GetComponentsInChildren<BoxCollider2D>();
                    Assert.That(colliders.Length, Is.EqualTo(traversal.Obstacles.Length * 9));
                    var chunk = StageTraversalMap.ChunkCenter(StageTraversalMap.ChunkAt(position));
                    var obstacle = traversal.Obstacles.First(o => o.Kind == StageObstacleKind.Tree);
                    Assert.That(colliders.Any(c => c.bounds.Contains((Vector3)(chunk + obstacle.Footprint.center))), Is.True);
                }
            }
        }

        [UnityTest] public IEnumerator NativeAuthoredDistrictStructureVisualSmoke()
        {
            if (Application.isBatchMode) Assert.Ignore("Rendered 24-map visual QA is run separately in the native editor.");
            foreach (var index in Enumerable.Range(2, 30).Where(i => (i - 2) % 5 < 4))
            {
                SelectFixture(index); Time.timeScale = 1;
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
                var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); FreezeCombat(controller);
                controller.SetPaused(false); Time.timeScale = 0;
                var position = StageWorld.Current.Traversal.FindOpenPosition(new Vector2(6, 4), .65f);
                controller.PlayerProgression.transform.position = position; controller.PlayerProgression.GetComponent<Rigidbody2D>().position = position;
                StageWorld.Current.SetTarget(controller.PlayerProgression.transform);
                Camera.main.transform.position = (Vector3)position + Vector3.back * 10;
                Physics2D.SyncTransforms(); controller.GetComponent<PrototypeStageCinematics>().Banner.Advance(5);
                foreach (var depth in controller.GetComponent<PrototypeArenaPresentation>().EnvironmentRoot.GetComponentsInChildren<SpriteDepthVisual>()) depth.Refresh();
                var spec = CampaignStageCatalog.Get(index);
                yield return new WaitForEndOfFrame(); Capture($"Reports/Map_{spec.Chapter:00}_{spec.Number:00}_InGame.png");
            }
        }

        [UnityTest] public IEnumerator NativeCampaignIntroCombatMinimapAndOutroVisualSmoke()
        {
            if (Application.isBatchMode) Assert.Ignore("Native rendered UI verification is run separately without -batchmode.");
            for (var chapter = 1; chapter <= 6; chapter++)
            {
                var index = chapter == 6 ? 31 : 2 + (chapter - 1) * 5;
                SelectFixture(index); Time.timeScale = 1f;
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
                var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
                yield return new WaitForEndOfFrame(); Capture($"Reports/Campaign_{chapter:00}_Intro.png");
                FreezeCombat(controller);
                controller.SetPaused(false); Time.timeScale = 0f; // Freeze simulation without obscuring the HUD with a pause dialog.
                var position = new Vector2(6f, 6f);
                controller.PlayerProgression.transform.position = position;
                controller.PlayerProgression.GetComponent<Rigidbody2D>().position = position;
                StageWorld.Current.SetTarget(controller.PlayerProgression.transform);
                Camera.main.transform.position = (Vector3)position + Vector3.back * 10f;
                Physics2D.SyncTransforms(); controller.TrySpawnMiniBoss();
                yield return new WaitForEndOfFrame(); Capture($"Reports/Campaign_{chapter:00}_Combat.png");
                controller.GetComponent<PrototypeStageCinematics>().Banner.Advance(5f);
                yield return new WaitForEndOfFrame(); Capture($"Reports/Campaign_{chapter:00}_Combat_ClearHUD.png");
                if (chapter == 6)
                {
                    controller.TryBeginMainBossPhase();
                    Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Single(e => e.IsMainBoss).Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 999999f));
                    yield return new WaitForEndOfFrame(); Capture("Reports/Campaign_06_Outro.png");
                }
            }
        }
        [UnityTest] public IEnumerator CaptureSixFinaleIntroductions()
        {
            if (!System.Environment.GetCommandLineArgs().Contains("-capture-chapter-finales"))
                Assert.Ignore("Explicit native capture on the isolated QA desktop.");
            const int width = 432, height = 104;
            var contactSheet = new Texture2D(width * 3, height * 2, TextureFormat.RGB24, false);
            try
            {
                for (var chapter = 1; chapter <= 6; chapter++)
                {
                    SelectFixture(1 + chapter * 5); Time.timeScale = 1f;
                    yield return SceneManager.LoadSceneAsync("Sandbox_Combat");
                    yield return null;
                    var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
                    while (controller.IsPreparingCombat) yield return null;
                    FreezeCombat(controller);
                    controller.SetPaused(false);
                    // Advance the portrait prefetch timer without starting a new AI wave in the capture fixture.
                    controller.enabled = false;
                    Time.timeScale = 4f;
                    var cues = controller.GetComponent<PrototypeStageCinematics>();
                    var portraitField = typeof(PrototypeStageCinematics).GetField("commanderPortraits", Private);
                    var deadline = Time.realtimeSinceStartup + 25f;
                    while (Time.realtimeSinceStartup < deadline &&
                           !(portraitField.GetValue(cues) is ResourceRequest request && request.isDone)) yield return null;
                    Assert.That((portraitField.GetValue(cues) as ResourceRequest)?.asset, Is.TypeOf<Texture2D>(),
                        $"Chapter {chapter}, stage {controller.SelectedStageIndex}, time scale {Time.timeScale}");
                    Assert.That(controller.TryBeginMainBossPhase(), Is.True);
                    Time.timeScale = 0;
                    Assert.That(cues.Banner.Cue, Is.EqualTo(StagePresentationCue.MainBoss));
                    yield return new WaitForEndOfFrame();
                    var shot = ScreenCapture.CaptureScreenshotAsTexture();
                    try
                    {
                        Assert.That(shot.width, Is.GreaterThanOrEqualTo(width));
                        Assert.That(shot.height, Is.GreaterThanOrEqualTo(height + 65));
                        var seen = cues.BannerRect;
                        var x = Mathf.Clamp(Mathf.RoundToInt(seen.center.x - width * .5f), 0, shot.width - width);
                        var top = Mathf.Clamp(Mathf.RoundToInt(seen.center.y - height * .5f), 0, shot.height - height);
                        Assert.That(seen.xMin, Is.GreaterThanOrEqualTo(0f));
                        Assert.That(seen.xMax, Is.LessThanOrEqualTo((float)shot.width));
                        Assert.That(seen.yMax, Is.LessThanOrEqualTo((float)shot.height));
                        System.IO.File.WriteAllBytes($"Reports/Boss_Chapter_{chapter:00}.png", shot.EncodeToPNG());
                        contactSheet.SetPixels((chapter - 1) % 3 * width, (1 - (chapter - 1) / 3) * height, width, height,
                            shot.GetPixels(x, shot.height - height - top, width, height));
                    }
                    finally { Object.Destroy(shot); }
                    var boss = (EnemyActor)typeof(CombatPrototypeController).GetField("activeMainBoss",Private).GetValue(controller);
                    var animation = boss.GetComponent<EnemySpriteAnimation>();
                    if (chapter != 4)
                    {
                        Assert.AreEqual(CampaignEnemyArtCatalog.FinalePath(chapter),boss.Definition.AnimationResource);
                        Assert.IsTrue(animation.HasWalkingFrames);
                        animation.Prepare(Vector2.left,.6f);
                        animation.Advance(.44f); animation.Apply();
                        Assert.AreEqual(2, animation.CurrentFrame);
                    }
                    else Assert.IsTrue(boss.transform.Find("Command crescent").GetComponent<SpriteRenderer>().enabled);
                    var cam = Camera.main;
                    var radar=BossMinimap.PanelRect(new Vector2(Screen.width,Screen.height));
                    var threat=typeof(CombatPrototypeController).GetMethod("RadarThreat",Private);
                    var screenPoint=cam.WorldToScreenPoint(boss.transform.position);
                    var testPanel = new Rect(screenPoint.x-36,Screen.height-screenPoint.y-36,72,72);
                    Assert.IsTrue((bool)threat.Invoke(controller,new object[]{testPanel,cam}),"Panel over chapter " + chapter);
                    if (Screen.width==826 && Screen.height==400)
                        Assert.IsTrue((bool)threat.Invoke(controller,new object[]{radar,cam}),$"chapter {chapter}, screen {screenPoint}, transform {boss.transform.position}, body {boss.Position}, panel {radar}");
                    typeof(EnemyActor).GetMethod("BeginWindup",Private).Invoke(boss,new object[]{Vector2.left});
                    Assert.IsTrue(boss.ShowingVolley);
                    if(chapter!=4)
                    {
                        Assert.Less(Vector2.Distance(boss.PreviewOrigin,boss.transform.position),.01f);
                        Assert.Less(Vector2.Distance(boss.Position,boss.PreviewOrigin),.01f);
                    }
                    if (chapter==4)
                    {
                        Assert.Greater(boss.transform.Find("Command crescent").localScale.y,1f);
                    }
                    yield return null; yield return new WaitForEndOfFrame();
                    Capture($"Reports/Boss_Windup_{chapter:00}.png");
                    var controlPanel = new Rect(30,Screen.height-68,48,48);
                    Assert.IsFalse((bool)threat.Invoke(controller,new object[]{controlPanel,cam}),"Unoccupied radar");
                    var pos=(Vector2)cam.ScreenToWorldPoint(new Vector3(controlPanel.center.x,Screen.height-controlPanel.center.y,-cam.transform.position.z));
                    typeof(CombatPrototypeController).GetMethod("FireEnemyProjectile",Private).Invoke(controller,
                        new object[]{pos,Vector2.left,1f,2f,2f,.1f});
                    Assert.IsTrue((bool)threat.Invoke(controller,new object[]{controlPanel,cam}),"Arrow over radar");
                    typeof(CombatPrototypeController).GetMethod("ClearEnemyProjectiles",Private).Invoke(controller,null);
                    Assert.IsFalse((bool)threat.Invoke(controller,new object[]{controlPanel,cam}),"Recycled shot");
                    if(chapter==6)
                    {
                        typeof(EnemyActor).GetMethod("ClearVolley",Private).Invoke(boss,null);
                        var far=cam.ViewportToWorldPoint(new Vector3(1.25f,.5f,-cam.transform.position.z));
                        boss.transform.position=far;
                        boss.GetComponent<Rigidbody2D>().position=far;
                        yield return null; yield return new WaitForEndOfFrame();
                        Capture("Reports/OffscreenBoss_R4.png");
                    }
                    if (chapter==4)
                    {
                        var source=(Vector2)controller.PlayerHealth.transform.position;
                        Physics2D.SyncTransforms();
                        typeof(CombatPrototypeController).GetMethod("FireNavalEnemyProjectile",Private).Invoke(controller,
                            new object[]{boss,source+Vector2.left*1.4f,Vector2.right,999999f,10f,3f,.1f});
                        var projectile=Object.FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None).First(p=>p.IsActiveShot && p.ShotKind==ImpactKind.Cannon);
                        projectile.Advance(.22f);
                        Assert.IsTrue(controller.HasPendingRevive,"Naval collision");
                        controller.DeclineRevive();
                        var hud=controller.GetComponent<CombatPrototypeHud>();
                        StringAssert.Contains("포격",(string)typeof(CombatPrototypeHud).GetMethod("DefeatReason",Private).Invoke(hud,null));
                        yield return null; yield return new WaitForEndOfFrame(); Capture("Reports/NavalDefeat.png");
                    }
                }
                contactSheet.Apply();
                System.IO.File.WriteAllBytes("Reports/Campaign_Boss_Preview.png", contactSheet.EncodeToPNG());
            }
            finally { Object.Destroy(contactSheet); }
        }

        private static void Capture(string path)
        {
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try { System.IO.File.WriteAllBytes(path, image.EncodeToPNG()); }
            finally { Object.Destroy(image); }
        }
    }
}
