using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class WeaponCollectionPlayModeTests
    {
        private string directory, previousPath;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        [SetUp] public void Setup()
        {
            previousPath = ProfileSaveService.EditorTestSavePath;
            directory = Path.Combine(Path.GetTempPath(), "JoseonWeaponCollectionPlay", System.Guid.NewGuid().ToString("N"));
            ProfileSaveService.EditorTestSavePath = Path.Combine(directory, "profile.json");
            ProfileSaveService.CreateDefault().Save(JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":8,\"selectedStageIndex\":2}"));
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = 1; yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            ProfileSaveService.EditorTestSavePath = previousPath;
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
        [UnityTest] public IEnumerator RealFrontendSeparatesWeaponAndTreasureTabsAndBrowsingNeverCollectsWeapons()
        {
            var service = ProfileSaveService.CreateDefault(); var profile = service.Load(); profile.TryAwardCollectible(0); service.Save(profile);
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            var frontend = Object.FindFirstObjectByType<PrototypeFrontendController>(); var type = typeof(PrototypeFrontendController);
            frontend.ShowCollection(CollectionCategory.Weapons); yield return null;
            Assert.That(frontend.SelectedCollectionCategory, Is.EqualTo(CollectionCategory.Weapons));
            Assert.That(frontend.Profile.WeaponCollectibleCount, Is.EqualTo(1)); Assert.That(frontend.Profile.CollectibleCount, Is.EqualTo(1));
            var visible = (int[])type.GetField("visibleCollectibles", Private).GetValue(frontend); Assert.That(visible.Length, Is.EqualTo(24));
            if (!Application.isBatchMode) { yield return new WaitForEndOfFrame(); Capture("Reports/Weapon_Collection_Uncollected.png"); }
            type.GetMethod("ChangeCollectionPage", Private).Invoke(frontend, new object[] { 1 }); yield return null;
            Assert.That((int)type.GetField("collectionPage", Private).GetValue(frontend), Is.EqualTo(1));
            Assert.That((int)type.GetField("selectedCollectibleIndex", Private).GetValue(frontend), Is.EqualTo(12));
            if (!Application.isBatchMode)
            {
                type.GetField("collectionScroll", Private).SetValue(frontend, new Vector2(0, 300));
                yield return new WaitForEndOfFrame(); Capture("Reports/Weapon_Collection_Evolved_Detail.png");
            }
            frontend.ShowCollection(CollectionCategory.NationalTreasures); yield return null;
            Assert.That(frontend.SelectedCollectionCategory, Is.EqualTo(CollectionCategory.NationalTreasures));
            Assert.That((int)type.GetField("collectionPage", Private).GetValue(frontend), Is.Zero);
            visible = (int[])type.GetField("visibleCollectibles", Private).GetValue(frontend); Assert.That(visible.Length, Is.EqualTo(353));
            if (!Application.isBatchMode) { yield return new WaitForEndOfFrame(); Capture("Reports/National_Treasure_Collection_Tab.png"); }
            frontend.ShowCollection(CollectionCategory.Weapons); yield return null;
            Assert.That((int)type.GetField("collectionPage", Private).GetValue(frontend), Is.Zero);
            Assert.That(service.Load().HasCollectible(0), Is.True); Assert.That(service.Load().WeaponCollectibleCount, Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator CombinedBonusesActuallyApplyToPlayerAndLaterAcquiredWeaponsInTheNextRun()
        {
            var service = ProfileSaveService.CreateDefault();
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":9,\"selectedStageIndex\":2,\"attackPowerUpgradeLevel\":2,\"moveSpeedUpgradeLevel\":1,\"additionalUpgradeLevels\":[2,1,0,0,0]}");
            for (var i = 0; i < WeaponCollectionCatalog.Count; i++) Assert.That(profile.TryAwardWeaponCollectible(WeaponCollectionCatalog.Get(i).id), Is.True);
            for (var i = 0; i < NationalTreasureCatalog.Count; i++) profile.TryAwardCollectible(i); service.Save(profile);
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var c = Object.FindFirstObjectByType<CombatPrototypeController>(); c.DismissStageIntro(); c.SetPaused(true);
            var stage = (PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", Private).GetValue(c);
            var sword = c.PlayerProgression.GetComponent<MeleeArcWeapon>(); var attackPassive = stage.PassivePool.Single(p => p.RawId == "passive.attack_power");
            Assert.That(sword.Damage, Is.EqualTo(stage.StartingWeapon.Damage * 1.08f * 1.119f * (1 + attackPassive.EffectValue)).Within(.0001f));
            Assert.That(sword.Cooldown, Is.EqualTo(stage.StartingWeapon.Cooldown / 1.03f).Within(.0001f));
            Assert.That(sword.Range, Is.EqualTo(stage.StartingWeapon.Range * 1.02f).Within(.0001f));
            Assert.That(c.PlayerHealth.DamageTakenMultiplier, Is.EqualTo(.96f * .891f).Within(.0001f));
            Assert.That(c.PlayerProgression.ExperienceGainMultiplier, Is.EqualTo(1.03f * 1.12f).Within(.0001f));
            var fire = stage.WeaponPool.Single(w => w.RawId == "weapon.fire");
            Assert.That(c.PlayerArsenal.AcquireOrUpgrade(fire.Id, true), Is.True); var area = c.PlayerProgression.GetComponent<AreaWeapon>();
            Assert.That(area.Duration, Is.EqualTo(fire.EffectDuration * 1.02f).Within(.0001f));
            Assert.That(area.Range, Is.EqualTo(fire.Range * 1.02f).Within(.0001f));
            Assert.That(area.Cooldown, Is.EqualTo(fire.Cooldown / 1.03f).Within(.0001f));
            Assert.That(service.Load().WeaponCollectibleCount, Is.EqualTo(24)); Assert.That(service.Load().CollectibleCount, Is.EqualTo(353));
        }
        [UnityTest] public IEnumerator UsingAndEvolvingActualEquipmentRecordsOneRunWithoutCollectingBeforeFive()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var c = Object.FindFirstObjectByType<CombatPrototypeController>(); c.DismissStageIntro(); c.SetPaused(true);
            var sword = new ContentId("weapon.sword");
            for (var i = 0; i < 4; i++) Assert.That(c.PlayerArsenal.AcquireOrUpgrade(sword, false), Is.True);
            Assert.That(c.PlayerArsenal.Evolve(sword, new ContentId("weapon.sword.evolved")), Is.True); yield return null;
            c.PlayerProgression.GetComponent<MeleeArcWeapon>().Attack();
            Assert.That(c.PlayerArsenal.AcquireOrUpgrade(new ContentId("weapon.shield"), true), Is.True);
            var profile = ProfileSaveService.CreateDefault().Load(); Assert.That(profile.WeaponCollectibleCount, Is.EqualTo(1));
            Assert.That(profile.WeaponAcquisitionCount("weapon.sword.evolved"), Is.EqualTo(1));
            Assert.That(profile.WeaponAcquisitionCount("weapon.shield"), Is.EqualTo(1));
            foreach (CollectibleBonusKind kind in System.Enum.GetValues(typeof(CollectibleBonusKind)))
                Assert.That(WeaponCollectionCatalog.GetBonus(profile, kind), Is.EqualTo(kind == CollectibleBonusKind.Attack || kind == CollectibleBonusKind.Luck ? .01f : 0f));
        }

        [UnityTest] public IEnumerator BackToBackWeaponsSurviveIndependentSaveAndReturn()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var c = Object.FindFirstObjectByType<CombatPrototypeController>();
            c.DismissStageIntro(); c.SetPaused(true);
            var tracker = c.PlayerArsenal.GetComponent<WeaponCollectionRunTracker>();
            var main = System.Threading.Thread.CurrentThread.ManagedThreadId;
            var saved = new System.Collections.Generic.List<string>();
            tracker.Saved += (_, id, __) =>
            {
                Assert.That(System.Threading.Thread.CurrentThread.ManagedThreadId, Is.EqualTo(main));
                saved.Add(id);
            };
            var ids = new[] {"weapon.fire", "weapon.shield", "weapon.coins"};
            foreach (var id in ids)
                Assert.That(c.PlayerArsenal.AcquireOrUpgrade(new ContentId(id), true), Is.True);
            var other = ProfileSaveService.CreateDefault();
            other.AwardFieldCollectible(10);
            CollectionAssert.AreEqual(ids, saved);
            Assert.That(tracker.HasPending, Is.False);
            Assert.That(c.PrepareForQuit(), Is.True);
            var profile = ProfileSaveService.CreateDefault().Load();
            Assert.That(profile.CollectibleCount, Is.GreaterThanOrEqualTo(1));
            foreach (var id in ids) Assert.That(profile.WeaponAcquisitionCount(id), Is.EqualTo(1));
            Assert.That(File.Exists(other.SavePath+".tmp"), Is.False);
            Assert.That(File.Exists(other.SavePath+".bak"), Is.True);
        }

        [UnityTest] public IEnumerator LockedTemporaryFileRetriesWithoutCountingTwice()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var c = Object.FindFirstObjectByType<CombatPrototypeController>();
            c.DismissStageIntro(); c.SetPaused(true);
            var tracker = c.PlayerArsenal.GetComponent<WeaponCollectionRunTracker>();
            var service = ProfileSaveService.CreateDefault();
            var warning = new System.Text.RegularExpressions.Regex("Weapon collection progress could not be saved");
            using (File.Open(service.SavePath+".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
            {
                LogAssert.Expect(LogType.Warning, warning);
                LogAssert.Expect(LogType.Warning, warning);
                Assert.That(c.PlayerArsenal.AcquireOrUpgrade(new ContentId("weapon.fire"), true), Is.True);
                Assert.That(tracker.Flush(), Is.False);
                Assert.That(tracker.HasPending, Is.True);
                Assert.That(service.Load().WeaponAcquisitionCount("weapon.fire"), Is.Zero);
            }
            Assert.That(tracker.Flush(), Is.True);
            Assert.That(tracker.Flush(), Is.True);
            Assert.That(service.Load().WeaponAcquisitionCount("weapon.fire"), Is.EqualTo(1));
        }

        [UnityTest] public IEnumerator FiveRealRunAcquisitionsCollectFireWithoutCountingRanksAndBonusWaitsUntilNextRun()
        {
            for (var run = 1; run <= 5; run++)
            {
                Time.timeScale = 1; yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
                var c = Object.FindFirstObjectByType<CombatPrototypeController>(); c.DismissStageIntro(); c.SetPaused(true);
                Assert.That(c.PlayerArsenal.AcquireOrUpgrade(new ContentId("weapon.fire"), true), Is.True);
                Assert.That(c.PlayerArsenal.AcquireOrUpgrade(new ContentId("weapon.fire"), false), Is.True);
                var profile = ProfileSaveService.CreateDefault().Load();
                Assert.That(profile.WeaponAcquisitionCount("weapon.fire"), Is.EqualTo(run));
                Assert.That(profile.HasWeaponCollectible("weapon.fire"), Is.EqualTo(run == 5));
                var area = c.PlayerArsenal.GetComponent<AreaWeapon>();
                var stage = (PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", Private).GetValue(c);
                var data = stage.WeaponPool.Single(w => w.RawId == "weapon.fire");
                Assert.That(area.Duration, Is.EqualTo(data.EffectDuration * (1f + data.LevelUpDurationBonus)).Within(.0001f), "New collection bonus must not stack into the run already in progress.");
            }
            Time.timeScale = 1; yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var next = Object.FindFirstObjectByType<CombatPrototypeController>(); next.DismissStageIntro(); next.SetPaused(true);
            Assert.That(next.PlayerArsenal.AcquireOrUpgrade(new ContentId("weapon.fire"), true), Is.True);
            var nextStage = (PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", Private).GetValue(next);
            Assert.That(next.PlayerArsenal.GetComponent<AreaWeapon>().Duration,
                Is.EqualTo(nextStage.WeaponPool.Single(w => w.RawId == "weapon.fire").EffectDuration * 1.01f).Within(.0001f));
        }
        private static void Capture(string path)
        {
            var texture = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.GetFullPath(path), texture.EncodeToPNG()); Object.Destroy(texture);
        }

        [UnityTest] public IEnumerator TutorialPresetAndSelectionsNeverFarmWeaponCollectionProgress()
        {
            ProfileSaveService.CreateDefault().Save(JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":11,\"selectedStageIndex\":1}"));
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var c = Object.FindFirstObjectByType<CombatPrototypeController>(); c.DismissStageIntro(); c.SetPaused(true);
            Assert.That(c.IsHistoricalTutorial, Is.True); Assert.That(c.PlayerArsenal.GetComponent<WeaponCollectionRunTracker>(), Is.Null);
            c.PlayerArsenal.AcquireOrUpgrade(new ContentId("weapon.fire"), true);
            var profile = ProfileSaveService.CreateDefault().Load();
            Assert.That(profile.WeaponCollectibleCount, Is.EqualTo(1));
            Assert.That(profile.WeaponAcquisitionCount("weapon.sword.long"), Is.Zero);
            Assert.That(profile.WeaponAcquisitionCount("weapon.fire"), Is.Zero);
        }
    }
}
