using System.Collections;
using System.Linq;
using System.Reflection;
using Joseon.Core.Content;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Weapons;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class WihwadoTutorialPlayModeTests
    {
        private string previousPath;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        [SetUp] public void IsolateSave()
        {
            previousPath = ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "JoseonWihwado", System.Guid.NewGuid().ToString("N"), "profile.json");
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":8,\"selectedStageIndex\":1,\"selectedCharacterIndex\":2,\"unlockedCharacterMask\":7}");
            ProfileSaveService.CreateDefault().Save(profile);
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = 1;
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            ProfileSaveService.EditorTestSavePath = previousPath;
        }
        private IEnumerator Load() { Time.timeScale = 1; yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null; }

        [UnityTest] public IEnumerator IntroFreezesWorldAndStartsMountedHeroWithoutChangingSelectedArcher()
        {
            yield return Load(); var c = Object.FindFirstObjectByType<CombatPrototypeController>(); var p = c.PlayerProgression;
            Assert.That(c.IsShowingStageIntro, Is.True); Assert.That(Time.timeScale, Is.Zero); Assert.That(c.StageElapsedSeconds, Is.Zero);
            Assert.That(c.IsHistoricalTutorial, Is.True); Assert.That(p.IsMounted, Is.True); Assert.That(c.StartingWeaponId, Is.EqualTo("weapon.sword.long"));
            Assert.That(p.Loadout.GetLevel(new ContentId("weapon.bow")), Is.EqualTo(3));
            Assert.That(p.Loadout.GetLevel(new ContentId("passive.attack_power")), Is.EqualTo(5));
            Assert.That(p.Loadout.GetLevel(new ContentId("passive.attack_speed")), Is.EqualTo(5));
            Assert.That(ProfileSaveService.CreateDefault().Load().SelectedCharacterIndex, Is.EqualTo(2));
            Assert.That(c.TrySpawnMiniBoss(), Is.False); Assert.That(c.TryBeginMainBossPhase(), Is.False); Assert.That(c.TryCompleteHistoricalTutorial(), Is.False);
            if (!Application.isBatchMode)
            {
                yield return new WaitForEndOfFrame(); CaptureHud("Reports/Wihwado_TwoPhase_Intro.png");
            }
            c.DismissStageIntro(); Assert.That(Time.timeScale, Is.EqualTo(1));
            yield return null; Assert.That(c.StageElapsedSeconds, Is.GreaterThan(0));
            c.SetPaused(true); var elapsed = c.StageElapsedSeconds; yield return null; Assert.That(c.StageElapsedSeconds, Is.EqualTo(elapsed));
        }

        private static void DisableWeapons(CombatPrototypeController c)
        {
            foreach (var weapon in c.PlayerProgression.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            c.PlayerProgression.GetComponent<PlayerMotor>().enabled = false;
        }
        private static EnemyActor SpawnBlocker(CombatPrototypeController c)
        {
            var timeline = (WaveTimeline)typeof(CombatPrototypeController).GetField("waveTimeline", Private).GetValue(c);
            typeof(CombatPrototypeController).GetMethod("SpawnEnemy", Private).Invoke(c, new object[] { 0f, 8f, timeline.CurrentSegment, c.HistoricalScenario.Blocker });
            return Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).First(e => e.Definition == c.HistoricalScenario.Blocker && e.Health.IsAlive);
        }

        [UnityTest] public IEnumerator TwoMinuteWithdrawalThenHundredGoryeoKillsClearsOnceAndRestoresOrdinaryRun()
        {
            yield return Load(); var c = Object.FindFirstObjectByType<CombatPrototypeController>(); DisableWeapons(c); c.DismissStageIntro();
            var p = c.PlayerProgression;
            Assert.That(Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).All(e => e.Definition == c.HistoricalScenario.Pursuer), Is.True);
            foreach (var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Take(2))
                enemy.Health.TakeDamage(new DamageRequest(p.gameObject, CombatTeam.Player, 9999));
            Assert.That(c.TutorialProgress.BlockerKills, Is.Zero); Assert.That(c.TryCompleteHistoricalTutorial(), Is.False);
            var kills = c.Kills; var gems = c.ActiveGems; var drops = c.ActiveFieldPickups; var cash = c.RunFieldCurrency;
            c.TutorialProgress.Advance(119f); c.SetPaused(true); yield return null;
            Assert.That(c.TutorialProgress.Phase, Is.EqualTo(TutorialBattlePhase.Pursuit));
            c.SetPaused(false); c.TutorialProgress.Advance(1f);
            var timeline = (WaveTimeline)typeof(CombatPrototypeController).GetField("waveTimeline", Private).GetValue(c); timeline.Advance(120f);
            yield return null; c.enabled = false;
            var active = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None);
            Assert.That(active.Length, Is.GreaterThan(0)); Assert.That(active.All(e => e.Definition == c.HistoricalScenario.Blocker), Is.True);
            Assert.That(c.World.RegisteredEnemyCount, Is.EqualTo(c.EnemyCount));
            Assert.That(c.Kills, Is.EqualTo(kills)); Assert.That(c.ActiveGems, Is.EqualTo(gems));
            Assert.That(c.ActiveFieldPickups, Is.EqualTo(drops)); Assert.That(c.RunFieldCurrency, Is.EqualTo(cash));
            Assert.That(c.TutorialProgress.BlockerKills, Is.Zero); Assert.That(c.HasRunResult, Is.False);
            foreach (var enemy in active) enemy.enabled = false;
            if (!Application.isBatchMode)
            {
                Time.timeScale = 0f;
                yield return new WaitForEndOfFrame(); CaptureHud("Reports/Wihwado_Goryeo_Phase_InGame.png");
                Time.timeScale = 1f;
            }
            for (var i = 0; i < 100; i++)
            {
                var enemy = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).FirstOrDefault(e => e.Health.IsAlive);
                if (enemy == null) enemy = SpawnBlocker(c);
                enemy.Health.TakeDamage(new DamageRequest(p.gameObject, CombatTeam.Player, 9999));
                if (i < 99) Assert.That(c.HasRunResult, Is.False, "Only " + (i + 1) + " Goryeo kills");
            }
            Assert.That(c.HasRunResult, Is.True); Assert.That(c.Result.IsClear, Is.True); Assert.That(c.TryCompleteHistoricalTutorial(), Is.False);
            Assert.That(c.TutorialProgress.BlockerKills, Is.EqualTo(100)); Assert.That(c.Kills, Is.EqualTo(kills + 100));
            Assert.That(c.EnemyCount, Is.Zero); Assert.That(c.World.RegisteredEnemyCount, Is.Zero);
            var save = ProfileSaveService.CreateDefault(); Assert.That(save.Load().TotalRuns, Is.EqualTo(1)); Assert.That(save.Load().SelectedCharacterIndex, Is.EqualTo(2));
            new StageSelectionService(save).Select(0); Time.timeScale = 1;
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            c = Object.FindFirstObjectByType<CombatPrototypeController>();
            Assert.That(c.IsHistoricalTutorial, Is.False); Assert.That(c.PlayerProgression.IsMounted, Is.False);
            Assert.That(c.StartingWeaponId, Is.EqualTo("weapon.bow")); Assert.That(c.PlayerProgression.Loadout.Weapons.Count, Is.EqualTo(1));
            Assert.That(c.PlayerProgression.Loadout.GetLevel(new ContentId("weapon.bow")), Is.EqualTo(1));
        }

        [UnityTest] public IEnumerator GoryeoSpawningContinuesAfterFiniteWaveTimelineEnds()
        {
            yield return Load(); var c = Object.FindFirstObjectByType<CombatPrototypeController>(); DisableWeapons(c); c.DismissStageIntro();
            c.TutorialProgress.Advance(400);
            var timeline = (WaveTimeline)typeof(CombatPrototypeController).GetField("waveTimeline", Private).GetValue(c); timeline.Advance(400);
            yield return null; var count = c.EnemyCount;
            typeof(CombatPrototypeController).GetField("nextSpawnStageSeconds", Private).SetValue(c, 181f);
            yield return null;
            Assert.That(c.EnemyCount, Is.EqualTo(count + 1)); Assert.That(c.HasRunResult, Is.False);
            Assert.That(c.StageElapsedSeconds, Is.GreaterThan(400)); Assert.That(c.StageRemainingSeconds, Is.Zero);
        }

        [UnityTest] public IEnumerator HeroMountAndGakgungAreExcludedFromEverySubsequentChoicePath()
        {
            yield return Load(); var c = Object.FindFirstObjectByType<CombatPrototypeController>(); c.DismissStageIntro(); c.enabled = false; DisableWeapons(c);
            var p = c.PlayerProgression;
            var stage = (Joseon.Gameplay.Data.PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", Private).GetValue(c);
            var bow = stage.WeaponPool.First(w => w.Id.Value == "weapon.bow");
            typeof(PlayerProgression).GetMethod("ApplyPreviewItem", Private).Invoke(p, new object[] { bow.ToUpgradeDefinition(), 5 });
            p.AddExperience(p.RequiredExperience);
            var evolved = System.Array.FindIndex(p.Choices, choice => choice.IsEvolution && choice.Evolution.Id.Value == "evolution.bow.attack_speed");
            Assert.That(evolved, Is.GreaterThanOrEqualTo(0)); p.Choose(evolved);
            Assert.That(c.PlayerArsenal.HasWeapon(new ContentId("weapon.bow.evolved")), Is.True);
            Assert.That(c.PlayerArsenal.AcquireOrUpgrade(new ContentId("weapon.bow"), true), Is.False);
            for (var i = 0; i < 12; i++)
            {
                p.AddExperience(p.RequiredExperience);
                if (!p.IsSelecting) continue;
                // An experience-gain choice can queue more than one level-up. Resolve every
                // pending choice before requesting a chest, which cannot open mid-selection.
                DrainTutorialChoices(p);
                Assert.That(p.TryBeginChestReward(0f), Is.True);
                DrainTutorialChoices(p);
            }
        }

        private static void DrainTutorialChoices(PlayerProgression progression)
        {
            var count = 0;
            while (progression.IsSelecting)
            {
                Assert.That(++count, Is.LessThan(64), "Every queued selection must resolve.");
                Assert.That(progression.Choices.Any(choice => choice.Definition.Id.Value == "weapon.bow" ||
                    choice.Definition.Id.Value == PassiveEvolutionCatalog.MovementId ||
                    choice.IsEvolution && choice.Evolution.Id.Value == PassiveEvolutionCatalog.HorseEvolutionId), Is.False);
                progression.Choose(0);
            }
        }

        [UnityTest] public IEnumerator AllLiveBossesAppearOnMinimapAndDeadOrRecycledBossesDisappear()
        {
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":8,\"selectedStageIndex\":2}");
            ProfileSaveService.CreateDefault().Save(profile);
            yield return Load(); var c = Object.FindFirstObjectByType<CombatPrototypeController>(); c.DismissStageIntro(); DisableWeapons(c); c.SetPaused(true);
            Assert.That(c.TrySpawnMiniBoss(), Is.True); Assert.That(c.TrySpawnMiniBoss(1), Is.True);
            var markers = new List<BossMapMarker>(); c.CopyBossMapMarkers(markers);
            Assert.That(markers.Count, Is.EqualTo(2)); Assert.That(markers.All(m => !m.IsMainBoss), Is.True);
            if (!Application.isBatchMode)
            {
                c.SetPaused(false); c.enabled = false; Time.timeScale = 0f;
                yield return new WaitForEndOfFrame(); CaptureHud("Reports/Miniboss_Minimap_InGame.png");
                Time.timeScale = 1f; c.SetPaused(true);
            }
            var mini = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).First(e => e.IsMiniBoss);
            mini.transform.position = c.PlayerProgression.transform.position + new Vector3(80, 40, 0);
            c.CopyBossMapMarkers(markers);
            Assert.That(markers.Any(m => m.Position == (Vector2)mini.transform.position), Is.True);
            if (!Application.isBatchMode)
            {
                c.SetPaused(false); Time.timeScale = 0f;
                yield return new WaitForEndOfFrame(); CaptureHud("Reports/Miniboss_Offscreen_Minimap_InGame.png");
                Time.timeScale = 1f; c.SetPaused(true);
            }
            mini.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 999999));
            c.CopyBossMapMarkers(markers); Assert.That(markers.Count, Is.EqualTo(1));
            Assert.That(c.TryBeginMainBossPhase(), Is.True); c.CopyBossMapMarkers(markers);
            Assert.That(markers.Count, Is.EqualTo(1)); Assert.That(markers[0].IsMainBoss, Is.True);
            if (!Application.isBatchMode)
            {
                c.SetPaused(false); c.enabled = false; Time.timeScale = 0f;
                yield return new WaitForEndOfFrame(); CaptureHud("Reports/Boss_Minimap_InGame.png");
            }
            var boss = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Single(e => e.IsMainBoss);
            boss.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 999999));
            c.CopyBossMapMarkers(markers); Assert.That(markers, Is.Empty);
        }

        private static void CaptureHud(string path)
        {
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            System.IO.File.WriteAllBytes(System.IO.Path.GetFullPath(path), texture.EncodeToPNG());
            Object.Destroy(texture);
        }
    }
}
