using System;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Run;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Core.Tests
{
    public sealed class WeaponCollectionTests
    {
        private string directory;
        private ProfileSaveService service;
        [SetUp] public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "JoseonWeaponCollection", Guid.NewGuid().ToString("N"));
            service = new ProfileSaveService(Path.Combine(directory, "profile.json"));
        }
        [TearDown] public void Cleanup() { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
        private static WeaponCollectibleDefinition Entry(string id)
        { Assert.That(WeaponCollectionCatalog.TryGetIndex(id, out var index), Is.True); return WeaponCollectionCatalog.Get(index); }

        [Test] public void AllElevenBaseAndThirteenEvolvedWeaponsHaveDistinctCollectionSlotsAndExistingIcons()
        {
            var weapons = AssetDatabase.FindAssets("t:WeaponData", new[] { "Assets/_Project/Data/Prototype" })
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            var entries = Enumerable.Range(0, WeaponCollectionCatalog.Count).Select(WeaponCollectionCatalog.Get).ToArray();
            Assert.That(entries.Length, Is.EqualTo(24)); Assert.That(entries.Count(e => !e.isEvolved), Is.EqualTo(11));
            Assert.That(entries.Count(e => e.isEvolved), Is.EqualTo(13));
            CollectionAssert.AreEquivalent(weapons.Select(w => w.RawId), entries.Select(e => e.id));
            foreach (var entry in entries)
            {
                Assert.That(entry.DisplayName, Is.Not.Empty.And.Not.Contains("임시"));
                Assert.That(entry.bonusKinds.Distinct().Count(), Is.EqualTo(entry.bonusKinds.Length));
                Assert.That(entry.relatedPassiveIds, Is.Not.Empty); Assert.That(PrototypeItemIcons.Get(entry.iconId), Is.Not.Null);
                Assert.That(CollectionBonusCatalog.WeaponEffect(entry), Does.Contain("+1%"));
            }
        }
        [TestCase("weapon.sword", CollectibleBonusKind.Attack)]
        [TestCase("weapon.sword.long", CollectibleBonusKind.Attack)]
        [TestCase("weapon.sword.evolved", CollectibleBonusKind.Attack)]
        [TestCase("weapon.spear", CollectibleBonusKind.Area)]
        [TestCase("weapon.spear.evolved", CollectibleBonusKind.Area)]
        [TestCase("weapon.bow", CollectibleBonusKind.AttackSpeed)]
        [TestCase("weapon.bow.evolved", CollectibleBonusKind.AttackSpeed)]
        [TestCase("weapon.jujakung", CollectibleBonusKind.AttackSpeed)]
        [TestCase("weapon.matchlock", CollectibleBonusKind.MoveSpeed)]
        [TestCase("weapon.matchlock.evolved", CollectibleBonusKind.MoveSpeed)]
        [TestCase("weapon.coins", CollectibleBonusKind.Experience)]
        [TestCase("weapon.coins.evolved", CollectibleBonusKind.Experience)]
        [TestCase("weapon.fire", CollectibleBonusKind.Duration)]
        [TestCase("weapon.fire.evolved", CollectibleBonusKind.Duration)]
        [TestCase("weapon.explosive", CollectibleBonusKind.Attack)]
        [TestCase("weapon.explosive.evolved", CollectibleBonusKind.Attack)]
        [TestCase("weapon.shield", CollectibleBonusKind.Defense)]
        [TestCase("weapon.shield.evolved", CollectibleBonusKind.Defense)]
        public void EachWeaponAddsExactlyOnePercentOfItsEvolutionStatOnlyOnce(string id, CollectibleBonusKind kind)
        {
            Assert.That(Entry(id).bonusKinds, Does.Contain((int)kind)); var profile = new ProfileSaveData();
            Assert.That(WeaponCollectionCatalog.GetBonus(profile, kind), Is.Zero);
            Assert.That(profile.TryAwardWeaponCollectible(id), Is.True); Assert.That(profile.TryAwardWeaponCollectible(id), Is.False);
            Assert.That(profile.WeaponCollectibleCount, Is.EqualTo(1)); Assert.That(profile.CollectibleCount, Is.Zero);
            Assert.That(WeaponCollectionCatalog.GetBonus(profile, kind), Is.EqualTo(.01f));
        }
        [Test] public void AdditionalEvolutionPassiveAddsOnePercentAndFusionIngredientDoesNotInventAnotherStat()
        {
            CollectionAssert.AreEquivalent(new[] { (int)CollectibleBonusKind.Attack, (int)CollectibleBonusKind.Luck }, Entry("weapon.sword.evolved").bonusKinds);
            CollectionAssert.AreEquivalent(new[] { (int)CollectibleBonusKind.Attack, (int)CollectibleBonusKind.Luck }, Entry("weapon.sword").bonusKinds);
            CollectionAssert.AreEquivalent(new[] { (int)CollectibleBonusKind.AttackSpeed }, Entry("weapon.jujakung").bonusKinds);
        }
        [Test] public void VersionEightProfilesReceiveUnlockedCharacterWeaponsWithoutResettingTreasuresOrUpgrades()
        {
            var profile = new ProfileSaveData(); Assert.That(profile.WeaponCollectibleCount, Is.Zero);
            var old = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":8,\"temporaryCurrency\":321,\"attackPowerUpgradeLevel\":3,\"unlockedCharacterMask\":15,\"collectibleIds\":[\"" + NationalTreasureCatalog.Get(0).id + "\"]}");
            service.Save(old); var loaded = service.Load();
            Assert.That(loaded.SchemaVersion, Is.EqualTo(ProfileSaveData.CurrentSchemaVersion)); Assert.That(loaded.WeaponCollectibleCount, Is.EqualTo(4));
            Assert.That(loaded.TemporaryCurrency, Is.EqualTo(321)); Assert.That(loaded.AttackPowerUpgradeLevel, Is.EqualTo(3));
            Assert.That(loaded.HasCollectible(0), Is.True); Assert.That(loaded.IsCharacterUnlocked(3), Is.True);
            for (var i = 0; i < WeaponCollectionCatalog.Count; i++)
                Assert.That(loaded.HasWeaponCollectible(i), Is.EqualTo(WeaponCollectionRules.CharacterIndex(WeaponCollectionCatalog.Get(i).id) >= 0));
        }
        [Test] public void AwardAndReloadUseSeparateStableIdsPreserveFutureIdsAndRejectDuplicatesAndInvalidWeapons()
        {
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":9,\"weaponCollectibleIds\":[\"future.weapon\",\"weapon.bow\",\"weapon.bow\",\"\"],\"temporaryCurrency\":91}");
            profile.TryAwardCollectible(352); service.Save(profile);
            Assert.That(service.AwardWeaponCollectible("weapon.shield.evolved"), Is.True);
            Assert.That(service.AwardWeaponCollectible("weapon.shield.evolved"), Is.False);
            Assert.That(service.AwardWeaponCollectible("weapon.hwacha"), Is.False); Assert.That(service.AwardWeaponCollectible(null), Is.False);
            var loaded = service.Load(); Assert.That(loaded.WeaponCollectibleCount, Is.EqualTo(3)); Assert.That(loaded.CollectibleCount, Is.EqualTo(1));
            Assert.That(loaded.TotalCollectibleCount, Is.EqualTo(4)); Assert.That(loaded.HasWeaponCollectible("weapon.bow"), Is.True);
            Assert.That(loaded.HasCollectible(352), Is.True); Assert.That(loaded.TemporaryCurrency, Is.EqualTo(91));
            Assert.That(File.ReadAllText(service.SavePath), Does.Contain("future.weapon"));
        }
        [Test] public void ExistingTreasureRewardsAndRunRecordingDoNotAwardNonStarterWeaponCollections()
        {
            service.AwardFieldCollectible(0); service.RecordRun(new RunResult(RunOutcome.Defeated, 130, 100, 8));
            var profile = service.Load(); Assert.That(profile.WeaponCollectibleCount, Is.EqualTo(1)); Assert.That(profile.HasCollectible(0), Is.True);
        }
        [Test] public void AllWeaponsAccumulateAdditivelyAlongsideExistingTreasureBonuses()
        {
            var profile = new ProfileSaveData(); for (var i = 0; i < WeaponCollectionCatalog.Count; i++) profile.TryAwardWeaponCollectible(WeaponCollectionCatalog.Get(i).id);
            Assert.That(WeaponCollectionCatalog.GetBonus(profile, CollectibleBonusKind.Attack), Is.EqualTo(.05f).Within(.00001f));
            Assert.That(WeaponCollectionCatalog.GetBonus(profile, CollectibleBonusKind.AttackSpeed), Is.EqualTo(.03f).Within(.00001f));
            Assert.That(WeaponCollectionCatalog.GetBonus(profile, CollectibleBonusKind.Defense), Is.EqualTo(.04f).Within(.00001f));
            Assert.That(WeaponCollectionCatalog.GetBonus(profile, CollectibleBonusKind.Luck), Is.EqualTo(.04f).Within(.00001f));
            foreach (var kind in new[] { CollectibleBonusKind.ProjectileSpeed, CollectibleBonusKind.Area, CollectibleBonusKind.Duration, CollectibleBonusKind.MoveSpeed, CollectibleBonusKind.Experience })
                Assert.That(WeaponCollectionCatalog.GetBonus(profile, kind), Is.EqualTo(.02f).Within(.00001f));
            for (var i = 0; i < NationalTreasureCatalog.Count; i++) profile.TryAwardCollectible(i);
            Assert.That(profile.TotalCollectibleCount, Is.EqualTo(377));
            Assert.That(TemporaryCollectibleCatalog.GetAttackMultiplier(profile), Is.EqualTo(1.119f).Within(.00001f));
            Assert.That(TemporaryCollectibleCatalog.GetMoveMultiplier(profile), Is.EqualTo(1.088f).Within(.00001f));
            Assert.That(TemporaryCollectibleCatalog.GetDamageTakenMultiplier(profile), Is.EqualTo(.891f).Within(.00001f));
            Assert.That(TemporaryCollectibleCatalog.GetExperienceMultiplier(profile), Is.EqualTo(1.12f).Within(.00001f));
        }
        [Test] public void SearchOwnedFilterAndPaginationNeverTreatNationalTreasureAsWeapon()
        {
            var profile = new ProfileSaveData(); profile.TryAwardCollectible(0);
            Assert.That(WeaponCollectionCatalog.Find("", true, profile), Is.Empty); Assert.That(WeaponCollectionCatalog.Find("", false, profile).Length, Is.EqualTo(24));
            profile.TryAwardWeaponCollectible("weapon.shield.evolved"); Assert.That(WeaponCollectionCatalog.TryGetIndex("weapon.shield.evolved", out var index), Is.True);
            CollectionAssert.AreEqual(new[] { index }, WeaponCollectionCatalog.Find("shield", true, profile));
            Assert.That(WeaponCollectionCatalog.Find("숭례문", false, profile), Is.Empty);
            Assert.That(CollectiblePageLayout.PageCount(WeaponCollectionCatalog.Count), Is.EqualTo(2));
            Assert.That(CollectiblePageLayout.EndExclusive(1, WeaponCollectionCatalog.Count) - CollectiblePageLayout.StartIndex(1, WeaponCollectionCatalog.Count), Is.EqualTo(12));
        }
        [Test] public void BothLanguagesContainWeaponTabsPendingAcquisitionAndAllCollectionStatNames()
        {
            foreach (var language in new[] { "ko", "en" })
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_" + language + ".asset");
                foreach (var key in new[] { "frontend.collection_weapons", "frontend.collection_treasures", "frontend.weapon_collection_header", "frontend.weapon_collection_pending", "collectible.stat.attack_speed", "collectible.stat.area", "collectible.stat.duration" })
                    Assert.That(table.GetEntry(key).Value, Is.Not.Empty, key);
                for (var i = 0; i < WeaponCollectionCatalog.Count; i++) Assert.That(table.GetEntry(WeaponCollectionCatalog.Get(i).nameLocalizationKey).Value, Is.Not.Empty);
            }
        }
    }
}
