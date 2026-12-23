using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Stage;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class StandardCampaignBalanceTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private static PrototypeStageData Stage(int chapter, int number) => AssetDatabase.LoadAssetAtPath<PrototypeStageData>($"{Root}Stage_Chapter{chapter:00}_{number:00}.asset");
        public static IEnumerable<int> Chapters => Enumerable.Range(1, 6);
        [Test] public void UnmodifiedSwordAndOneArrowCanKillOpeningInfantryWithoutExtraBonuses()
        {
            var stage = Stage(1, 1); var openingHealth = stage.Infantry.MaxHealth * stage.Wave.Segments[0].HealthMultiplier;
            var sword = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_Sword.asset");
            var bow = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_Bow.asset");
            Assert.That(sword.Damage, Is.EqualTo(24)); Assert.That(bow.Damage, Is.EqualTo(19));
            Assert.That(openingHealth, Is.EqualTo(17.952f).Within(.001f));
            Assert.That(openingHealth, Is.LessThanOrEqualTo(bow.Damage)); Assert.That(openingHealth, Is.LessThanOrEqualTo(sword.Damage));
            Assert.That(bow.ProjectileCount, Is.EqualTo(1)); Assert.That(bow.MaxLevel, Is.EqualTo(5));
        }
        [Test] public void SpecialistAndLateInfantryKeepMeaningfulDurability()
        {
            var stage = Stage(1, 1); var bow = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_Bow.asset");
            var spear = stage.EnemyPool.Single(e => e.Behaviour == EnemyBehaviourType.SpearThrust);
            Assert.That(spear.MaxHealth * stage.Wave.Segments[0].HealthMultiplier, Is.GreaterThan(bow.Damage * 1.06f * 1.01f));
            var early = stage.Infantry.MaxHealth * stage.Wave.Segments[0].HealthMultiplier;
            var late = stage.Infantry.MaxHealth * stage.Wave.Segments[9].HealthMultiplier;
            Assert.That(late, Is.EqualTo(68.544f).Within(.001f)); Assert.That(late / early, Is.InRange(3.8f, 3.9f));
            Assert.That(Mathf.CeilToInt(late / (bow.Damage * 1.06f * 1.01f * 1.45f)), Is.EqualTo(3));
            Assert.That(Mathf.CeilToInt(late / (bow.Damage * 1.06f * 1.01f * 1.75f)), Is.EqualTo(2), "Max power must cross a useful late-infantry arrow-count threshold.");
        }
        [TestCaseSource(nameof(Chapters))]
        public void AllLandWavesUseAuthoredCurveAndRetainIncreasingPressure(int chapter)
        {
            for (var number = 1; number <= 5; number++)
            {
                var stage = Stage(chapter, number); if (stage.IsNavalStage) continue;
                var previous = 0f;
                for (var minute = 0; minute < stage.Wave.Segments.Length; minute++)
                {
                    var s = stage.Wave.Segments[minute];
                    Assert.That(s.HealthMultiplier, Is.EqualTo(StandardCampaignBalance.HealthMultiplier(chapter, number, minute)).Within(.00001f));
                    Assert.That(s.HealthMultiplier, Is.GreaterThan(previous)); previous = s.HealthMultiplier;
                }
                Assert.That(WaveBalanceAnalyzer.Analyze(stage.Wave.DurationSeconds, stage.Wave.Segments).IsValid, Is.True);
            }
        }
        [Serializable] private sealed class Snapshot { public StageRow[] stages; }
        [Serializable] private sealed class StageRow
        {
            public string id; public bool naval; public float[] healthMultipliers; public SegmentRow[] segments;
            public float firstBossHealth, secondBossHealth, finalBossHealth, ordinaryXpUpperEstimate; public int expectedLevelAtFullCollection;
        }
        [Serializable] private sealed class SegmentRow
        { public int minute, populationCap; public float interval, pressureIndex, expectedXp, expectedSpawnOpportunities; }
        [Test] public void BaselineAndCurrentSnapshotsKeepSpawnXpPressureAndBossesExactlyUnchanged()
        {
            var before = JsonUtility.FromJson<Snapshot>(File.ReadAllText("Reports/Standard_Balance_Before_20261019.json"));
            var after = JsonUtility.FromJson<Snapshot>(File.ReadAllText("Reports/Standard_Balance_After_20261019.json"));
            Assert.That(after.stages.Length, Is.EqualTo(30));
            foreach (var old in before.stages)
            {
                var current = after.stages.Single(s => s.id == old.id);
                Assert.That(current.firstBossHealth, Is.EqualTo(old.firstBossHealth)); Assert.That(current.secondBossHealth, Is.EqualTo(old.secondBossHealth)); Assert.That(current.finalBossHealth, Is.EqualTo(old.finalBossHealth));
                Assert.That(current.ordinaryXpUpperEstimate, Is.EqualTo(old.ordinaryXpUpperEstimate)); Assert.That(current.expectedLevelAtFullCollection, Is.EqualTo(old.expectedLevelAtFullCollection));
                for (var i = 0; i < current.segments.Length; i++)
                    Assert.That(JsonUtility.ToJson(current.segments[i]), Is.EqualTo(JsonUtility.ToJson(old.segments[i])), old.id + "/" + i);
                if (old.naval) CollectionAssert.AreEqual(old.healthMultipliers, current.healthMultipliers);
            }
        }
        [Test] public void InvalidStageOrMinuteIsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => StandardCampaignBalance.HealthMultiplier(0, 1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => StandardCampaignBalance.HealthMultiplier(1, 6, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => StandardCampaignBalance.HealthMultiplier(1, 1, 10));
        }
    }
}
