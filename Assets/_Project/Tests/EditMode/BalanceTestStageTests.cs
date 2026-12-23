using System;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using NUnit.Framework;
using UnityEditor;

namespace Joseon.Core.Tests
{
    public sealed class BalanceTestStageTests
    {
        [TearDown] public void Cleanup() => BalanceTestSession.End();

        private static PrototypeStageData TestStage => BalanceTestSession.Stage;

        [Test] public void TestStage_IsIndependentResourceAndNotPartOfCampaign()
        {
            var stage = TestStage;
            Assert.That(stage, Is.Not.Null);
            Assert.That(stage.IsConfigured, Is.True);
            Assert.That(stage.IsBalanceTestStage, Is.True);
            Assert.That(stage.StartingLevel, Is.EqualTo(30));
            Assert.That(stage.Id.Value, Is.EqualTo("stage.test.balance"));
            Assert.That(stage.IsNavalStage, Is.False);
            Assert.That(stage.HistoricalScenario, Is.Null);
            Assert.That(stage.ChapterBossReward, Is.False);
            Assert.That(stage.RepresentativeCollectibleId, Is.Empty);
            Assert.That(TemporaryStageCatalog.Count, Is.EqualTo(32));
            Assert.That(Enumerable.Range(0, 32).Select(TemporaryStageCatalog.Id), Does.Not.Contain(stage.Id.Value));
        }

        [Test] public void StartupExperience_ReachesExactly30With29ChoicesAndNoRemainder()
        {
            var progression = new ExperienceProgression(TestStage.ExperienceCurve.CreateRuntimeCurve());
            var xp = progression.ExperienceToReachLevel(30);
            Assert.That(xp, Is.EqualTo(4737));
            Assert.That(progression.AddExperience(xp), Is.EqualTo(29));
            Assert.That(progression.Level, Is.EqualTo(30));
            Assert.That(progression.PendingLevelUps, Is.EqualTo(29));
            Assert.That(progression.CurrentExperience, Is.Zero);
            Assert.That(progression.ExperienceToReachLevel(30), Is.Zero);
            for (var i = 0; i < 29; i++) Assert.That(progression.TryConsumePendingLevelUp(), Is.True);
            Assert.That(progression.TryConsumePendingLevelUp(), Is.False);
        }

        [Test] public void ExactGrant_SubtractsExistingExperienceAndHandlesCompletedTarget()
        {
            var progression = new ExperienceProgression(new ExperienceCurve(new[] { 10, 20, 30 }));
            progression.AddExperience(17);
            Assert.That(progression.ExperienceToReachLevel(4), Is.EqualTo(43));
            progression.AddExperience(43);
            Assert.That(progression.Level, Is.EqualTo(4));
            Assert.That(progression.CurrentExperience, Is.Zero);
            Assert.That(progression.ExperienceToReachLevel(2), Is.Zero);
            Assert.Throws<ArgumentOutOfRangeException>(() => progression.ExperienceToReachLevel(0));
        }

        [Test] public void AllLandEquipmentAndRecipes_MatchCurrentSandboxWithoutMutatingIt()
        {
            var normal = AssetDatabase.LoadAssetAtPath<PrototypeStageData>("Assets/_Project/Data/Prototype/Stage_CombatSandbox.asset");
            Assert.That(TestStage.WeaponPool, Is.EqualTo(normal.WeaponPool));
            Assert.That(TestStage.PassivePool, Is.EqualTo(normal.PassivePool));
            Assert.That(TestStage.EvolutionPool, Is.EqualTo(normal.EvolutionPool));
            Assert.That(TestStage.WeaponPool.Select(w => w.Id.Value), Does.Contain("weapon.matchlock"));
            Assert.That(TestStage.WeaponPool.Select(w => w.Id.Value), Does.Contain("weapon.explosive"));
            Assert.That(normal.IsBalanceTestStage, Is.False);
            Assert.That(normal.StartingLevel, Is.EqualTo(1));
            Assert.That(normal.Wave, Is.Not.SameAs(TestStage.Wave));
            Assert.That(normal.Environment, Is.Not.SameAs(TestStage.Environment));
        }

        [Test] public void TrainingGround_HasMixedTroopsIncreasingPressureAndNoCold()
        {
            Assert.That(TestStage.Environment.IsConfigured, Is.True);
            Assert.That(TestStage.Environment.IsRepeating, Is.True);
            Assert.That(TestStage.Environment.HasColdExposure, Is.False);
            Assert.That(TestStage.EnemyPool.Length, Is.EqualTo(5));
            Assert.That(new StageTraversalMap(TestStage.Environment).Obstacles.Length, Is.EqualTo(1));
            Assert.That(TestStage.Wave.DurationSeconds, Is.EqualTo(600));
            Assert.That(TestStage.Wave.Segments.Length, Is.EqualTo(5));
            var previous = 0f;
            foreach (var segment in TestStage.Wave.Segments)
            {
                Assert.That(segment.HealthMultiplier, Is.GreaterThan(previous));
                Assert.That(segment.EnemyWeights.Length, Is.EqualTo(5));
                previous = segment.HealthMultiplier;
            }
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void Session_AllowsAnyCharacterWithoutProfileUnlocks(int character)
        {
            var profile = new ProfileSaveData();
            var before = UnityEngine.JsonUtility.ToJson(profile);
            BalanceTestSession.Begin(character);
            Assert.That(BalanceTestSession.Active, Is.True);
            Assert.That(BalanceTestSession.CharacterIndex, Is.EqualTo(character));
            Assert.That(UnityEngine.JsonUtility.ToJson(profile), Is.EqualTo(before));
            BalanceTestSession.End();
            Assert.That(BalanceTestSession.Active, Is.False);
        }

        [Test] public void Session_RejectsInvalidCharacter()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => BalanceTestSession.Begin(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => BalanceTestSession.Begin(4));
        }

        [Test] public void NavalVariant_ReusesCurrentNavalEquipmentAndStartsAtLv30()
        {
            BalanceTestSession.Begin(0, true);
            var stage = BalanceTestSession.Stage;
            var original = AssetDatabase.LoadAssetAtPath<PrototypeStageData>("Assets/_Project/Data/Prototype/Stage_Chapter04_05.asset");
            Assert.That(stage.IsConfigured, Is.True);
            Assert.That(stage.IsBalanceTestStage, Is.True);
            Assert.That(stage.IsNavalStage, Is.True);
            Assert.That(stage.StartingLevel, Is.EqualTo(30));
            Assert.That(stage.WeaponPool, Is.EqualTo(original.WeaponPool));
            Assert.That(stage.PassivePool, Is.EqualTo(original.PassivePool));
            Assert.That(stage.ShipInnateWeapon, Is.SameAs(original.ShipInnateWeapon));
            Assert.That(stage.Wave, Is.Not.SameAs(original.Wave));
            Assert.That(stage.ChapterBossReward, Is.False);
            Assert.That(original.IsBalanceTestStage, Is.False);
        }

        [TestCase(true)] [TestCase(false)]
        public void DirectLauncher_IsOptInAndDevelopmentOnly(bool development)
        {
            Assert.That(PrototypeLaunchOptions.AllowsBalanceTest(new[] { "game.exe", "--balance-test" }, development), Is.EqualTo(development));
            Assert.That(PrototypeLaunchOptions.AllowsBalanceTest(new[] { "game.exe", "--naval-test" }, development), Is.False);
            Assert.That(PrototypeLaunchOptions.AllowsBalanceTest(null, development), Is.False);
        }
    }
}
