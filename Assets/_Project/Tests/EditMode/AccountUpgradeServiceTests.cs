using System;
using System.IO;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Run;
using NUnit.Framework;

namespace Joseon.Core.Tests
{
    public sealed class AccountUpgradeServiceTests
    {
        private string testDirectory;
        private ProfileSaveService saveService;
        private AccountUpgradeService upgradeService;

        [SetUp]
        public void SetUp()
        {
            testDirectory = Path.Combine(Path.GetTempPath(), "JoseonUpgradeTests", Guid.NewGuid().ToString("N"));
            saveService = new ProfileSaveService(Path.Combine(testDirectory, "profile.json"),
                new CollectibleRewardRules { clearOneProbability = 0f, clearTwoProbability = 0f, clearThreeProbability = 0f });
            upgradeService = new AccountUpgradeService(saveService);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
        }

        [Test]
        public void Purchase_DeductsCurrencyIncreasesLevelAndPersists()
        {
            saveService.RecordRun(new RunResult(RunOutcome.Cleared, 600f, 100, 12));

            var purchase = upgradeService.Purchase(AccountUpgradeType.MaxHealth);
            var loaded = saveService.Load();

            Assert.That(purchase.Result, Is.EqualTo(AccountUpgradePurchaseResult.Purchased));
            Assert.That(loaded.MaxHealthUpgradeLevel, Is.EqualTo(1));
            Assert.That(loaded.TemporaryCurrency, Is.EqualTo(59));
        }

        [Test]
        public void Purchase_WithInsufficientCurrency_DoesNotChangeProfile()
        {
            var purchase = upgradeService.Purchase(AccountUpgradeType.AttackPower);
            var loaded = saveService.Load();

            Assert.That(purchase.Result, Is.EqualTo(AccountUpgradePurchaseResult.InsufficientCurrency));
            Assert.That(loaded.AttackPowerUpgradeLevel, Is.Zero);
            Assert.That(loaded.TemporaryCurrency, Is.Zero);
        }

        [Test]
        public void Purchase_StopsAtMaximumLevel()
        {
            for (var i = 0; i < 20; i++)
                saveService.RecordRun(new RunResult(RunOutcome.Cleared, 600f, 500, 20));

            for (var i = 0; i < AccountUpgradeCatalog.MaximumLevel; i++)
                Assert.That(upgradeService.Purchase(AccountUpgradeType.MoveSpeed).Succeeded, Is.True);

            var finalPurchase = upgradeService.Purchase(AccountUpgradeType.MoveSpeed);

            Assert.That(finalPurchase.Result, Is.EqualTo(AccountUpgradePurchaseResult.MaximumLevel));
            Assert.That(saveService.Load().MoveSpeedUpgradeLevel, Is.EqualTo(AccountUpgradeCatalog.MaximumLevel));
        }

        [Test]
        public void Load_VersionOneProfile_MigratesUpgradeFieldsToZero()
        {
            Directory.CreateDirectory(testDirectory);
            File.WriteAllText(saveService.SavePath,
                "{\"schemaVersion\":1,\"temporaryCurrency\":25,\"totalRuns\":2,\"bestLevel\":3}");

            var loaded = saveService.Load();

            Assert.That(loaded.SchemaVersion, Is.EqualTo(ProfileSaveData.CurrentSchemaVersion));
            Assert.That(loaded.TemporaryCurrency, Is.EqualTo(25));
            Assert.That(loaded.MaxHealthUpgradeLevel, Is.Zero);
            Assert.That(loaded.MoveSpeedUpgradeLevel, Is.Zero);
            Assert.That(loaded.AttackPowerUpgradeLevel, Is.Zero);
        }
    }
}
