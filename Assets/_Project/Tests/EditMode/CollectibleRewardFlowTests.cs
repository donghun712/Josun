using System;
using System.IO;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Pickups;
using Joseon.Gameplay.Run;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class CollectibleRewardFlowTests
    {
        private string directory;
        private string savePath;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "JoseonRewardFlowTests", Guid.NewGuid().ToString("N"));
            savePath = Path.Combine(directory, "profile.json");
        }
        [TearDown]
        public void TearDown() { if (Directory.Exists(directory)) Directory.Delete(directory, true); }

        [Test]
        public void ClearRoll_CanAwardZeroOneTwoOrThree()
        {
            var rules = new CollectibleRewardRules();
            Assert.That(rules.RollClearCount(1f, 0.9f), Is.Zero);
            Assert.That(rules.RollClearCount(1f, 0.2f), Is.EqualTo(1));
            Assert.That(rules.RollClearCount(1f, 0.05f), Is.EqualTo(2));
            Assert.That(rules.RollClearCount(1f, 0.005f), Is.EqualTo(3));
        }

        [Test]
        public void Luck_AffectsFieldAndMultiChestChancesAndStaysBounded()
        {
            var rules = new CollectibleRewardRules();
            Assert.That(rules.ShouldDrop(1f, 0.0015f), Is.False);
            Assert.That(rules.ShouldDrop(2f, 0.0015f), Is.True);
            Assert.That(rules.RollChestCount(1f, 0.30f), Is.EqualTo(1));
            Assert.That(rules.RollChestCount(2f, 0.30f), Is.EqualTo(2));
            Assert.That(rules.RollChestCount(2f, 0.01f), Is.EqualTo(3));
            Assert.That(rules.RollClearCount(100f, 0.49f), Is.GreaterThanOrEqualTo(1));
            Assert.That(rules.RollClearCount(100f, 0.51f), Is.Zero);
            Assert.That(rules.RollClearCount(float.NaN, 0.9f), Is.Zero);
        }

        [TestCase(1f)] [TestCase(1.4f)] [TestCase(2f)] [TestCase(3f)] [TestCase(100f)]
        public void LiveCollectibleRulesHalveEveryRandomRewardCountEvenWithLuck(float luck)
        {
            var previous = new CollectibleRewardRules { fieldDropProbability = .002f, clearOneProbability = .5f,
                clearTwoProbability = .1f, clearThreeProbability = .02f, clearMaximumProbability = 1f };
            var current = CollectibleRewardRules.Active; current.Validate();
            Assert.That(current.fieldDropProbability, Is.EqualTo(.001f));
            Assert.That(current.clearOneProbability, Is.EqualTo(.25f));
            Assert.That(current.clearTwoProbability, Is.EqualTo(.05f));
            Assert.That(current.clearThreeProbability, Is.EqualTo(.01f));
            Assert.That(current.clearMaximumProbability, Is.EqualTo(.5f));
            var oldCounts = new int[4]; var newCounts = new int[4]; const int samples = 20000;
            for (var i = 0; i < samples; i++)
            {
                var roll = (i + .5f) / samples;
                oldCounts[previous.RollClearCount(luck, roll)]++;
                newCounts[current.RollClearCount(luck, roll)]++;
                Assert.That(current.RollChestCount(luck, roll), Is.EqualTo(previous.RollChestCount(luck, roll)), "Equipment chest rewards are unrelated.");
            }
            for (var count = 1; count <= 3; count++) Assert.That(newCounts[count] * 2, Is.EqualTo(oldCounts[count]).Within(2));
            var threshold = .001f * Mathf.Clamp(luck, 1f, 3f);
            Assert.That(current.ShouldDrop(luck, threshold - .000001f), Is.True);
            Assert.That(current.ShouldDrop(luck, threshold + .000001f), Is.False);
            Assert.That(previous.ShouldDrop(luck, threshold * 1.5f), Is.True);
        }

        [Test]
        public void Rules_RejectInvalidProbabilityPolicies()
        {
            Assert.Throws<InvalidOperationException>(() => new CollectibleRewardRules { clearOneProbability = 1f }.Validate());
            Assert.Throws<InvalidOperationException>(() => new CollectibleRewardRules { fieldDropProbability = float.NaN }.Validate());
            Assert.Throws<ArgumentOutOfRangeException>(() => new CollectibleRewardRules().RollIndex(float.NaN));
        }

        [Test]
        public void RandomClearRewards_PersistThreeDistinctRolls()
        {
            var rolls = new[] { 0.005f, 0f, 0.5f, 0.999f };
            var cursor = 0;
            var service = new ProfileSaveService(savePath, new CollectibleRewardRules(), () => rolls[cursor++]);
            var record = service.RecordRun(new RunResult(RunOutcome.Cleared, 600f, 10, 2));
            Assert.That(record.CollectibleRewards.Length, Is.EqualTo(3));
            Assert.That(service.Load().CollectibleCount, Is.EqualTo(3));
            Assert.That(service.Load().HasCollectible(0), Is.True);
            Assert.That(service.Load().HasCollectible(352), Is.True);
        }

        [Test]
        public void FieldRewards_AreDurableBeforeRunEndsAndDuplicatesConvertOnce()
        {
            var service = new ProfileSaveService(savePath);
            Assert.That(service.AwardFieldCollectible(352).Reward.IsNew, Is.True);
            var duplicate = service.AwardFieldCollectible(352);
            Assert.That(duplicate.Reward.IsNew, Is.False);
            Assert.That(duplicate.Reward.Currency, Is.EqualTo(10));
            service.RecordRun(new RunResult(RunOutcome.Defeated, 40f, 0, 1));
            Assert.That(service.Load().HasCollectible(352), Is.True);
            Assert.That(service.Load().CollectibleCount, Is.EqualTo(1));
            Assert.That(service.Load().TemporaryCurrency, Is.EqualTo(12));
        }

        [Test]
        public void ChapterBossReward_GuaranteesRepresentativeAndHandlesOwnedItem()
        {
            var service = new ProfileSaveService(savePath, new CollectibleRewardRules(), () => 0.99f);
            var id = NationalTreasureCatalog.Get(10).id;
            var first = service.RecordRun(new RunResult(RunOutcome.Cleared, 600f, 0, 1), 0, 1f, true, id);
            Assert.That(first.CollectibleRewards.Length, Is.EqualTo(1));
            Assert.That(first.CollectibleRewards[0].Source, Is.EqualTo(CollectibleRewardSource.ChapterBoss));
            Assert.That(first.CollectibleRewards[0].IsNew, Is.True);
            var second = service.RecordRun(new RunResult(RunOutcome.Cleared, 600f, 0, 1), 0, 1f, true, id);
            Assert.That(second.CollectibleRewards[0].Currency, Is.EqualTo(10));
            Assert.That(service.Load().CollectibleCount, Is.EqualTo(1));
        }

        [Test]
        public void InvalidBossRepresentative_DoesNotPartiallySaveRun()
        {
            var service = new ProfileSaveService(savePath, new CollectibleRewardRules(), () => 0.99f);
            Assert.Throws<InvalidDataException>(() => service.RecordRun(new RunResult(RunOutcome.Cleared, 600f, 0, 1), 0, 1f, true, "missing"));
            Assert.That(service.Load().TotalRuns, Is.Zero);
        }

        [Test]
        public void SpecialTreasuresHaveExactlyOneHundredthWeightAndTinyDrawIntervals()
        {
            var rules = new CollectibleRewardRules();
            for (var i = 0; i < 10; i++) Assert.That(CollectibleRewardRules.GetItemWeight(i), Is.EqualTo(.01f));
            for (var i = 10; i < NationalTreasureCatalog.Count; i++) Assert.That(CollectibleRewardRules.GetItemWeight(i), Is.EqualTo(1f));
            Assert.That(rules.RollIndex(.005f / 343.1f), Is.Zero);
            Assert.That(rules.RollIndex(.015f / 343.1f), Is.EqualTo(1));
            Assert.That(rules.RollIndex(.09f / 343.1f), Is.LessThan(10));
            Assert.That(rules.RollIndex(.11f / 343.1f), Is.EqualTo(10));
        }

        [Test]
        public void MissingSpecialTreasuresRemainObtainableAfterOrdinaryCollectionIsComplete()
        {
            var profile = new ProfileSaveData();
            for (var i = 10; i < NationalTreasureCatalog.Count; i++) profile.TryAwardCollectible(i);
            var rules = new CollectibleRewardRules();
            for (var i = 0; i < 10; i++)
            {
                var index = rules.RollIndexForChapter(.5f, 6, profile);
                Assert.That(index, Is.LessThan(10));
                Assert.That(profile.TryAwardCollectible(index), Is.True);
            }
            Assert.That(profile.CollectibleCount, Is.EqualTo(353));
            Assert.That(rules.RollIndexForChapter(.5f, 6, profile), Is.InRange(0, 352));
        }

        [Test]
        public void FixedChapterBossRewardCannotBypassSpecialRarity()
        {
            var service = new ProfileSaveService(savePath, new CollectibleRewardRules(), () => .99f);
            var record = service.RecordRun(new RunResult(RunOutcome.Cleared, 600f, 0, 1), 0, 1f, true,
                NationalTreasureCatalog.Get(0).id, 0);
            Assert.That(record.CollectibleRewards.Length, Is.EqualTo(1));
            Assert.That(NationalTreasureCatalog.Get(record.CollectibleRewards[0].Index).IsSpecial, Is.False);
        }

        [Test]
        public void Pickup_DoesNotReleaseUntilSavedAndCannotCollectTwice()
        {
            var actor = new GameObject("Collectible pickup test");
            try
            {
                var pickup = actor.AddComponent<FieldPickup>();
                var attempts = 0;
                var releases = 0;
                pickup.Initialize(FieldPickupType.Collectible, null, null, 1f, null, null, _ => releases++,
                    index => ++attempts > 1, 352);
                Assert.That(pickup.CollectNow(), Is.False);
                Assert.That(releases, Is.Zero);
                Assert.That(pickup.CollectNow(), Is.True);
                Assert.That(pickup.CollectNow(), Is.False);
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(releases, Is.EqualTo(1));
            }
            finally { UnityEngine.Object.DestroyImmediate(actor); }
        }

        [Test]
        public void CollectionFilter_PreservesOriginalIndicesAndSupportsEmptyResults()
        {
            var profile = new ProfileSaveData();
            profile.TryAwardCollectible(352);
            Assert.That(CollectibleCatalogFilter.Find("", true, profile), Is.EqualTo(new[] { 352 }));
            Assert.That(CollectibleCatalogFilter.Find("숭례문", false, profile), Is.EqualTo(new[] { 0 }));
            Assert.That(CollectibleCatalogFilter.Find("없는수집품검색문자", false, profile), Is.Empty);
            Assert.That(CollectibleCatalogFilter.Find("353", true, profile), Is.EqualTo(new[] { 352 }));
        }
    }
}
