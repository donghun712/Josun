using System.Collections.Generic;
using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Stage;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Core.Tests
{
    public sealed class CampaignStagesTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        public static IEnumerable<int> Stages => Enumerable.Range(2, 30);
        [TestCase(800)] [TestCase(1280)] [TestCase(1920)]
        public void ExperienceBarLeavesLevelPanelAndQuitButtonVisible(int width)
        {
            var rect = Joseon.Gameplay.Prototype.CombatPrototypeHud.ExperienceBarRect(new Vector2(width, 720));
            Assert.That(rect.xMin, Is.GreaterThan(238f)); Assert.That(rect.xMax, Is.LessThan(width - 130f));
            Assert.That(rect.width, Is.InRange(100f, 700f));
        }
        private static PrototypeStageData Data(int index)
        {
            var spec = CampaignStageCatalog.Get(index);
            return AssetDatabase.LoadAssetAtPath<PrototypeStageData>(Root + $"Stage_Chapter{spec.Chapter:00}_{spec.Number:00}.asset");
        }

        [TestCaseSource(nameof(Stages))]
        public void StageHasUniqueFramingStableIdentityCompositionAndThreeEncounters(int index)
        {
            var spec = CampaignStageCatalog.Get(index); var data = Data(index);
            Assert.That(data.Id.Value, Is.EqualTo(TemporaryStageCatalog.Id(index)));
            Assert.That(data.NameLocalizationKey, Is.EqualTo(spec.NameKey));
            Assert.That(data.HistoricalScenario, Is.Null, "Regular characters must not inherit tutorial equipment.");
            Assert.That(data.IsConfigured, Is.True);
            Assert.That(data.Wave.Segments.Length, Is.EqualTo(10));
            Assert.That(data.Wave.DurationSeconds, Is.EqualTo(600f));
            Assert.That(data.Wave.MiniBossEvent.TriggerSeconds, Is.EqualTo(180f));
            Assert.That(data.Wave.SecondMiniBossEvent.TriggerSeconds, Is.EqualTo(360f));
            Assert.That(data.Wave.MainBossEvent.TriggerSeconds, Is.EqualTo(600f));
            Assert.That(data.Wave.MiniBossEvent.Enemy, Is.Not.EqualTo(data.Wave.SecondMiniBossEvent.Enemy));
            Assert.That(data.Wave.MainBossEvent.Enemy.Id.Value, Does.StartWith($"enemy.campaign{spec.Chapter:00}.{spec.Number:00}."));
            Assert.That(data.Environment.IsRepeating, Is.EqualTo(spec.Number != 5 || index == 21));
            Assert.That(data.ChapterBossReward, Is.EqualTo(spec.Number == 5));
            Assert.That(data.Wave.InitialEnemyCount, Is.LessThanOrEqualTo(data.Wave.Segments[0].MaximumAliveEnemies));
            foreach (var wave in data.Wave.Segments)
            {
                Assert.That(wave.EnemyWeights.Length, Is.EqualTo(5));
                Assert.That(wave.EnemyWeights.All(entry => data.EnemyPool.Contains(entry.Enemy)), Is.True);
                Assert.That(wave.EnemyWeights.Sum(entry => entry.Weight), Is.GreaterThan(0));
            }
            Assert.That(data.Wave.Segments[0].EnemyWeights.Skip(2).All(entry => entry.Weight == 0), Is.True);
            Assert.That(data.Wave.Segments[9].EnemyWeights.All(entry => entry.Weight > 0), Is.True);
            Assert.That(WaveBalanceAnalyzer.Analyze(600f, data.Wave.Segments).IsValid, Is.True);
            Assert.That(data.Wave.MainBossEvent.Enemy.AttackWindup, Is.GreaterThanOrEqualTo(.5f));
        }

        [TestCaseSource(nameof(Stages))]
        public void BothLocalesContainEveryStageStoryTerrainWaveAndBossName(int index)
        {
            var spec = CampaignStageCatalog.Get(index); var data = Data(index);
            foreach (var locale in new[] { "ko", "en" })
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>($"Assets/_Project/Localization/Prototype UI_{locale}.asset");
                var keys = new[] { spec.NameKey, spec.DescriptionKey, data.Environment.NameLocalizationKey,
                    data.Environment.DescriptionLocalizationKey, data.Wave.MiniBossEvent.Enemy.NameLocalizationKey,
                    data.Wave.SecondMiniBossEvent.Enemy.NameLocalizationKey, data.Wave.MainBossEvent.Enemy.NameLocalizationKey,
                    CampaignStageCatalog.ChapterKey(spec.Chapter, "name"), CampaignStageCatalog.ChapterKey(spec.Chapter, "intro"),
                    CampaignStageCatalog.ChapterKey(spec.Chapter, "outro"), "campaign.fiction_notice" }
                    .Concat(Enumerable.Range(1, 10).Select(i => spec.Id + ".wave." + i + ".name"));
                foreach (var key in keys)
                { var entry = table.GetEntry(key); Assert.That(entry, Is.Not.Null, locale + ":" + key); Assert.That(entry.LocalizedValue, Is.Not.Empty); }
            }
        }

        [TestCaseSource(nameof(Stages))]
        public void CustomMapHasOpenSpawnRoutesAndConnectedWalkableCells(int index)
        {
            var map = new StageTraversalMap(Data(index).Environment);
            Assert.That(map.Obstacles.Length, Is.InRange(10, 40));
            Assert.That(map.IsWalkable(Vector2.zero, 1f), Is.True);
            var extent = map.IsRepeating ? 23 : 18;
            for (var step = -extent; step <= extent; step++)
            {
                Assert.That(map.IsWalkable(new Vector2(step, 0), .8f), Is.True);
                Assert.That(map.IsWalkable(new Vector2(0, step), .8f), Is.True);
            }
            var open = new HashSet<Vector2Int>();
            for (var x = -extent; x <= extent; x++) for (var y = -extent; y <= extent; y++)
                if (map.IsWalkable(new Vector2(x, y), .45f)) open.Add(new Vector2Int(x, y));
            var visited = new HashSet<Vector2Int> { Vector2Int.zero }; var queue = new Queue<Vector2Int>(); queue.Enqueue(Vector2Int.zero);
            var directions = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
            while (queue.Count > 0)
            { var p = queue.Dequeue(); foreach (var d in directions) if (open.Contains(p + d) && visited.Add(p + d)) queue.Enqueue(p + d); }
            Assert.That(visited.Count, Is.EqualTo(open.Count), "All sampled walkable cells must connect to the spawn pad.");
        }

        [Test] public void RegistryContainsNewEnemiesWithoutDuplicateIdsAndMapsAreAllDifferent()
        {
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(Root + "ContentRegistry_Prototype.asset"); registry.Rebuild();
            var geometry = new HashSet<string>(); var bossIds = new HashSet<ContentId>();
            foreach (var index in Stages)
            {
                var data = Data(index);
                var enemies = data.EnemyPool.Concat(new[] { data.Wave.MiniBossEvent.Enemy, data.Wave.SecondMiniBossEvent.Enemy, data.Wave.MainBossEvent.Enemy });
                foreach (var enemy in enemies) Assert.That(registry.TryGet<EnemyData>(enemy.Id, out _), Is.True);
                Assert.That(bossIds.Add(data.Wave.MainBossEvent.Enemy.Id), Is.True);
                var signature = string.Join(";", StageObstacleLayout.Create(data.Environment).Select(o => o.Kind + ":" + o.Footprint.ToString("F3")));
                Assert.That(geometry.Add(signature), Is.True, "Duplicate geometry: " + index);
            }
            Assert.That(registry.Definitions.Select(d => d.Id).Distinct().Count(), Is.EqualTo(registry.Definitions.Count));
            var patterns = Enumerable.Range(1, 6).Select(chapter => Data(1 + chapter * 5).Wave.MainBossEvent.Enemy.BossPatternStyle);
            Assert.That(patterns.Distinct().Count(), Is.EqualTo(6));
        }

        [Test] public void WeightedSelectionBoundariesAndInvalidEntriesDoNotSpawnUnexpectedTroops()
        {
            var infantry = ScriptableObject.CreateInstance<EnemyData>(); var archer = ScriptableObject.CreateInstance<EnemyData>();
            try
            {
                var wave = new WaveSegmentData("test", 0, 1, 10, 1, 1, 1, 1, new[] {
                    new EnemySpawnWeight(null, 999), new EnemySpawnWeight(infantry, 3), new EnemySpawnWeight(archer, 1),
                    new EnemySpawnWeight(archer, float.NaN), new EnemySpawnWeight(archer, float.PositiveInfinity), new EnemySpawnWeight(archer, -2) });
                Assert.That(wave.SelectEnemy(-1), Is.SameAs(infantry)); Assert.That(wave.SelectEnemy(float.NaN), Is.SameAs(infantry));
                Assert.That(wave.SelectEnemy(.7499f), Is.SameAs(infantry)); Assert.That(wave.SelectEnemy(.75f), Is.SameAs(archer));
                Assert.That(wave.SelectEnemy(1), Is.SameAs(archer)); Assert.That(wave.SelectEnemy(2), Is.SameAs(archer));
                Assert.That(new WaveSegmentData("legacy", 0, 1, 10, 1, 1, 1, 1).SelectEnemy(.5f), Is.Null);
            }
            finally { Object.DestroyImmediate(infantry); Object.DestroyImmediate(archer); }
        }
    }
}
