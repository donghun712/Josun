using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class BalanceTestStagePlayModeTests
    {
        private string previousSavePath;
        private string fixturePath;
        private byte[] originalSave;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [SetUp] public void IsolateSave()
        {
            BalanceTestSession.End();
            previousSavePath = ProfileSaveService.EditorTestSavePath;
            fixturePath = Path.Combine(Path.GetTempPath(), "JoseonBalanceStageQA", System.Guid.NewGuid().ToString("N"), "profile.json");
            ProfileSaveService.EditorTestSavePath = fixturePath;
            // Deliberately rich account bonuses but gunner still locked. They must
            // neither contaminate test stats nor be permanently unlocked by testing.
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":9,\"temporaryCurrency\":500,\"maxHealthUpgradeLevel\":5,\"moveSpeedUpgradeLevel\":5,\"attackPowerUpgradeLevel\":5,\"additionalUpgradeLevels\":[5,5,5,5,5],\"selectedStageIndex\":1,\"selectedCharacterIndex\":0,\"unlockedCharacterMask\":1,\"resolutionIndex\":0,\"fullScreen\":false,\"masterVolumeStep\":0}");
            ProfileSaveService.CreateDefault().Save(profile);
            originalSave = File.ReadAllBytes(fixturePath);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            BalanceTestSession.End();
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype");
            yield return null;
            Assert.That(File.ReadAllBytes(fixturePath), Is.EqualTo(originalSave), "Testing must not change the profile file, even on return/quit/clear.");
            ProfileSaveService.EditorTestSavePath = previousSavePath;
        }

        private static CombatPrototypeController Controller => Object.FindFirstObjectByType<CombatPrototypeController>();
        private static IEnumerator LoadTest(int character)
        {
            BalanceTestSession.Begin(character);
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat");
            yield return null;
        }
        private void SaveUnchanged() => Assert.That(File.ReadAllBytes(fixturePath), Is.EqualTo(originalSave));

        [UnityTest] public IEnumerator FourCharacters_StartExactlyLv30PausedWithFullWeaponsAndNoAccountBonuses()
        {
            for (var character = 0; character < 4; character++)
            {
                yield return LoadTest(character);
                var controller = Controller;
                var progression = controller.PlayerProgression;
                Assert.That(controller.IsBalanceTestStage, Is.True);
                Assert.That(controller.PlayerArsenal.GetComponent<WeaponCollectionRunTracker>(), Is.Null);
                Assert.That(controller.StageId, Is.EqualTo("stage.test.balance"));
                Assert.That(controller.SelectedCharacterIndex, Is.EqualTo(character));
                Assert.That(controller.StartingWeaponId, Is.EqualTo(TemporaryCharacterCatalog.Get(character).StartingWeaponId));
                Assert.That(controller.StartingExperienceGranted, Is.EqualTo(4737));
                Assert.That(progression.Level, Is.EqualTo(30));
                Assert.That(progression.PendingLevelUps, Is.EqualTo(29));
                Assert.That(progression.Experience, Is.Zero);
                Assert.That(progression.CharacterGrowthBonuses, Is.EqualTo(6));
                Assert.That(progression.IsSelecting, Is.True);
                Assert.That(Time.timeScale, Is.Zero);
                Assert.That(controller.StageElapsedSeconds, Is.Zero);
                Assert.That(controller.IsShowingStageIntro, Is.False);
                Assert.That(controller.IsHistoricalTutorial, Is.False);
                Assert.That(controller.EnemyCount, Is.EqualTo(10));
                Assert.That(controller.PlayerHealth.MaxHealth, Is.EqualTo(BalanceTestSession.Stage.Character.MaxHealth + TemporaryCharacterCatalog.Get(character).HealthBonus));
                Assert.That(controller.PlayerHealth.DamageTakenMultiplier, Is.EqualTo(1f));
                Assert.That(progression.ExperienceGainMultiplier, Is.EqualTo(1f));
                var pool = (WeaponData[])typeof(CombatPrototypeController).GetMethod("BuildSelectableWeaponPool", Private)
                    .Invoke(controller, new object[] { BalanceTestSession.Stage.StartingWeapon });
                Assert.That(pool.Any(w => w.Id.Value == "weapon.matchlock"), Is.True);
                Assert.That(pool.Any(w => w.Id.Value == "weapon.explosive"), Is.True);
                var positions = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Select(e => e.transform.position).ToArray();
                yield return null;
                Assert.That(controller.StageElapsedSeconds, Is.Zero);
                Assert.That(Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Select(e => e.transform.position).ToArray(), Is.EqualTo(positions));
                Assert.That(progression.GrantExperienceToLevel(30), Is.Zero, "Repeated target grant must be idempotent.");
                SaveUnchanged();
            }
        }

        [UnityTest] public IEnumerator TwentyNineSelections_ResumeCombatExtraChoiceWorksAndRestartResets()
        {
            yield return LoadTest(0);
            var controller = Controller;
            var progression = controller.PlayerProgression;
            progression.MultiplyExperienceGain(2f);
            Assert.That(progression.GrantExperienceToLevel(30), Is.Zero);
            var selections = 0;
            while (progression.IsSelecting && selections < 40) { progression.Choose(0); selections++; }
            Assert.That(selections, Is.EqualTo(29));
            Assert.That(progression.PendingLevelUps, Is.Zero);
            Assert.That(progression.IsSelecting, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return new WaitForSeconds(.15f);
            Assert.That(controller.StageElapsedSeconds, Is.GreaterThan(0f));
            // A raw +1 selection remains exactly one level with XP bonuses active.
            Assert.That(progression.GrantExperienceToLevel(31), Is.GreaterThan(0));
            Assert.That(progression.Level, Is.EqualTo(31));
            Assert.That(progression.PendingLevelUps, Is.EqualTo(1));
            Assert.That(Time.timeScale, Is.Zero);
            progression.Choose(0);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            controller.RestartRun();
            while (PrototypeSceneTransition.IsBusy) yield return null;
            Assert.That(Controller.IsBalanceTestStage, Is.True);
            Assert.That(Controller.PlayerProgression.Level, Is.EqualTo(30));
            Assert.That(Controller.PlayerProgression.PendingLevelUps, Is.EqualTo(29));
            Assert.That(Controller.StageElapsedSeconds, Is.Zero);
            SaveUnchanged();
        }

        [UnityTest] public IEnumerator ClearFieldCurrencyCollectiblesAndQuit_DoNotWriteRewardsOrUnlocks()
        {
            yield return LoadTest(3);
            var controller = Controller;
            typeof(CombatPrototypeController).GetMethod("AddFieldCurrency", Private).Invoke(controller, new object[] { 500 });
            Assert.That(controller.RunFieldCurrency, Is.Zero);
            Assert.That((bool)typeof(CombatPrototypeController).GetMethod("TryCollectFieldCollectible", Private).Invoke(controller, new object[] { 0 }), Is.True);
            Assert.That(controller.RunCollectibles, Is.Empty);
            Assert.That(controller.TryBeginMainBossPhase(), Is.True);
            var boss = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Single(e => e.IsMainBoss);
            boss.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 999999f), Time.time + 10);
            Assert.That(controller.Result.IsClear, Is.True);
            Assert.That(controller.HasPendingResultSave, Is.False);
            Assert.That(controller.RunCurrencyReward, Is.Zero);
            Assert.That(controller.TrySaveRunResult(), Is.True);
            Assert.That(controller.PrepareForQuit(), Is.True);
            SaveUnchanged();
            controller.ReturnToFrontend();
            while (PrototypeSceneTransition.IsBusy) yield return null;
            Assert.That(BalanceTestSession.Active, Is.False);
            Assert.That(ProfileSaveService.CreateDefault().Load().SelectedStageIndex, Is.EqualTo(1));
            Assert.That(ProfileSaveService.CreateDefault().Load().IsCharacterUnlocked(3), Is.False);
        }

        [UnityTest] public IEnumerator DefeatReviveAndMenu_PreserveProfileAndDoNotConsumeCurrency()
        {
            yield return LoadTest(0);
            var controller = Controller;
            controller.PlayerHealth.TakeEnvironmentalDamage(999999f, "test.defeat");
            Assert.That(controller.HasPendingRevive, Is.True);
            Assert.That(controller.TryPurchaseRevive(), Is.True);
            Assert.That(controller.PlayerHealth.IsAlive, Is.True);
            SaveUnchanged();
            controller.PlayerHealth.TakeEnvironmentalDamage(999999f, "test.defeat");
            Assert.That(controller.HasRunResult, Is.True);
            Assert.That(controller.Result.IsClear, Is.False);
            Assert.That(controller.RunCurrencyReward, Is.Zero);
            SaveUnchanged();
        }

        [UnityTest] public IEnumerator MenuCanLaunchNavalTestAndReturnToUntouchedOrdinaryStage()
        {
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            Object.FindFirstObjectByType<PrototypeFrontendController>().StartBalanceTest(0, true);
            while (PrototypeSceneTransition.IsBusy) yield return null;
            Assert.That(Controller.IsBalanceTestStage, Is.True);
            Assert.That(Controller.IsNavalStage, Is.True);
            Assert.That(Controller.PlayerProgression.Level, Is.EqualTo(30));
            Assert.That(Controller.PlayerProgression.PendingLevelUps, Is.EqualTo(29));
            Assert.That(Controller.PlayerArsenal.ActiveWeaponCount, Is.EqualTo(3));
            Assert.That(Controller.PlayerProgression.NavalEvolution.Evolved, Is.False);
            Assert.That(Controller.StageElapsedSeconds, Is.Zero);
            SaveUnchanged();
            Controller.ReturnToFrontend();
            while (PrototypeSceneTransition.IsBusy) yield return null;
            Assert.That(BalanceTestSession.Active, Is.False);
            Object.FindFirstObjectByType<PrototypeFrontendController>().StartRun();
            while (PrototypeSceneTransition.IsBusy) yield return null;
            Assert.That(Controller.IsBalanceTestStage, Is.False);
            Assert.That(Controller.IsHistoricalTutorial, Is.True);
            Assert.That(Controller.PlayerProgression.Level, Is.EqualTo(1));
            SaveUnchanged();
        }
    }
}
