using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class RepeatingWorldTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private static StageEnvironmentData Data(int theme, int layout = 0) => AssetDatabase.LoadAssetAtPath<StageEnvironmentData>(Root + "Environment_" + (2 + theme * 5 + layout).ToString("00") + ".asset");
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void CrowdSteering_TwelveAgentsDetourWithoutBuildingPenetration(int theme)
        {
            var map = new StageTraversalMap(Data(theme)); var navigation = new StageNavigationField(map); var crowd = new StageCrowdField();
            var rect = map.Obstacles[0].Footprint; var target = rect.center + Vector2.right * 7f;
            var positions = Enumerable.Range(0, 12).Select(i => rect.center + new Vector2(-7f - i / 4, (i % 4 - 1.5f) * 0.7f)).ToArray();
            for (var step = 0; step < 550; step++)
            {
                crowd.Clear(); for (var i = 0; i < positions.Length; i++) crowd.Add(i, positions[i], 0.38f);
                for (var i = 0; i < positions.Length; i++)
                {
                    var velocity = navigation.Direction(positions[i], target, 0.38f) * 1.75f + crowd.Separation(i, positions[i], 0.38f) * 1.1f;
                    positions[i] = map.Move(positions[i], velocity * 0.02f, 0.38f);
                    Assert.That(map.IsWalkable(positions[i], 0.38f), Is.True);
                }
            }
            Assert.That(positions.Count(p => p.x > rect.xMax + 0.38f), Is.GreaterThanOrEqualTo(9), "Crowd got stuck at a building.");
        }
        [Test] public void WorldModes_Repeat26StagesAndBoundSixChapterClimaxes()
        {
            var all = Enumerable.Range(0, 32).Select(index => AssetDatabase.LoadAssetAtPath<StageEnvironmentData>(Root + "Environment_" + index.ToString("00") + ".asset")).ToArray();
            Assert.That(all.Count(map => map.IsRepeating), Is.EqualTo(27));
            Assert.That(all.Count(map => !map.IsRepeating), Is.EqualTo(5));
            for (var chapter = 0; chapter < 6; chapter++) Assert.That(Data(chapter, 4).IsRepeating, Is.EqualTo(chapter == 3));
        }
        [TestCase(-24.01f, -1)] [TestCase(-24f, 0)] [TestCase(23.99f, 0)] [TestCase(24f, 1)] [TestCase(72f, 2)]
        public void ChunkCoordinates_AreContinuousAcrossPositiveAndNegativeEdges(float position, int expected)
        { Assert.That(StageTraversalMap.ChunkAt(new Vector2(position, 0f)).x, Is.EqualTo(expected)); }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void AllLayouts_KeepStartAndInterTileLanesConnected(int theme)
        {
            for (var layout = 0; layout < 5; layout++)
            {
                var map = new StageTraversalMap(Data(theme, layout));
                Assert.That(map.IsWalkable(Vector2.zero, 0.85f), Is.True);
                foreach (var direction in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
                    for (var distance = 0; distance <= (map.IsRepeating ? 100 : 19); distance++)
                        Assert.That(map.IsWalkable(direction * distance, 0.85f), Is.True, "Blocked axial connection: " + theme + "/" + layout);
                foreach (var obstacle in map.Obstacles)
                {
                    Assert.That(map.IsWalkable(obstacle.Footprint.center, 0.5f), Is.False);
                    if (map.IsRepeating)
                        Assert.That(map.IsWalkable(obstacle.Footprint.center + new Vector2(-480f, 528f), 0.5f), Is.False);
                }
            }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void SweptMovement_BlocksFastCrossingsSlidesAndAllowsEscape(int theme)
        {
            var map = new StageTraversalMap(Data(theme)); var rect = map.Obstacles[0].Footprint;
            var start = rect.center + Vector2.left * 6f;
            var stopped = map.Move(start, Vector2.right * 12f, 0.5f);
            Assert.That(stopped.x, Is.LessThanOrEqualTo(rect.xMin - 0.5f));
            Assert.That(map.IsWalkable(stopped, 0.5f), Is.True);
            var slide = map.Move(stopped, new Vector2(1f, 1f), 0.5f);
            Assert.That(slide.y, Is.GreaterThan(stopped.y + 0.8f));
            Assert.That(map.IsWalkable(slide, 0.5f), Is.True);
            Assert.That(map.Move(stopped, Vector2.left, 0.5f).x, Is.LessThan(stopped.x - 0.8f));
            Assert.That(map.TravelFraction(start, Vector2.right * 12f, 0.1f), Is.LessThan(0.5f));
            Assert.That(map.IsWalkable(map.FindOpenPosition(rect.center, 0.85f), 0.85f), Is.True);
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void SharedFlowField_ReachesPlayerAroundBuildingWithoutEnteringFootprint(int theme)
        {
            var map = new StageTraversalMap(Data(theme)); var navigation = new StageNavigationField(map);
            var rect = map.Obstacles[0].Footprint;
            var target = rect.center + Vector2.right * 6f; var position = rect.center + Vector2.left * 6f;
            navigation.UpdateGoal(target);
            for (var step = 0; step < 500 && Vector2.Distance(position, target) > 0.6f; step++)
            {
                position = map.Move(position, navigation.Direction(position, target, 0.5f) * 0.1f, 0.5f);
                Assert.That(map.IsWalkable(position, 0.5f), Is.True);
            }
            Assert.That(Vector2.Distance(position, target), Is.LessThan(0.6f));
            Assert.That(navigation.RebuildCount, Is.EqualTo(1));
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void SpawnSearch_AvoidsBuildingsAndPlayerAtFarWorldPositions(int theme)
        {
            var map = new StageTraversalMap(Data(theme));
            foreach (var player in new[] { Vector2.zero, new Vector2(1200f, -960f), map.FindOpenPosition(map.Obstacles[0].Footprint.center, 0.5f) })
                for (var angle = 0; angle < 32; angle++)
                {
                    Assert.That(map.TryFindSpawn(player, angle * Mathf.PI / 16f, 9f, 0.85f, out var point), Is.True);
                    Assert.That(map.IsWalkable(point, 0.85f), Is.True);
                    Assert.That(Vector2.Distance(point, player), Is.GreaterThanOrEqualTo(6.75f));
                }
        }
        [Test] public void ChunkStreaming_ReusesExactlyNineRootsAndReturnsToIdenticalPositions()
        {
            var actor = new GameObject("Streaming Test");
            try
            {
                var map = actor.AddComponent<PrototypeArenaPresentation>(); map.Build(Data(1));
                var roots = map.EnvironmentRoot.Cast<Transform>().ToArray();
                var ids = roots.Select(root => root.GetInstanceID()).OrderBy(id => id).ToArray();
                var initialSprites = map.EnvironmentRoot.GetComponentsInChildren<SpriteRenderer>().Length;
                for (var index = -100; index <= 100; index++)
                {
                    var player = new Vector2(index * 48f, -index * 48f); map.UpdateVisibleChunks(player);
                    Assert.That(roots.Select(root => (Vector2)root.position).Distinct().Count(), Is.EqualTo(9));
                    var center = StageTraversalMap.ChunkAt(player);
                    foreach (var root in roots)
                    {
                        var chunk = StageTraversalMap.ChunkAt(root.position);
                        Assert.That(Mathf.Abs(chunk.x - center.x), Is.LessThanOrEqualTo(1));
                        Assert.That(Mathf.Abs(chunk.y - center.y), Is.LessThanOrEqualTo(1));
                    }
                }
                map.UpdateVisibleChunks(Vector2.zero);
                Assert.That(map.EnvironmentRoot.Cast<Transform>().Select(root => root.GetInstanceID()).OrderBy(id => id).ToArray(), Is.EqualTo(ids));
                Assert.That(map.EnvironmentRoot.GetComponentsInChildren<SpriteRenderer>().Length, Is.EqualTo(initialSprites));
                Assert.That(map.BoundaryMarkerCount, Is.Zero);
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
