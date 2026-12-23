using System;
using System.IO;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Run;
using NUnit.Framework;

namespace Joseon.Core.Tests
{
    public sealed class MetaProgressionTests
    {
        private string testDirectory;
        private ProfileSaveService saveService;

        [SetUp]
        public void SetUp()
        {
            testDirectory = Path.Combine(Path.GetTempPath(), "JoseonMetaTests", Guid.NewGuid().ToString("N"));
            saveService = new ProfileSaveService(Path.Combine(testDirectory, "profile.json"),
                new CollectibleRewardRules { clearOneProbability = 0f, clearTwoProbability = 0f, clearThreeProbability = 0f });
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
        }

        [Test]
        public void CharacterUnlock_DeductsCurrencyAndPersistsSelection()
        {
            saveService.RecordRun(new RunResult(RunOutcome.Cleared, 600f, 100, 12));
            var service = new CharacterUnlockService(saveService);

            var result = service.UnlockOrSelect(1);
            var loaded = saveService.Load();

            Assert.That(result.Result, Is.EqualTo(CharacterSelectionResult.UnlockedAndSelected));
            Assert.That(loaded.IsCharacterUnlocked(1), Is.True);
            Assert.That(loaded.SelectedCharacterIndex, Is.EqualTo(1));
            Assert.That(loaded.TemporaryCurrency, Is.EqualTo(19));
        }

        [Test]
        public void CharacterUnlock_RejectsUnaffordableCharacter()
        {
            var result = new CharacterUnlockService(saveService).UnlockOrSelect(3);

            Assert.That(result.Result, Is.EqualTo(CharacterSelectionResult.ProgressionLocked));
            Assert.That(saveService.Load().IsCharacterUnlocked(3), Is.False);
        }

        [Test]
        public void FieldRewards_UnlockEachTemporaryCollectibleOnlyOnce()
        {
            for (var i = 0; i < TemporaryCollectibleCatalog.Count; i++) saveService.AwardFieldCollectible(i);
            saveService.AwardFieldCollectible(0);

            var loaded = saveService.Load();

            Assert.That(loaded.CollectibleCount, Is.EqualTo(TemporaryCollectibleCatalog.Count));
            for (var i = 0; i < TemporaryCollectibleCatalog.Count; i++)
                Assert.That(loaded.HasCollectible(i), Is.True);
        }

        [Test]
        public void Defeat_DoesNotAwardCollectible()
        {
            var record = saveService.RecordRun(new RunResult(RunOutcome.Defeated, 120f, 10, 3));

            Assert.That(record.CollectibleAwardIndex, Is.EqualTo(-1));
            Assert.That(saveService.Load().CollectibleCount, Is.Zero);
        }

        [Test]
        public void RadarSizeRoundTrip()
        {
            var settings=new PrototypeSettingsService(saveService);
            Assert.AreEqual(0,saveService.Load().MinimapSize);
            foreach(int size in new[]{1,2,0})
            {
                settings.SetMinimapSize(size);
                Assert.AreEqual(size,saveService.Load().MinimapSize);
                Assert.AreEqual(size,PrototypeAccessibilitySettings.MinimapSize);
            }
        }

        [Test]
        public void Settings_PersistResolutionWindowModeAndVolume()
        {
            var service = new PrototypeSettingsService(saveService);
            service.SetResolution(0);
            service.SetFullScreen(false);
            service.SetMasterVolumeStep(4);

            var loaded = saveService.Load();

            Assert.That(loaded.ResolutionIndex, Is.Zero);
            Assert.That(loaded.FullScreen, Is.False);
            Assert.That(loaded.MasterVolumeStep, Is.EqualTo(4));
        }

        [Test]
        public void Settings_PersistLanguageSelection()
        {
            var service = new PrototypeSettingsService(saveService);

            service.SetLanguage(1);

            Assert.That(saveService.Load().LanguageIndex, Is.EqualTo(1));
        }

        [Test]
        public void Settings_PersistReducedEffectsSelection()
        {
            var service = new PrototypeSettingsService(saveService);

            service.SetReducedEffects(true);

            Assert.That(saveService.Load().ReducedEffects, Is.True);
            Assert.That(PrototypeAccessibilitySettings.ReducedEffects, Is.True);
            service.SetReducedEffects(false);
        }

        [Test]
        public void StageSelection_PersistsAndRejectsInvalidIndex()
        {
            var service = new StageSelectionService(saveService);

            var selected = service.Select(1);

            Assert.That(selected.SelectedStageIndex, Is.EqualTo(1));
            Assert.That(saveService.Load().SelectedStageIndex, Is.EqualTo(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => service.Select(TemporaryStageCatalog.Count));
        }

        [Test]
        public void RunTelemetry_AverageFpsHandlesValidAndEmptySamples()
        {
            Assert.That(Joseon.Gameplay.Prototype.PrototypeRunTelemetry.CalculateAverageFps(120, 2f),
                Is.EqualTo(60f));
            Assert.That(Joseon.Gameplay.Prototype.PrototypeRunTelemetry.CalculateAverageFps(0, 0f),
                Is.Zero);
            Assert.That(Joseon.Gameplay.Prototype.PrototypeRunTelemetry.CalculatePercentile95(
                new[] { 10f, 20f, 30f, 40f, 50f }), Is.EqualTo(50f));
        }

        [Test]
        public void TutorialGuide_AdvancesFromPlayerActions()
        {
            var step = Joseon.Gameplay.Prototype.PrototypeTutorialGuide.EvaluateNextStep(0, 1.3f, 0, 0, 1, false, false);
            step = Joseon.Gameplay.Prototype.PrototypeTutorialGuide.EvaluateNextStep(step, 1.3f, 1, 2, 1, false, false);
            step = Joseon.Gameplay.Prototype.PrototypeTutorialGuide.EvaluateNextStep(step, 1.3f, 1, 0, 2, false, false);
            step = Joseon.Gameplay.Prototype.PrototypeTutorialGuide.EvaluateNextStep(step, 1.3f, 1, 0, 2, true, false);
            step = Joseon.Gameplay.Prototype.PrototypeTutorialGuide.EvaluateNextStep(step, 1.3f, 1, 0, 2, true, true);

            Assert.That(step, Is.EqualTo(5));
        }

        [Test]
        public void Load_VersionTwoProfile_AddsSafeMetaDefaults()
        {
            Directory.CreateDirectory(testDirectory);
            File.WriteAllText(saveService.SavePath,
                "{\"schemaVersion\":2,\"temporaryCurrency\":20,\"totalRuns\":1,\"bestLevel\":2}");

            var loaded = saveService.Load();

            Assert.That(loaded.SchemaVersion, Is.EqualTo(ProfileSaveData.CurrentSchemaVersion));
            Assert.That(loaded.SelectedCharacterIndex, Is.Zero);
            Assert.That(loaded.SelectedStageIndex, Is.Zero);
            Assert.That(loaded.IsCharacterUnlocked(0), Is.True);
            Assert.That(loaded.CollectibleCount, Is.Zero);
            Assert.That(loaded.ResolutionIndex, Is.EqualTo(2));
            Assert.That(loaded.FullScreen, Is.True);
            Assert.That(loaded.MasterVolumeStep, Is.EqualTo(10));
            Assert.That(loaded.LanguageIndex, Is.Zero);
            Assert.That(loaded.ReducedEffects, Is.False);
        }
    }
}
