using System;
using System.IO;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Run;
using NUnit.Framework;

namespace Joseon.Core.Tests
{
    public sealed class ProfileSaveServiceTests
    {
        private string testDirectory;
        private ProfileSaveService service;

        [SetUp]
        public void SetUp()
        {
            testDirectory = Path.Combine(Path.GetTempPath(), "JoseonTests", Guid.NewGuid().ToString("N"));
            service = new ProfileSaveService(Path.Combine(testDirectory, "profile.json"),
                new CollectibleRewardRules { clearOneProbability = 0f, clearTwoProbability = 0f, clearThreeProbability = 0f });
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
        }

        [Test]
        public void Load_MissingFile_ReturnsFreshProfile()
        {
            var profile = service.Load();

            Assert.That(profile.SchemaVersion, Is.EqualTo(ProfileSaveData.CurrentSchemaVersion));
            Assert.That(profile.TemporaryCurrency, Is.Zero);
            Assert.That(profile.TotalRuns, Is.Zero);
            Assert.That(profile.BestLevel, Is.EqualTo(1));
            Assert.That(profile.SparseDamageNumbers, Is.True);
        }

        [TestCase("", true)]
        [TestCase(",\"sparseDamageNumbers\":false", false)]
        [TestCase(",\"sparseDamageNumbers\":true", true)]
        public void NumberDensityPreservesStoredValueAndDefaultsMissingValue(string field, bool expected)
        {
            Directory.CreateDirectory(testDirectory);
            File.WriteAllText(service.SavePath, "{\"schemaVersion\":11,\"temporaryCurrency\":47" + field + "}");
            var profile = service.Load();
            Assert.That(profile.SparseDamageNumbers, Is.EqualTo(expected));
            service.Save(profile);
            Assert.That(service.Load().SparseDamageNumbers, Is.EqualTo(expected));
            Assert.That(service.Load().TemporaryCurrency, Is.EqualTo(47));
        }

        [Test]
        public void RecordRun_PersistsCurrencyAndCareerSummary()
        {
            var result = new RunResult(RunOutcome.Cleared, 600f, 100, 12);

            var record = service.RecordRun(result);
            var loaded = service.Load();

            Assert.That(record.CurrencyReward, Is.EqualTo(69));
            Assert.That(loaded.TemporaryCurrency, Is.EqualTo(69));
            Assert.That(loaded.TotalRuns, Is.EqualTo(1));
            Assert.That(loaded.TotalClears, Is.EqualTo(1));
            Assert.That(loaded.BestKills, Is.EqualTo(100));
            Assert.That(loaded.BestLevel, Is.EqualTo(12));
            Assert.That(loaded.LongestSurvivalSeconds, Is.EqualTo(600f));
        }

        [Test]
        public void RecordRun_AddsFieldCurrencyToSavedReward()
        {
            var result = new RunResult(RunOutcome.Defeated, 30f, 0, 1);

            var record = service.RecordRun(result, 7);

            Assert.That(record.CurrencyReward, Is.EqualTo(9));
            Assert.That(service.Load().TemporaryCurrency, Is.EqualTo(9));
        }

        [Test]
        public void Load_CorruptFile_PreservesBackupAndRecoversDefaults()
        {
            Directory.CreateDirectory(testDirectory);
            File.WriteAllText(service.SavePath, "{ not valid json");

            var profile = service.Load();

            Assert.That(profile.TotalRuns, Is.Zero);
            Assert.That(File.Exists(service.CorruptBackupPath), Is.True);
        }

        [Test]
        public void RecordRun_OnlyReplacesPersonalBestsWithHigherValues()
        {
            service.RecordRun(new RunResult(RunOutcome.Cleared, 600f, 100, 12));
            service.RecordRun(new RunResult(RunOutcome.Defeated, 120f, 20, 4));

            var loaded = service.Load();

            Assert.That(loaded.TotalRuns, Is.EqualTo(2));
            Assert.That(loaded.TotalClears, Is.EqualTo(1));
            Assert.That(loaded.BestKills, Is.EqualTo(100));
            Assert.That(loaded.BestLevel, Is.EqualTo(12));
            Assert.That(loaded.LongestSurvivalSeconds, Is.EqualTo(600f));
        }
    }
}
