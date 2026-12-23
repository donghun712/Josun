using System;
using System.Collections.Generic;
using System.IO;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class NationalTreasureCollectionTests
    {
        private string testDirectory;
        private ProfileSaveService service;

        [SetUp]
        public void SetUp()
        {
            testDirectory = Path.Combine(Path.GetTempPath(), "JoseonTreasureTests", Guid.NewGuid().ToString("N"));
            service = new ProfileSaveService(Path.Combine(testDirectory, "profile.json"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
        }

        [Test]
        public void Catalog_Contains353UniqueTextOnlyOfficialReferences()
        {
            Assert.That(NationalTreasureCatalog.Count, Is.EqualTo(353));
            Assert.That(NationalTreasureCatalog.OfficialRecordCount, Is.EqualTo(369));
            var ids = new HashSet<string>();
            for (var i = 0; i < NationalTreasureCatalog.Count; i++)
            {
                var definition = NationalTreasureCatalog.Get(i);
                Assert.That(ids.Add(definition.id), Is.True);
                Assert.That(definition.officialName, Is.Not.Empty);
                Assert.That(definition.sourceUrl, Does.StartWith("https://www.heritage.go.kr/"));
            }
            var json = Resources.Load<TextAsset>("Collectibles/NationalTreasureCatalog").text;
            Assert.That(json, Does.Contain("\"includesImages\": false"));
            Assert.That(json, Does.Not.Contain("imageUrl"));
        }

        [Test]
        public void DisplayNames_UseSourceDesignationAndOfficialNameRatherThanTemporarySlot()
        {
            Assert.That(NationalTreasureCatalog.Get(0).DisplayName, Is.EqualTo("국보 제1호 · 서울 숭례문"));
            for (var i = 0; i < NationalTreasureCatalog.Count; i++)
            {
                var item = NationalTreasureCatalog.Get(i);
                Assert.That(item.DesignationNumber, Is.Not.Empty);
                Assert.That(item.DisplayName, Does.StartWith("국보 제"));
                Assert.That(item.DisplayName, Does.Contain(item.officialName.Trim()));
                Assert.That(item.DisplayName, Does.Not.Contain("임시"));
            }
            Assert.That(NationalTreasureCatalog.TryGetIndex("heritage.1111101480200", out var subIndex), Is.True);
            Assert.That(NationalTreasureCatalog.Get(subIndex).DisplayName,
                Is.EqualTo("국보 제148-2호 · 십칠사찬고금통요 권17"));
            Assert.That(CollectibleCatalogFilter.Find("국보 제148-2호", false, null), Does.Contain(subIndex));
            Assert.That(CollectibleCatalogFilter.Find("국보 제1호", false, null), Does.Contain(0));
        }

        [Test]
        public void AcquisitionAndDuplicateLabels_AcceptFullNationalTreasureDisplayName()
        {
            var name = NationalTreasureCatalog.Get(0).DisplayName;
            var acquired = PrototypeLocalization.Format("reward.new_collectible", "{0} 획득 · 즉시 저장", name);
            var duplicate = PrototypeLocalization.Format("reward.duplicate_collectible", "{0} 중복 · 재화 +{1}", name, 10);
            Assert.That(acquired, Does.Contain(name));
            Assert.That(duplicate, Does.Contain(name).And.Contain("10"));
            Assert.That(acquired, Does.Not.Contain("임시 수집품"));
        }

        [Test]
        public void Pages_CoverEverySlotExactlyOnceIncludingLastPage()
        {
            var count = NationalTreasureCatalog.Count;
            var seen = new HashSet<int>();
            Assert.That(CollectiblePageLayout.PageCount(count), Is.EqualTo(30));
            for (var page = 0; page < CollectiblePageLayout.PageCount(count); page++)
                for (var i = CollectiblePageLayout.StartIndex(page, count); i < CollectiblePageLayout.EndExclusive(page, count); i++)
                    Assert.That(seen.Add(i), Is.True);
            Assert.That(seen.Count, Is.EqualTo(count));
            Assert.That(CollectiblePageLayout.EndExclusive(29, count) - CollectiblePageLayout.StartIndex(29, count), Is.EqualTo(5));
            Assert.That(CollectiblePageLayout.ClampPage(-1, count), Is.Zero);
            Assert.That(CollectiblePageLayout.ClampPage(100, count), Is.EqualTo(29));
        }

        [Test]
        public void Save_SeparatesSlotsAboveBitMaskBoundaryAndRejectsDuplicateAwards()
        {
            var profile = new ProfileSaveData();
            foreach (var index in new[] { 0, 31, 32, 352 }) Assert.That(profile.TryAwardCollectible(index), Is.True);
            Assert.That(profile.TryAwardCollectible(32), Is.False);
            Assert.That(profile.TryAwardCollectible(353), Is.False);
            service.Save(profile);
            var loaded = service.Load();
            foreach (var index in new[] { 0, 31, 32, 352 }) Assert.That(loaded.HasCollectible(index), Is.True);
            Assert.That(loaded.HasCollectible(1), Is.False);
            Assert.That(loaded.CollectibleCount, Is.EqualTo(4));
        }

        [Test]
        public void LegacyVersionSix_MigratesThreeOriginalSlotsWithoutResettingProfile()
        {
            Directory.CreateDirectory(testDirectory);
            File.WriteAllText(service.SavePath, "{\"schemaVersion\":6,\"temporaryCurrency\":123,\"collectibleMask\":5}");
            var loaded = service.Load();
            Assert.That(loaded.SchemaVersion, Is.EqualTo(ProfileSaveData.CurrentSchemaVersion));
            Assert.That(loaded.HasCollectible(0), Is.True);
            Assert.That(loaded.HasCollectible(1), Is.False);
            Assert.That(loaded.HasCollectible(2), Is.True);
            Assert.That(loaded.CollectibleCount, Is.EqualTo(2));
            Assert.That(loaded.TemporaryCurrency, Is.EqualTo(123));
            service.Save(loaded);
            Assert.That(service.Load().CollectibleCount, Is.EqualTo(2));
        }

        [Test]
        public void Save_UsesStableIdsRatherThanArrayPositionAndPreservesUnknownIds()
        {
            var id = NationalTreasureCatalog.Get(352).id;
            Directory.CreateDirectory(testDirectory);
            File.WriteAllText(service.SavePath, "{\"schemaVersion\":7,\"collectibleIds\":[\"future.item\",\"" + id + "\",\"" + id + "\",\"\"]}");
            var loaded = service.Load();
            Assert.That(loaded.CollectibleCount, Is.EqualTo(1));
            Assert.That(loaded.HasCollectible(352), Is.True);
            Assert.That(loaded.HasCollectible(0), Is.False);
            service.Save(loaded);
            Assert.That(File.ReadAllText(service.SavePath), Does.Contain("future.item"));
            Assert.That(service.Load().CollectibleCount, Is.EqualTo(1));
        }

        [Test]
        public void CollectionBonuses_AreUniqueAndAllSixStatsAccumulateFully()
        {
            var profile = new ProfileSaveData();
            profile.TryAwardCollectible(0);
            profile.TryAwardCollectible(0);
            Assert.That(TemporaryCollectibleCatalog.GetAttackMultiplier(profile), Is.EqualTo(1f));
            Assert.That(TemporaryCollectibleCatalog.GetExperienceMultiplier(profile), Is.EqualTo(1.01f).Within(.00001f));
            for (var i = 1; i < NationalTreasureCatalog.Count; i++) profile.TryAwardCollectible(i);
            Assert.That(TemporaryCollectibleCatalog.GetAttackMultiplier(profile), Is.EqualTo(1.069f).Within(.00001f));
            Assert.That(TemporaryCollectibleCatalog.GetHealthMultiplier(profile), Is.EqualTo(1.069f).Within(.00001f));
            Assert.That(TemporaryCollectibleCatalog.GetDamageTakenMultiplier(profile), Is.EqualTo(.931f).Within(.00001f));
            Assert.That(TemporaryCollectibleCatalog.GetMoveMultiplier(profile), Is.EqualTo(1.068f).Within(.00001f));
            Assert.That(TemporaryCollectibleCatalog.GetLuckMultiplier(profile), Is.EqualTo(1.068f).Within(.00001f));
            Assert.That(TemporaryCollectibleCatalog.GetExperienceMultiplier(profile), Is.EqualTo(1.1f).Within(.00001f));
        }

        [Test]
        public void BonusesFollowDesignationOrderWithTenSpecialExperienceItems()
        {
            var ordinary = 0; var special = 0;
            var cycle = new[] { 0, 1, 3, 2, 4 };
            for (var i = 0; i < NationalTreasureCatalog.Count; i++)
            {
                var item = NationalTreasureCatalog.Get(i);
                Assert.That(item.bonusKind, Is.EqualTo(item.IsSpecial ? 5 : cycle[ordinary++ % 5]));
                Assert.That(item.bonus, Is.EqualTo(item.IsSpecial ? .01f : .001f));
                if (item.IsSpecial) special++;
            }
            Assert.That(special, Is.EqualTo(10));
            Assert.That(ordinary, Is.EqualTo(343));
        }
    }
}
