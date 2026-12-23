using System;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Run;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class CampaignMetaExpansionTests
    {
        private string directory;
        private ProfileSaveService service;
        [SetUp] public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "JoseonCampaignTests", Guid.NewGuid().ToString("N"));
            service = new ProfileSaveService(Path.Combine(directory, "profile.json"),
                new CollectibleRewardRules { clearOneProbability = 0f, clearTwoProbability = 0f, clearThreeProbability = 0f });
        }
        [TearDown] public void TearDown() { if (Directory.Exists(directory)) Directory.Delete(directory, true); }

        [Test] public void OldVersionSeven_PreservesCurrencyUpgradesCollectiblesAndLegacyGunner()
        {
            var id = NationalTreasureCatalog.Get(352).id;
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":7,\"temporaryCurrency\":75,\"maxHealthUpgradeLevel\":3,\"attackPowerUpgradeLevel\":2,\"unlockedCharacterMask\":15,\"collectibleIds\":[\"" + id + "\"]}");
            service.Save(profile);
            var loaded = service.Load();
            Assert.That(loaded.SchemaVersion, Is.EqualTo(ProfileSaveData.CurrentSchemaVersion));
            Assert.That(loaded.TemporaryCurrency, Is.EqualTo(75));
            Assert.That(loaded.MaxHealthUpgradeLevel, Is.EqualTo(3));
            Assert.That(loaded.AttackPowerUpgradeLevel, Is.EqualTo(2));
            Assert.That(loaded.GetUpgradeLevel(AccountUpgradeType.Luck), Is.Zero);
            Assert.That(loaded.HasCollectible(352), Is.True);
            Assert.That(loaded.IsCharacterUnlocked(3), Is.True);
        }

        [Test] public void EightAccountCategories_PersistAndStopAtTenLevels()
        {
            service.RecordRun(new RunResult(RunOutcome.Defeated, 1f, 0, 1), 20000);
            var upgrades = new AccountUpgradeService(service);
            for (var category = 0; category < AccountUpgradeCatalog.Count; category++)
            {
                for (var level = 0; level < 10; level++) Assert.That(upgrades.Purchase((AccountUpgradeType)category).Succeeded, Is.True);
                Assert.That(upgrades.Purchase((AccountUpgradeType)category).Result, Is.EqualTo(AccountUpgradePurchaseResult.MaximumLevel));
                Assert.That(service.Load().GetUpgradeLevel((AccountUpgradeType)category), Is.EqualTo(10));
            }
        }

        [Test] public void StageCatalog_HasThirtyCampaignStagesWithUniqueStableIds()
        {
            Assert.That(TemporaryStageCatalog.Count, Is.EqualTo(32));
            var ids = Enumerable.Range(0, TemporaryStageCatalog.Count).Select(TemporaryStageCatalog.Id).ToArray();
            Assert.That(ids.Distinct().Count(), Is.EqualTo(32));
            Assert.That(TemporaryStageCatalog.Id(2), Is.EqualTo("stage.chapter01.01"));
            Assert.That(TemporaryStageCatalog.Chapter(31), Is.EqualTo(6));
            Assert.That(TemporaryStageCatalog.StageNumber(31), Is.EqualTo(5));
        }

        [Test] public void LockedStage_CannotSelectOrSaveAnOutOfOrderClear()
        {
            Assert.Throws<InvalidOperationException>(() => new StageSelectionService(service).Select(3));
            Assert.Throws<InvalidOperationException>(() => service.RecordRun(new RunResult(RunOutcome.Cleared, 600f, 0, 1), stageIndex: 3));
            Assert.That(service.Load().TotalRuns, Is.Zero);
        }

        [Test] public void AllThirtyClears_UnlockNextStageAndGunnerAtChapterFourEntry()
        {
            for (var index = 2; index < TemporaryStageCatalog.Count; index++)
            {
                Assert.That(service.Load().IsStageUnlocked(index), Is.True);
                var record = service.RecordRun(new RunResult(RunOutcome.Cleared, 600f, 0, 1), stageIndex: index);
                Assert.That(record.Profile.HasStageCleared(index), Is.True);
                Assert.That(record.Profile.IsCharacterUnlocked(3), Is.EqualTo(index >= 16));
            }
            Assert.That(service.Load().TotalClears, Is.EqualTo(30));
        }

        [Test] public void Defeat_DoesNotUnlockNextStageOrGunner()
        {
            service.RecordRun(new RunResult(RunOutcome.Defeated, 20f, 0, 1), stageIndex: 2);
            Assert.That(service.Load().IsStageUnlocked(3), Is.False);
            Assert.That(service.Load().HasStageCleared(2), Is.False);
        }

        [Test] public void NewGunner_IsProgressionLockedEvenWithEnoughCurrency()
        {
            service.RecordRun(new RunResult(RunOutcome.Defeated, 1f, 0, 1), 500);
            var before = service.Load().TemporaryCurrency;
            Assert.That(new CharacterUnlockService(service).UnlockOrSelect(3).Result, Is.EqualTo(CharacterSelectionResult.ProgressionLocked));
            Assert.That(service.Load().TemporaryCurrency, Is.EqualTo(before));
        }

        [Test] public void RevivalPurchase_RequiresCurrencyAndSavesBeforeReturningSuccess()
        {
            var revival = new RevivalPurchaseService(service);
            Assert.That(revival.TryPurchase(out _), Is.False);
            service.RecordRun(new RunResult(RunOutcome.Defeated, 1f, 0, 1), 98);
            Assert.That(revival.TryPurchase(out var profile), Is.True);
            Assert.That(profile.TemporaryCurrency, Is.EqualTo(50));
            Assert.That(service.Load().TemporaryCurrency, Is.EqualTo(50));
        }

        [Test] public void FailedRevivalSave_DoesNotChangeDurableCurrency()
        {
            service.RecordRun(new RunResult(RunOutcome.Defeated, 1f, 0, 1), 98);
            Directory.CreateDirectory(service.SavePath + ".tmp");
            Assert.Catch<Exception>(() => new RevivalPurchaseService(service).TryPurchase(out _));
            Assert.That(service.Load().TemporaryCurrency, Is.EqualTo(100));
            Directory.Delete(service.SavePath + ".tmp");
            Assert.That(new RevivalPurchaseService(service).TryPurchase(out _), Is.True);
            Assert.That(service.Load().TemporaryCurrency, Is.EqualTo(50));
        }

        [Test] public void ChapterCollectionPools_CoverAll353SlotsWithoutOverlap()
        {
            var rules = new CollectibleRewardRules();
            var expectedStart = 0;
            for (var chapter = 1; chapter <= 6; chapter++)
            {
                var first = rules.RollIndexForChapter(0f, chapter);
                var last = rules.RollIndexForChapter(1f, chapter);
                Assert.That(first, Is.EqualTo(expectedStart));
                Assert.That(last, Is.GreaterThanOrEqualTo(first));
                expectedStart = last + 1;
            }
            Assert.That(expectedStart, Is.EqualTo(353));
            Assert.Throws<ArgumentOutOfRangeException>(() => rules.RollIndexForChapter(0f, 7));
        }

        [TestCase(1, 4, 0)] [TestCase(1, 5, 1)] [TestCase(4, 15, 3)]
        [TestCase(5, 9, 0)] [TestCase(5, 10, 1)] [TestCase(10, 10, 0)]
        public void GrowthMilestones_DoNotSkipOrRepeat(int previous, int current, int expected) =>
            Assert.That(CharacterGrowthSchedule.NewMilestones(previous, current), Is.EqualTo(expected));

        [Test] public void GrowthSchedule_RejectsBackwardsLevels() =>
            Assert.Throws<ArgumentOutOfRangeException>(() => CharacterGrowthSchedule.NewMilestones(10, 9));

        [Test] public void GeneratedCampaignAssets_AreConfiguredAndOnlyStageFiveGuaranteesRewards()
        {
            for (var chapter = 1; chapter <= 6; chapter++)
                for (var stage = 1; stage <= 5; stage++)
                {
                    var data = UnityEditor.AssetDatabase.LoadAssetAtPath<Joseon.Gameplay.Data.PrototypeStageData>(
                        $"Assets/_Project/Data/Prototype/Stage_Chapter{chapter:00}_{stage:00}.asset");
                    Assert.That(data, Is.Not.Null);
                    Assert.That(data.IsConfigured, Is.True);
                    Assert.That(data.ChapterBossReward, Is.EqualTo(stage == 5));
                    Assert.That(data.Wave.SecondMiniBossEvent.IsConfigured, Is.True);
                    Assert.That(data.Wave.Segments.All(wave => wave.MaximumAliveEnemies <= 120), Is.True);
                    if (stage == 5) Assert.That(NationalTreasureCatalog.ContainsId(data.RepresentativeCollectibleId), Is.True);
                }
        }
    }
}
