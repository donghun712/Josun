using System;
using System.IO;
using Joseon.Gameplay.Persistence;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class WeaponCollectionAcquisitionTests
    {
        private string directory;
        private ProfileSaveService service;
        [SetUp] public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "JoseonCollectionAcquisition", Guid.NewGuid().ToString("N"));
            service = new ProfileSaveService(Path.Combine(directory, "profile.json"));
        }
        [TearDown] public void Cleanup() { if (Directory.Exists(directory)) Directory.Delete(directory, true); }

        [Test] public void NewPlayerOwnsOnlySwordCollectionAndItAppliesExactlyOnce()
        {
            var profile = service.Load();
            Assert.That(profile.WeaponCollectibleCount, Is.EqualTo(1)); Assert.That(profile.HasWeaponCollectible("weapon.sword"), Is.True);
            Assert.That(WeaponCollectionCatalog.GetBonus(profile, CollectibleBonusKind.Attack), Is.EqualTo(.01f));
            service.Save(profile); service.Save(service.Load());
            Assert.That(service.Load().WeaponCollectibleCount, Is.EqualTo(1));
        }

        [Test] public void PurchasedCharactersImmediatelyGrantOnlyTheirBaseWeapons()
        {
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":10,\"temporaryCurrency\":500}"); service.Save(profile);
            var characters = new CharacterUnlockService(service);
            Assert.That(characters.UnlockOrSelect(1).Succeeded, Is.True);
            Assert.That(characters.UnlockOrSelect(2).Succeeded, Is.True);
            Assert.That(characters.UnlockOrSelect(3).Succeeded, Is.False);
            profile = service.Load(); Assert.That(profile.WeaponCollectibleCount, Is.EqualTo(3));
            Assert.That(profile.HasWeaponCollectible("weapon.spear"), Is.True); Assert.That(profile.HasWeaponCollectible("weapon.bow"), Is.True);
            Assert.That(profile.HasWeaponCollectible("weapon.matchlock"), Is.False); Assert.That(profile.HasWeaponCollectible("weapon.bow.evolved"), Is.False);
        }

        [Test] public void ExistingUnlockMigrationPreservesTreasuresCurrencyUpgradesAndFutureIds()
        {
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":10,\"temporaryCurrency\":321,\"attackPowerUpgradeLevel\":3,\"unlockedCharacterMask\":15,\"weaponCollectibleIds\":[\"future.weapon\",\"weapon.shield.evolved\"]}");
            profile.TryAwardCollectible(352); service.Save(profile); profile = service.Load();
            Assert.That(profile.WeaponCollectibleCount, Is.EqualTo(5)); Assert.That(profile.CollectibleCount, Is.EqualTo(1));
            Assert.That(profile.TemporaryCurrency, Is.EqualTo(321)); Assert.That(profile.AttackPowerUpgradeLevel, Is.EqualTo(3));
            Assert.That(File.ReadAllText(service.SavePath), Does.Contain("future.weapon"));
        }

        [TestCase("weapon.fire")] [TestCase("weapon.fire.evolved")] [TestCase("weapon.sword.long")]
        [TestCase("weapon.sword.evolved")] [TestCase("weapon.jujakung")] [TestCase("weapon.gonryongpo")]
        public void FiveDistinctRunsCollectExactlyOnceAndRetryOrUpgradeCannotInflateCount(string id)
        {
            for (var run = 1; run <= 5; run++)
            {
                var token = "run-" + run;
                var profile = service.RecordWeaponAcquisition(id, token);
                Assert.That(profile.WeaponAcquisitionCount(id), Is.EqualTo(run));
                for (var retry = 0; retry < 5; retry++) service.RecordWeaponAcquisition(id, token);
                profile = service.Load(); Assert.That(profile.WeaponAcquisitionCount(id), Is.EqualTo(run));
                Assert.That(profile.HasWeaponCollectible(id), Is.EqualTo(run == 5));
            }
            service.RecordWeaponAcquisition(id, "run-6");
            Assert.That(service.Load().WeaponAcquisitionCount(id), Is.EqualTo(5));
            Assert.That(service.Load().WeaponCollectibleCount, Is.EqualTo(2));
        }

        [Test] public void BaseWeaponsInvalidIdsAndNavalWeaponsNeverUseTheFiveRunRule()
        {
            foreach (var id in new[] { "weapon.spear", "weapon.bow", "weapon.matchlock", "weapon.naval.cannon", "weapon.hwacha", "", null })
                for (var run = 0; run < 6; run++) service.RecordWeaponAcquisition(id, "run-" + run);
            var profile = service.Load(); Assert.That(profile.WeaponCollectibleCount, Is.EqualTo(1));
            Assert.That(profile.WeaponAcquisitionCount("weapon.matchlock"), Is.Zero);
        }

        [Test] public void ProgressNormalizationMergesDuplicateEntriesRejectsBlankTokensAndCapsAtFive()
        {
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":11,\"weaponCollectionProgress\":[{\"weaponId\":\"weapon.fire\",\"runIds\":[\"one\",\"one\",\"\",null]},{\"weaponId\":\"weapon.fire\",\"runIds\":[\"two\",\"three\",\"four\",\"five\",\"six\"]},null,{\"weaponId\":\"\",\"runIds\":[\"one\"]}]}");
            service.Save(profile); profile = service.Load(); Assert.That(profile.WeaponAcquisitionCount("weapon.fire"), Is.EqualTo(5));
            Assert.That(profile.HasWeaponCollectible("weapon.fire"), Is.True);
        }

        [Test] public void SeparateWeaponsAdvanceIndependentlyWithinSameRun()
        {
            service.RecordWeaponAcquisition("weapon.fire", "one"); service.RecordWeaponAcquisition("weapon.fire.evolved", "one");
            service.RecordWeaponAcquisition("weapon.shield", "one");
            var profile = service.Load(); Assert.That(profile.WeaponAcquisitionCount("weapon.fire"), Is.EqualTo(1));
            Assert.That(profile.WeaponAcquisitionCount("weapon.fire.evolved"), Is.EqualTo(1));
            Assert.That(profile.WeaponAcquisitionCount("weapon.shield"), Is.EqualTo(1)); Assert.That(profile.WeaponCollectibleCount, Is.EqualTo(1));
        }
    }
}
