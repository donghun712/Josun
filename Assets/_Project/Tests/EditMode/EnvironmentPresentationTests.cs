using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class EnvironmentPresentationTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        [Test] public void EveryStage_HasUniqueConfiguredEnvironment()
        {
            var stages = AssetDatabase.FindAssets("t:PrototypeStageData", new[] { Root.TrimEnd('/') })
                .Select(guid => AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            Assert.That(stages.Length, Is.EqualTo(32));
            Assert.That(stages.All(stage => stage.Environment != null && stage.Environment.IsConfigured), Is.True);
            Assert.That(stages.Select(stage => stage.Environment.Id).Distinct().Count(), Is.EqualTo(32));
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void ChapterEnvironment_HasOneThemeAndFiveLayouts(int chapter)
        {
            var maps = Enumerable.Range(2 + chapter * 5, 5).Select(index => AssetDatabase.LoadAssetAtPath<StageEnvironmentData>(Root + "Environment_" + index.ToString("00") + ".asset")).ToArray();
            Assert.That(maps.Select((map, number) => chapter == 3 && number == 4 ? map.Theme == TemporaryEnvironmentTheme.NavalSea : (int)map.Theme == chapter).All(match => match), Is.True);
            Assert.That(maps.Select(map => map.Layout).Distinct().Count(), Is.EqualTo(5));
            Assert.That(maps.All(map => map.PlayerBounds.Contains(Vector2.zero)), Is.True);
            Assert.That(maps.All(map => map.PlayerBounds.width < map.BattlefieldBounds.width && map.BattlefieldBounds.width < map.BackgroundBounds.width), Is.True);
        }
        [TestCase(-19.4f, -19.4f)] [TestCase(19.4f, 19.4f)] [TestCase(-19.4f, 19.4f)] [TestCase(19.4f, -19.4f)] [TestCase(0f, 0f)]
        public void EdgeSpawns_StayInsideArenaAndAwayFromPlayer(float x, float y)
        {
            var player = new Vector2(x, y); var bounds = new Rect(-20f, -20f, 40f, 40f);
            for (var i = 0; i < 32; i++)
            {
                var point = ArenaLayoutRules.SpawnPosition(player, i * Mathf.PI / 16f, 9f, bounds);
                Assert.That(point.x, Is.InRange(-20f, 20f)); Assert.That(point.y, Is.InRange(-20f, 20f));
                Assert.That(Vector2.Distance(point, player), Is.GreaterThanOrEqualTo(6.75f));
            }
        }
        [Test] public void MovementClamp_StopsOutsidePositionsAndKeepsInterior()
        {
            var bounds = new Rect(-20f, -20f, 40f, 40f);
            Assert.That(ArenaLayoutRules.Clamp(new Vector2(24f, -31f), bounds), Is.EqualTo(new Vector2(20f, -20f)));
            Assert.That(ArenaLayoutRules.Clamp(new Vector2(3f, 4f), bounds), Is.EqualTo(new Vector2(3f, 4f)));
        }
        [Test] public void PresentationPriority_MainBossIsNotReplacedByLowerPriorityCue()
        {
            var state = new PresentationBannerState(); state.Show(StagePresentationCue.MainBoss);
            Assert.That(state.Show(StagePresentationCue.MiniBoss), Is.False);
            Assert.That(state.Cue, Is.EqualTo(StagePresentationCue.MainBoss));
            Assert.That(state.Show(StagePresentationCue.Cleared), Is.True);
            Assert.That(state.Cue, Is.EqualTo(StagePresentationCue.Cleared));
        }
        [Test] public void PresentationTimer_PausesExpiresAndAcceptsNextCue()
        {
            var state = new PresentationBannerState(); state.Show(StagePresentationCue.MainBoss); var remaining = state.Remaining;
            state.Advance(0f); state.Advance(-1f); Assert.That(state.Remaining, Is.EqualTo(remaining));
            state.Advance(2f); Assert.That(state.IsActive, Is.False);
            Assert.That(state.Show(StagePresentationCue.Arrival), Is.True);
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void RuntimeScenery_ReusesChunksWithSolidFootprintsBelowCombat(int theme)
        {
            var actor = new GameObject("Map Test");
            try
            {
                var map = actor.AddComponent<PrototypeArenaPresentation>();
                map.Build(AssetDatabase.LoadAssetAtPath<StageEnvironmentData>(Root + "Environment_" + (2 + theme * 5).ToString("00") + ".asset"));
                Assert.That(map.PerChunkSceneryCount, Is.InRange(10, 100));
                Assert.That(map.EnvironmentRoot.GetComponentsInChildren<SpriteRenderer>().Count(renderer => renderer.GetComponent<TerrainPolishVisual>() != null), Is.GreaterThanOrEqualTo(9));
                Assert.That(map.ChunkCount, Is.EqualTo(9));
                Assert.That(map.EnvironmentRoot.GetComponentsInChildren<Collider2D>().Length, Is.EqualTo(Joseon.Gameplay.Stage.StageObstacleLayout.Create(map.Environment).Length * 9));
                Assert.That(map.EnvironmentRoot.GetComponentsInChildren<SpriteRenderer>().All(renderer => renderer.sortingOrder < 0), Is.True);
                var count = map.SceneryCount; map.Build(map.Environment); Assert.That(map.SceneryCount, Is.EqualTo(count));
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
