using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Stage;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class FrontendPresentationPlayModeTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static string Root => System.Environment.GetCommandLineArgs().Contains("--capture-interface-flow")
            ? "Reports/InterfaceFlow/Frontend" : "Reports/Frontend_20261103";
        private string previousPath;
        [SetUp] public void Isolate()
        {
            previousPath = ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath = Path.Combine(Path.GetTempPath(), "JoseonFrontendReview", System.Guid.NewGuid().ToString("N"), "profile.json");
            SaveFixture(0);
        }
        private static void SaveFixture(int language)
        {
            ProfileSaveService.CreateDefault().Save(JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":11,\"temporaryCurrency\":1265,\"selectedStageIndex\":2,\"selectedCharacterIndex\":0,\"unlockedCharacterMask\":7,\"fullScreen\":false,\"masterVolumeStep\":0,\"languageIndex\":" + language + "}"));
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = 1; BalanceTestSession.End();
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            ProfileSaveService.EditorTestSavePath = previousPath;
        }
        private static void Page(PrototypeFrontendController frontend, string page)
        {
            var field = typeof(PrototypeFrontendController).GetField("page", Private);
            field.SetValue(frontend, System.Enum.Parse(field.FieldType, page));
        }
        private static object Call(PrototypeFrontendController frontend, string method, params object[] args) =>
            typeof(PrototypeFrontendController).GetMethod(method, Private).Invoke(frontend, args);

        [UnityTest] public IEnumerator SimulatedPadNavigatesAndReleasesMovementOnDisconnect()
        {
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype");
            yield return null;
            var view = Object.FindFirstObjectByType<PrototypeFrontendController>();
            view.ShowTitle();
            var pad=InputSystem.AddDevice<Gamepad>();
            var reader=view.gameObject.AddComponent<Joseon.Gameplay.Player.PlayerInputReader>();
            try
            {
                foreach(var button in new[]{GamepadButton.DpadDown,GamepadButton.South,GamepadButton.DpadDown})
                {
                    InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(button));
                    yield return null;
                    InputSystem.QueueStateEvent(pad,new GamepadState());
                    yield return null;
                }
                var type=view.GetType();
                Assert.AreEqual("Settings",type.GetField("page",Private).GetValue(view).ToString());
                Assert.AreEqual(1,type.GetField("padIndex",Private).GetValue(view));
                InputSystem.QueueStateEvent(pad,new GamepadState{leftStick=Vector2.right});
                yield return null; yield return null;
                Assert.Greater(reader.Move.x,.9f);
                InputSystem.RemoveDevice(pad);
                yield return null; yield return null;
                Assert.AreEqual(Vector2.zero,reader.Move);
            }
            finally { if(pad.added) InputSystem.RemoveDevice(pad); Object.Destroy(reader); }
        }

        [UnityTest] public IEnumerator KeyboardAndPadReachAtlasAndSettings()
        {
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype");
            yield return null;
            var view = Object.FindFirstObjectByType<PrototypeFrontendController>();
            view.ShowTitle();
            Call(view,"OpenTitleChoice",1);
            int Value(string key)=>(int)typeof(PrototypeFrontendController).GetField(key,Private).GetValue(view);
            foreach(bool keys in new[]{true,false})
            {
                for(int i=1;i<=14;i++)
                {
                    Assert.IsTrue((bool)Call(view,"NavigateItems",0,1,false,false,false,keys));
                    Assert.AreEqual(i%14,Value("padIndex"));
                }
            }
            Page(view,"Stage");
            for(int n=1;n<4;n++)
            {
                Call(view,"NavigateItems",1,0,false,false,false,true);
                Assert.AreEqual(n*8,Value("stagePreviewIndex"));
                Call(view,"NavigateItems",0,1,false,false,false,false);
                Assert.AreEqual(n*8+1,Value("stagePreviewIndex"));
            }
            Assert.AreEqual(2,ProfileSaveService.CreateDefault().Load().SelectedStageIndex);
        }

        [UnityTest] public IEnumerator FirstDeploymentAndClearedStageAdvanceOnce()
        {
            ProfileSaveService.CreateDefault().Save(JsonUtility.FromJson<ProfileSaveData>(
                "{\"schemaVersion\":11,\"selectedStageIndex\":0,\"fullScreen\":false,\"masterVolumeStep\":0}"));
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype");
            yield return null;
            var frontend = Object.FindFirstObjectByType<PrototypeFrontendController>();
            var capture = !Application.isBatchMode && System.Environment.GetCommandLineArgs().Contains("--capture-interface-flow");
            if (capture) {
                SetResolution(960,540);
                frontend.ShowTitle();
                yield return CaptureFlow("Title");
                Call(frontend,"OpenTitleChoice",0);
                yield return CaptureFlow("FirstVisit");
            }
            Call(frontend, "BeginDeployment");
            yield return WaitForTransition();
            var combat = Object.FindFirstObjectByType<CombatPrototypeController>();
            Assert.That(combat.IsHistoricalTutorial,Is.True);
            combat.DismissStageIntro();
            var finish = typeof(CombatPrototypeController).GetMethod("CompleteRun",Private);
            finish.Invoke(combat,new[] { System.Enum.Parse(finish.GetParameters()[0].ParameterType,"Cleared") });
            Assert.That(typeof(CombatPrototypeController).GetProperty("CanAdvance",Private).GetValue(combat),Is.True);
            if (capture) yield return CaptureFlow("Victory");
            typeof(CombatPrototypeController).GetMethod("AdvanceStage",Private).Invoke(combat,null);
            yield return WaitForTransition();
            var next = Object.FindFirstObjectByType<CombatPrototypeController>();
            Assert.That(next.SelectedStageIndex,Is.EqualTo(2));
            Assert.That(next.HasRunResult,Is.False);
        }

        [UnityTest] public IEnumerator R6HonoursBeforeAndAfterClaim()
        {
            bool capture = !Application.isBatchMode && System.Environment.GetCommandLineArgs().Contains("--capture-interface-flow");
            foreach(int language in new[]{0,1})
            {
                SaveFixture(language);
                var service=ProfileSaveService.CreateDefault();
                var profile=service.Load();
                profile.RecordRun(new Joseon.Gameplay.Run.RunResult(Joseon.Gameplay.Run.RunOutcome.Cleared,610,350,35),0);
                service.Save(profile);
                yield return SceneManager.LoadSceneAsync("Frontend_Prototype");
                yield return null;
                var frontend=Object.FindFirstObjectByType<PrototypeFrontendController>();
                Page(frontend,"Collection");
                var move=typeof(PrototypeFrontendController).GetMethod("MovePage",Private);
                move.Invoke(frontend,new object[]{1});
                var flag=typeof(PrototypeFrontendController).GetField("honoursOpen",Private);
                Assert.IsTrue((bool)flag.GetValue(frontend));
                if(capture)
                {
                    SetResolution(language==0 ? 1280 : 960,language==0 ? 720 : 540);
                    yield return null;
                    yield return CaptureFlow("HonoursReady"+language);
                }
                Call(frontend,"CollectHonours");
                Assert.AreEqual(profile.TemporaryCurrency+100,service.Load().TemporaryCurrency);
                if(capture) yield return CaptureFlow("HonoursClaimed"+language);
                move.Invoke(frontend,new object[]{1});
                Assert.IsFalse((bool)flag.GetValue(frontend));
                Assert.AreEqual("Settings",typeof(PrototypeFrontendController).GetField("page",Private).GetValue(frontend).ToString());
            }
        }

        [UnityTest] public IEnumerator SceneCoverDebouncesLaunchAndReturnsFromPausedRun()
        {
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype");
            yield return null;
            var frontend = Object.FindFirstObjectByType<PrototypeFrontendController>();
            var capture = !Application.isBatchMode &&
                System.Environment.GetCommandLineArgs().Contains("--capture-interface-flow");
            if (capture)
            {
                SetResolution(960, 540);
                yield return CaptureFlow("Deploy");
                var ledger = typeof(PrototypeFrontendController).GetField("honoursOpen", Private);
                ledger.SetValue(frontend, true);
                yield return CaptureFlow("Honours");
                ledger.SetValue(frontend, false);
            }

            var loads = 0;
            void CountCombatLoads(Scene scene, LoadSceneMode _)
            {
                if (scene.name == "Sandbox_Combat") loads++;
            }
            SceneManager.sceneLoaded += CountCombatLoads;
            try
            {
                frontend.StartRun();
                frontend.StartBalanceTest(0, true);
                frontend.StartRun();
                Assert.That(PrototypeSceneTransition.IsBusy, Is.True);
                Assert.That(PrototypeExitDialog.BlocksInput, Is.True);
                Assert.That(Time.timeScale, Is.Zero);
                if (capture)
                {
                    var active = typeof(PrototypeSceneTransition).GetField("active", BindingFlags.Static | BindingFlags.NonPublic);
                    var cover = (PrototypeSceneTransition)active.GetValue(null);
                    Assert.That(cover, Is.Not.Null);
                    var opacity = typeof(PrototypeSceneTransition).GetField("opacity", Private);
                    var deadline = Time.realtimeSinceStartup + 4f;
                    while (cover != null && (float)opacity.GetValue(cover) < .96f && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    Assert.That(cover != null && (float)opacity.GetValue(cover) >= .96f, Is.True);
                    yield return CaptureFlow("Loading", expectCover: true);
                }
                yield return WaitForTransition();
                Assert.That(loads, Is.EqualTo(1));
                var combat = Object.FindFirstObjectByType<CombatPrototypeController>();
                Assert.That(combat.IsBalanceTestStage, Is.False);
                Assert.That(combat.IsShowingStageIntro, Is.True);
                Assert.That(Time.timeScale, Is.Zero, "The briefing stays paused when the cover lifts.");
                if (capture) yield return CaptureFlow("Briefing");
                combat.DismissStageIntro();
                Assert.That(Time.timeScale, Is.EqualTo(1f));
                if (capture)
                {
                    combat.GetComponent<PrototypeStageCinematics>().Banner.Advance(10);
                    var clock = (WaveTimeline)typeof(CombatPrototypeController).GetField("waveTimeline",Private).GetValue(combat);
                    clock.Advance(70);
                    yield return null;
                    Assert.IsTrue(combat.Orders.Active);
                    yield return CaptureFlow("Orders");
                }
                combat.PlayerProgression.GrantExperienceToLevel(2);
                Assert.That(combat.PlayerProgression.HasSelectableChoices, Is.True);
                if (capture)
                {
                    yield return CaptureFlow("Upgrade");
                    var keys = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
                    try
                    {
                        UnityEngine.InputSystem.InputSystem.QueueStateEvent(keys,
                            new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.LeftShift));
                        yield return null;
                        Assert.IsTrue(keys.leftShiftKey.isPressed);
                        yield return CaptureFlow("UpgradeConditions");
                        Assert.IsTrue(combat.PlayerProgression.HasSelectableChoices);
                    }
                    finally { UnityEngine.InputSystem.InputSystem.RemoveDevice(keys); }
                }
                // This scenario needs the first hit to reach the manual revive prompt.
                var choice = System.Array.FindIndex(combat.PlayerProgression.Choices, c =>
                    !string.IsNullOrEmpty(c.Definition.Id.Value) && c.Definition.Id.Value != "passive.phoenix" && c.Definition.Id.Value != "weapon.shield");
                Assert.That(choice, Is.GreaterThanOrEqualTo(0), "Need an upgrade that allows a lethal hit.");
                combat.PlayerProgression.Choose(choice);
                combat.SetPaused(true);
                if (capture)
                {
                    yield return CaptureFlow("Pause");
                    var hud = combat.GetComponent<CombatPrototypeHud>();
                    var change = typeof(CombatPrototypeHud).GetMethod("ChangeJournal",Private);
                    change.Invoke(hud,new object[] {1});
                    yield return CaptureFlow("Recipes");
                    change.Invoke(hud,new object[] {0});
                }

                var confirmation = combat.GetComponent<PrototypeExitDialog>();
                confirmation.OpenReturnToMenu(combat.ReturnToFrontend);
                if (capture) yield return CaptureFlow("ReturnConfirmation");
                confirmation.Cancel();
                Assert.That(combat.IsPaused, Is.True);
                Assert.That(Time.timeScale, Is.Zero);
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Sandbox_Combat"));
                yield return null;

                combat.SetPaused(false);
                var target = (Vector2)combat.PlayerHealth.transform.position;
                var shot = new GameObject("Test arrow",typeof(SpriteRenderer)).AddComponent<EnemyProjectile>();
                shot.Launch(target,Vector2.right,1,1,1,.1f,null,ImpactKind.Cannon); shot.Cancel();
                shot.Launch(target+Vector2.left*.95f,Vector2.right,999999f,10f,2,.1f,null);
                Assert.AreEqual(ImpactKind.Arrow,shot.ShotKind);
                Physics2D.SyncTransforms();
                shot.Advance(.15f);
                Assert.That(combat.HasPendingRevive, Is.True);
                StringAssert.Contains("화살",(string)typeof(CombatPrototypeHud).GetMethod("DefeatReason",Private).Invoke(combat.GetComponent<CombatPrototypeHud>(),null));
                if (capture) yield return CaptureFlow("Revive");
                combat.DeclineRevive();
                Assert.That(ProfileSaveService.CreateDefault().Load().TotalRuns, Is.EqualTo(1));
                if (capture) yield return CaptureFlow("Result");
                combat.RestartRun();
                combat.ReturnToFrontend();
                yield return WaitForTransition();
                Assert.That(loads, Is.EqualTo(2));
                Assert.That(ProfileSaveService.CreateDefault().Load().TotalRuns, Is.EqualTo(1));

                combat = Object.FindFirstObjectByType<CombatPrototypeController>();
                combat.DismissStageIntro();
                combat.SetPaused(true);
                confirmation = combat.GetComponent<PrototypeExitDialog>();
                confirmation.OpenReturnToMenu(combat.ReturnToFrontend);
                typeof(PrototypeExitDialog).GetMethod("Confirm", Private).Invoke(confirmation, null);
                yield return WaitForTransition();
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Frontend_Prototype"));
                Assert.That(Time.timeScale, Is.EqualTo(1f));
                Assert.That(PrototypeExitDialog.BlocksInput, Is.False);
                Assert.That(ProfileSaveService.CreateDefault().Load().TotalRuns, Is.EqualTo(1));
            }
            finally { SceneManager.sceneLoaded -= CountCombatLoads; }

            if (capture)
            {
                var cleared = string.Join(",", Enumerable.Range(2, 19).Select(i => "\"" + TemporaryStageCatalog.Id(i) + "\""));
                var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":11,\"selectedStageIndex\":21,\"languageIndex\":1,\"fullScreen\":false,\"masterVolumeStep\":0,\"clearedStageIds\":[" + cleared + "]}");
                ProfileSaveService.CreateDefault().Save(profile);
                yield return SceneManager.LoadSceneAsync("Frontend_Prototype");
                yield return null;
                Assert.That(UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale.Identifier.Code, Is.EqualTo("en"));
                Object.FindFirstObjectByType<PrototypeFrontendController>().StartRun();
                yield return WaitForTransition();
                Assert.That(Object.FindFirstObjectByType<CombatPrototypeController>().IsNavalStage, Is.True);
                SetResolution(1280, 800);
                for (var frame = 0; frame < 6; frame++) yield return null;
                yield return CaptureFlow("NavalBriefing_EN_16x10");
                Object.FindFirstObjectByType<CombatPrototypeController>().DismissStageIntro();
                yield return null;
                yield return CaptureFlow("NavalHUD_EN_16x10");
            }
        }

        private static IEnumerator WaitForTransition()
        {
            var deadline = Time.realtimeSinceStartup + 15f;
            while (PrototypeSceneTransition.IsBusy && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(PrototypeSceneTransition.IsBusy, Is.False, "The loading cover should release the scene and input.");
        }

        private static IEnumerator CaptureFlow(string name, bool expectCover = false)
        {
            const string directory = "Reports/InterfaceFlow";
            Directory.CreateDirectory(directory);
            if(name=="Victory" || name=="Result") yield return new WaitForSecondsRealtime(.55f);
            FrontendTheme.ResetReviewMetrics();
            yield return new WaitForEndOfFrame();
            Assert.That(FrontendTheme.TextOverflowCount, Is.Zero, FrontendTheme.LastOverflow);
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
                if (expectCover)
                {
                    var color = image.GetPixel(Mathf.RoundToInt(image.width * .84f), Mathf.RoundToInt(image.height * .78f));
                    Assert.That(color.maxColorComponent, Is.LessThan(.13f), "The loading cover must appear over the outgoing screen.");
                }
            }
            finally { Object.Destroy(image); }
        }

        [UnityTest] public IEnumerator CompareNumberDensityInFinalWave()
        {
            if (Application.isBatchMode) Assert.Ignore("Requires the native Game view.");
            SetResolution(960, 540);
            foreach (var stage in new[] { 27, 21 })
            {
                var cleared = string.Join(",", Enumerable.Range(2, stage - 2).Select(i => "\"" + TemporaryStageCatalog.Id(i) + "\""));
                var profile = JsonUtility.FromJson<ProfileSaveData>($"{{\"schemaVersion\":11,\"selectedStageIndex\":{stage},\"fullScreen\":false,\"clearedStageIds\":[{cleared}]}}");
                var store = ProfileSaveService.CreateDefault();
                store.Save(profile);
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
                var combat = Object.FindFirstObjectByType<CombatPrototypeController>();
                Assert.That(combat.SelectedStageIndex, Is.EqualTo(stage));
                combat.DismissStageIntro();
                Time.timeScale = 0;
                var type = typeof(CombatPrototypeController);
                var wave = (WaveTimeline)type.GetField("waveTimeline", Private).GetValue(combat);
                wave.Advance(wave.RemainingSeconds - 18);
                Assert.That(wave.CurrentWaveIndex, Is.EqualTo(wave.WaveCount - 1));
                var spawn = type.GetMethod("SpawnEnemy", Private);
                var choose = type.GetMethod("ChooseEnemyData", Private);
                var previousRandom = Random.state;
                try
                {
                    Random.InitState(stage);
                    for (var i = 0; i < 38; i++)
                        spawn.Invoke(combat, new object[] { i * 2.4f, 2f + i % 4, wave.CurrentSegment, choose.Invoke(combat, null) });
                }
                finally { Random.state = previousRandom; }
                var actors = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.InstanceID);
                Assert.That(actors.Length, Is.GreaterThan(30));
                var center = (Vector2)combat.PlayerHealth.transform.position;
                var spacing = stage == 21 ? 1.43f : .88f;
                for (var i = 0; i < actors.Length; i++)
                {
                    var offset = new Vector2(Mathf.Cos(i * 2.4f), Mathf.Sin(i * 2.4f)) * Mathf.Sqrt(i + 2) * spacing;
                    actors[i].transform.position = center + offset;
                    actors[i].GetComponent<Rigidbody2D>().position = center + offset;
                }
                Physics2D.SyncTransforms();
                var hits = new List<(Vector3 position, float damage)>();
                void Record(Health h, DamageRequest request, DamageResult result)
                {
                    if (request.SourceTeam == CombatTeam.Player && result.Applied) hits.Add((h.transform.position, result.Damage));
                }
                Health.AnyDamaged += Record;
                try
                {
                    var area = new WeaponAreaDamage();
                    for (var tick = 0; tick < 3; tick++)
                        area.Pulse(combat.PlayerHealth.gameObject, center, 14, 10 + tick, stage == 21 ? "weapon.naval.scatter" : "weapon.fire.evolved");
                }
                finally { Health.AnyDamaged -= Record; }
                Assert.That(hits.Count, Is.GreaterThan(64));
                var threats = actors.Where(a => a.isActiveAndEnabled && a.Health.IsAlive)
                    .OrderBy(a => (a.Position - center).sqrMagnitude).GroupBy(a => a.Behaviour)
                    .Select(g => g.First()).Take(4).ToArray();
                Assert.That(threats.Length, Is.GreaterThanOrEqualTo(2));
                foreach (var threat in threats)
                    typeof(EnemyActor).GetMethod("BeginWindup", Private).Invoke(threat, new object[] { (center - threat.Position).normalized });
                if (stage == 21) NavalCombatEffects.Impact(center + Vector2.right * 1.5f, Vector2.left);
                else
                {
                    var field = new GameObject("Comparison garlic").AddComponent<TimedWeaponArea>();
                    field.Launch(combat.PlayerHealth.gameObject, center, center, 2.5f, 1, 2, .5f, 0, false, Color.white, "weapon.fire.evolved", null, _ => false);
                    field.Advance(.08f);
                }
                var originalNumbers = combat.GetComponent<CombatDamageNumbers>();
                originalNumbers.enabled = false;
                var settings = new PrototypeSettingsService(store);
                var prefix = stage == 21 ? "DensitySea" : "DensitySnow";
                yield return CaptureFlow(prefix + "Reference");
                foreach (var sparse in new[] { false, true })
                {
                    settings.SetCombatVisibility(false, sparse);
                    var replay = new GameObject("Damage number replay").AddComponent<CombatDamageNumbers>();
                    foreach (var hit in hits) replay.Show(hit.position, hit.damage);
                    Assert.That(replay.ActiveNumbers, Is.EqualTo(sparse ? 32 : hits.Count));
                    Assert.That(threats.All(a => a.IsTelegraphVisible), Is.True);
                    Debug.Log($"{prefix}: hits={hits.Count}, enemies={actors.Length}, warnings={threats.Length}, displayed={replay.ActiveNumbers}");
                    yield return CaptureFlow(prefix + (sparse ? "Sparse" : "Full"));
                    replay.gameObject.SetActive(false);
                    Object.Destroy(replay.gameObject);
                }
                Time.timeScale = 1;
            }
        }

        [UnityTest] public IEnumerator LateBattleWarningsAndDamageBreakdown()
        {
            var capture = !Application.isBatchMode && System.Environment.GetCommandLineArgs().Contains("--capture-interface-flow");
            foreach (var stage in new[] { 27, 21 })
            {
                var cleared = string.Join(",", Enumerable.Range(2, stage - 2).Select(i => "\"" + TemporaryStageCatalog.Id(i) + "\""));
                var profile = JsonUtility.FromJson<ProfileSaveData>($"{{\"schemaVersion\":11,\"selectedStageIndex\":{stage},\"languageIndex\":{(stage == 21 ? 1 : 0)},\"clearedStageIds\":[{cleared}]}}");
                var store = ProfileSaveService.CreateDefault();
                store.Save(profile);
                var settings = new PrototypeSettingsService(store);
                settings.SetCombatVisibility(false, false);
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
                var combat = Object.FindFirstObjectByType<CombatPrototypeController>();
                Assert.That(combat.SelectedStageIndex, Is.EqualTo(stage));
                combat.DismissStageIntro();
                Time.timeScale = 0;
                if (capture) SetResolution(960, 540);
                var player = combat.PlayerHealth.gameObject;
                var center = (Vector2)player.transform.position + Vector2.up * 1.3f;
                foreach (var enemy in Object.FindObjectsByType<Joseon.Gameplay.Enemies.EnemyActor>(FindObjectsSortMode.None))
                    enemy.transform.position += Vector3.right * 70;
                var dummy = new GameObject("Damage target");
                dummy.transform.position = center;
                dummy.AddComponent<CircleCollider2D>().radius = .2f;
                var health = dummy.AddComponent<Health>();
                health.Initialize(CombatTeam.Enemy, 25);
                Physics2D.SyncTransforms();
                var garlic = new GameObject("Garlic field").AddComponent<TimedWeaponArea>();
                garlic.Launch(player, center, center, 2, 7, 3, .3f, 0, false, Color.white, "weapon.fire.evolved", null);
                garlic.Advance(.01f);
                var trail = new GameObject("Jujakgung path").AddComponent<FireTrailField>();
                trail.Launch(player, center + Vector2.left, 5, .25f, 2, .3f, "weapon.jujakung", null);
                trail.ExtendTo(center + Vector2.right); trail.Advance(.01f); trail.Advance(.32f);
                var finisher = stage == 21 ? "weapon.naval.cannon" : "weapon.sword";
                var hit = health.TakeDamage(new DamageRequest(player, CombatTeam.Player, 100, finisher));
                Assert.That(hit.Damage, Is.EqualTo(8), "Only remaining HP counts towards the last hit.");
                var origin = new GameObject("Warning source");
                origin.transform.position = center + Vector2.left * 2.5f;
                var warning = PrototypeAttackTelegraph.Create(origin.transform, "Hostile aim", Color.red);
                warning.SetStyle(AttackTelegraphStyle.ThinAimLine, true); warning.Show(Vector2.right, 5, .15f);
                var numbers = combat.GetComponent<CombatDamageNumbers>();
                for (var i = 0; i < 90; i++)
                    numbers.Show(center + new Vector2((i % 15 - 7) * .22f, (i / 15 - 3) * .18f), 10 + i % 5);
                Assert.That(warning.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder,
                    Is.GreaterThan(numbers.LastNumber.GetComponentsInChildren<MeshRenderer>().Max(r => r.sortingOrder)));
                if (capture) yield return CaptureFlow(stage == 21 ? "WarningSea" : "WarningSnow");
                var core = trail.transform.Find("Fire path core").GetComponent<LineRenderer>();
                var alpha = core.startColor.a;
                settings.SetCombatVisibility(true, true);
                trail.ExtendTo(center + Vector2.right);
                Assert.That(core.startColor.a, Is.EqualTo(alpha * .45f).Within(.001f));
                Assert.That(warning.IsVisible, Is.True);
                numbers.Advance(2);
                for (var i = 0; i < 60; i++) numbers.Show(center, 88);
                Assert.That(numbers.ActiveNumbers, Is.EqualTo(32));
                if (capture) yield return CaptureFlow(stage == 21 ? "WarningSeaSparse" : "WarningSnowSparse");
                Assert.That(store.Load().SparseDamageNumbers && store.Load().FaintAlliedFields, Is.True);
                warning.Hide(); trail.Cancel(); garlic.Cancel();
                combat.PlayerHealth.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 999999));
                combat.DeclineRevive();
                var damage = combat.ResultDamage;
                Assert.That(damage.Single(row => row.sourceId == "weapon.jujakung").totalDamage, Is.EqualTo(10));
                Assert.That(damage.Single(row => row.sourceId == "weapon.fire.evolved").totalDamage, Is.EqualTo(7));
                Assert.That(damage.Single(row => row.sourceId == finisher).totalDamage, Is.EqualTo(8));
                Assert.That(damage.Select(row => row.totalDamage), Is.Ordered.Descending);
                combat.GetComponent<CombatPrototypeHud>().ShowingWeaponDamage = true;
                if (capture) yield return CaptureFlow(stage == 21 ? "WeaponDamageEN" : "WeaponDamageKO");
                Time.timeScale = 1;
            }
        }

        [UnityTest] public IEnumerator BrowsingCharactersStagesAndNonDeploymentPrimaryNeverSpendsOrStartsCombat()
        {
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            var frontend = Object.FindFirstObjectByType<PrototypeFrontendController>();
            var original = File.ReadAllBytes(ProfileSaveService.EditorTestSavePath);
            Page(frontend, "Character"); Call(frontend, "HandleNumberShortcut", 1);
            Assert.That(frontend.Profile.SelectedCharacterIndex, Is.Zero);
            Assert.That(frontend.Profile.TemporaryCurrency, Is.EqualTo(1265));
            Page(frontend, "Stage"); Call(frontend, "HandleNumberShortcut", 7); Call(frontend, "ActivatePagePrimary");
            Assert.That(frontend.Profile.SelectedStageIndex, Is.EqualTo(2));
            foreach (var page in new[] { "Collection", "Settings", "Skins", "Training" })
            { Page(frontend, page); Call(frontend, "ActivatePagePrimary"); Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Frontend_Prototype")); }
            Assert.That(File.ReadAllBytes(ProfileSaveService.EditorTestSavePath), Is.EqualTo(original));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest] public IEnumerator NativeEveryMenuLanguageAndResolutionFitsAndPreservesProfile()
        {
            if (Application.isBatchMode) Assert.Ignore("Native frontend visual verification runs with a Game view.");
            Directory.CreateDirectory(Root); var errors = new List<string>(); var captures = new List<string>();
            foreach (var language in new[] { 0, 1 })
            {
                SaveFixture(language); yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
                var frontend = Object.FindFirstObjectByType<PrototypeFrontendController>();
                var original = File.ReadAllBytes(ProfileSaveService.EditorTestSavePath);
                foreach (var width in new[] { 960, 1024, 1280, 1366, 1600, 1920, 2560 })
                {
                    int height = width == 1024 || width == 1366 ? 768 : width == 2560 ? 1080 : width * 9 / 16;
                    SetResolution(width, height); for (var frame = 0; frame < 6; frame++) yield return null;
                    Assert.AreEqual((width,height),(Screen.width,Screen.height));
                    foreach (var page in new[] { "Deploy", "Stage", "Character", "Upgrade", "Collection", "Settings", "Skins", "Training" })
                    {
                        Page(frontend, page);
                        if (page == "Collection") frontend.ShowCollection(CollectionCategory.NationalTreasures);
                        yield return null; yield return new WaitForEndOfFrame();
                        var name = (language == 0 ? "KO" : "EN") + "_" + page + "_" + width;
                        Review(name, errors, captures);
                    }
                    frontend.ShowCollection(CollectionCategory.Weapons); yield return null; yield return new WaitForEndOfFrame();
                    Review((language == 0 ? "KO" : "EN") + "_Weapons_" + width, errors, captures);
                }
                Assert.That(File.ReadAllBytes(ProfileSaveService.EditorTestSavePath), Is.EqualTo(original), "Browsing changed the saved profile.");
            }
            SaveFixture(0); yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            var view = Object.FindFirstObjectByType<PrototypeFrontendController>();
            SetResolution(1280, 720); for (var frame = 0; frame < 6; frame++) yield return null;
            foreach (var stage in new[] { 1, 21 })
            {
                var fixture = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":11,\"selectedStageIndex\":" + stage + ",\"fullScreen\":false}");
                typeof(PrototypeFrontendController).GetField("profile", Private).SetValue(view, fixture);
                Page(view, "Character"); yield return null; yield return new WaitForEndOfFrame();
                Review("KO_Hero_" + stage, errors, captures);
            }
            view.ShowSkins(true); yield return null; yield return new WaitForEndOfFrame(); Review("KO_WeaponSkins", errors, captures);
            view.ShowCollection(CollectionCategory.NationalTreasures);
            var longest = Enumerable.Range(0, NationalTreasureCatalog.Count).OrderByDescending(i => NationalTreasureCatalog.Get(i).DisplayName.Length).First();
            typeof(PrototypeFrontendController).GetField("selectedCollectibleIndex", Private).SetValue(view, longest);
            yield return null; yield return new WaitForEndOfFrame(); Review("KO_Treasure_LongName", errors, captures);
            var dialog = view.GetComponent<PrototypeExitDialog>(); dialog.Open(); yield return null; yield return new WaitForEndOfFrame(); Review("KO_Quit", errors, captures); dialog.Cancel();
            File.WriteAllText(Root + "/NativeReview.json", JsonUtility.ToJson(new ReviewSnapshot { captures = captures.ToArray(), errors = errors.ToArray(), savedProfileUnchanged = true }, true));
            Assert.That(errors, Is.Empty, string.Join("\n", errors)); LogAssert.NoUnexpectedReceived();
        }
        [UnityTest, Timeout(240000)]
        public IEnumerator NativeCatalogDetailsFitEveryEntryInBothLanguages()
        {
            if (Application.isBatchMode) Assert.Ignore("Requires a rendered Game view.");
            foreach (var language in new[] { 0, 1 })
            {
                SaveFixture(language);
                yield return SceneManager.LoadSceneAsync("Frontend_Prototype");
                yield return null;
                SetResolution(960, 540);
                for (var frame = 0; frame < 6; frame++) yield return null;
                Assert.That(Screen.width, Is.EqualTo(960));
                var frontend = Object.FindFirstObjectByType<PrototypeFrontendController>();
                var type = typeof(PrototypeFrontendController);
                Page(frontend, "Stage");
                for (var i = 0; i < TemporaryStageCatalog.Count; i++)
                {
                    type.GetField("stagePreviewIndex", Private).SetValue(frontend, i);
                    type.GetField("stageListPage", Private).SetValue(frontend, i / 8);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Assert.That(FrontendTheme.TextOverflowCount, Is.Zero, $"Stage {i}: {FrontendTheme.LastOverflow}");
                }
                foreach (var category in new[] { CollectionCategory.NationalTreasures, CollectionCategory.Weapons })
                {
                    frontend.ShowCollection(category);
                    var count = category == CollectionCategory.Weapons ? WeaponCollectionCatalog.Count : NationalTreasureCatalog.Count;
                    for (var i = 0; i < count; i++)
                    {
                        type.GetField("collectionPage", Private).SetValue(frontend, i / CollectiblePageLayout.PageSize);
                        type.GetField("selectedCollectibleIndex", Private).SetValue(frontend, i);
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        Assert.That(FrontendTheme.TextOverflowCount, Is.Zero, $"{category} {i}: {FrontendTheme.LastOverflow}");
                    }
                }
                foreach (var group in Resources.LoadAll<Joseon.Gameplay.Player.CosmeticSkinDefinition>("Cosmetics/Defaults"))
                {
                    if (group.GroupId.StartsWith("enemy.")) continue;
                    var label = (string)Call(frontend, "SkinGroupName", group);
                    Assert.That(label, Is.Not.Empty);
                    Assert.That(label, Does.Not.Contain("No translation"));
                    if (language == 1) Assert.That(label, Does.Not.Match("[가-힣]"));
                }
            }
        }
        [System.Serializable] private sealed class ReviewSnapshot { public string[] captures, errors; public bool savedProfileUnchanged; }
        private static void SetResolution(int width, int height) => typeof(UpgradeCardPresentationPlayModeTests)
            .GetMethod("SetCaptureResolution", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { width, height });
        private static void Review(string name, List<string> errors, List<string> captures)
        {
            if (FrontendTheme.TextOverflowCount > 0) errors.Add(name + ": " + FrontendTheme.LastOverflow);
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                if (name.Contains("_Deploy_"))
                {
                    var point = FrontendTheme.CanvasMatrix(image.width,image.height).MultiplyPoint3x4(new Vector3(660,560,0));
                    var pixel = image.GetPixel(Mathf.RoundToInt(point.x), image.height - Mathf.RoundToInt(point.y));
                    if (pixel.r < .25f || pixel.r < pixel.g * 1.4f) errors.Add(name + ": primary button was covered by a default GUI background.");
                }
                File.WriteAllBytes(Root + "/" + name + ".png", image.EncodeToPNG()); captures.Add(name);
            }
            finally { Object.Destroy(image); }
        }
    }
}
