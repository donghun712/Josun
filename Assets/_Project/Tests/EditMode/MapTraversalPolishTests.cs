using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class MapTraversalPolishTests
    {
        private static StageEnvironmentData Data(int theme) => AssetDatabase.LoadAssetAtPath<StageEnvironmentData>("Assets/_Project/Data/Prototype/Environment_" + (2 + theme * 5).ToString("00") + ".asset");
        [TestCase(2)] [TestCase(21)]
        public void SlicedTerrainPublishesOnlyFullyPopulatedChunks(int index)
        {
            var data = AssetDatabase.LoadAssetAtPath<StageEnvironmentData>($"Assets/_Project/Data/Prototype/Environment_{index:00}.asset");
            Assert.That(data, Is.Not.Null);
            var owner = new GameObject("Staged terrain test");
            try
            {
                var map = owner.AddComponent<PrototypeArenaPresentation>();
                var prepare = typeof(PrototypeArenaPresentation).GetMethod("PrepareTerrain",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var steps = (System.Collections.IEnumerator)prepare.Invoke(map, new object[]{data});
                int slices = 0;
                while (steps.MoveNext())
                {
                    Assert.That(map.ChunkCount, Is.Zero);
                    map.UpdateVisibleChunks(Vector2.one * 96);
                    slices++;
                }
                Assert.That(slices, Is.GreaterThan(2));
                Assert.That(map.ChunkCount, Is.EqualTo(data.IsRepeating ? 9 : 1));
                var root = map.EnvironmentRoot;
                map.Build(data);
                Assert.That(map.EnvironmentRoot, Is.SameAs(root));
                Assert.That(root.childCount, Is.EqualTo(map.ChunkCount));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test]
        public void TinyWallPenetrationIsRepairedWithoutHalfUnitTeleport()
        {
            var map = new StageTraversalMap(Data(0)); var rect = map.Obstacles[0].Footprint;
            foreach (var offset in new[] { Vector2.zero, new Vector2(-480f, 528f) })
            {
                var point = new Vector2(rect.xMin - .48f + .01f, rect.center.y) + offset;
                var recovered = map.Move(point, Vector2.zero, .48f);
                Assert.That(map.IsWalkable(recovered, .48f), Is.True);
                Assert.That(Vector2.Distance(point, recovered), Is.LessThan(.02f));
            }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void GroundIsSingleQuadAndTreeCartCollisionMatchesRepeatingWorld(int theme)
        {
            var actor = new GameObject("Map Geometry Test");
            try
            {
                var map = actor.AddComponent<PrototypeArenaPresentation>(); map.Build(Data(theme));
                var grounds = map.EnvironmentRoot.GetComponentsInChildren<SpriteRenderer>().Where(r => r.name == "Generated Ground Material").ToArray();
                Assert.That(grounds.Length, Is.EqualTo(9));
                foreach (var ground in grounds)
                {
                    Assert.That(ground.drawMode, Is.EqualTo(SpriteDrawMode.Simple));
                    Assert.That(ground.sprite.vertices.Length, Is.EqualTo(4));
                    Assert.That(ground.bounds.size.x, Is.EqualTo(48f).Within(.001f));
                }
                var traversal = new StageTraversalMap(Data(theme));
                foreach (var obstacle in traversal.Obstacles.Where(o => o.Kind == StageObstacleKind.Tree || o.Kind == StageObstacleKind.Cart))
                {
                    Assert.That(traversal.IsWalkable(obstacle.Footprint.center, .3f), Is.False);
                    Assert.That(traversal.IsWalkable(obstacle.Footprint.center + Vector2.right * 480f, .3f), Is.False);
                }
                var ids = map.EnvironmentRoot.Cast<Transform>().Select(t => t.GetInstanceID()).OrderBy(id => id).ToArray();
                map.UpdateVisibleChunks(new Vector2(480f, -480f));
                Assert.That(map.EnvironmentRoot.Cast<Transform>().Select(t => t.GetInstanceID()).OrderBy(id => id).ToArray(), Is.EqualTo(ids));
                var collisions = map.EnvironmentRoot.GetComponentsInChildren<BoxCollider2D>();
                foreach (var obstacle in traversal.Obstacles)
                    Assert.That(collisions.Any(c => Vector2.Distance(c.bounds.center, obstacle.Footprint.center + new Vector2(480f,-480f)) < .01f), Is.True);
                Assert.That(map.BuildMilliseconds, Is.GreaterThan(0d));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test]
        public void RoofFadePreservesPlayerVisibilityAndRestoresOriginalTint()
        {
            var roof = new GameObject("Roof"); var player = new GameObject("Player");
            try
            {
                roof.AddComponent<SpriteRenderer>(); roof.AddComponent<PrototypeVisual>().Initialize(Color.white, Vector2.one * 3f, -20);
                SpriteDepthVisual.Configure(roof, -1.5f, true); SpriteDepthVisual.SetFocus(player.transform);
                player.transform.position = Vector3.up * .5f; roof.GetComponent<SpriteDepthVisual>().Refresh();
                Assert.That(roof.GetComponent<SpriteRenderer>().color.a, Is.EqualTo(.55f));
                player.transform.position = Vector3.right * 10f; roof.GetComponent<SpriteDepthVisual>().Refresh();
                Assert.That(roof.GetComponent<SpriteRenderer>().color, Is.EqualTo(Color.white));
            }
            finally { SpriteDepthVisual.SetFocus(null); Object.DestroyImmediate(roof); Object.DestroyImmediate(player); }
        }
        [Test]
        public void DepthOrder_FrontActorCoversBuildingAndBehindActorIsCoveredAtFarOrigins()
        {
            foreach (var origin in new[] { 0f, 4800f, -4800f })
            {
                var building = SpriteDepthVisual.OrderAt(origin, origin);
                Assert.That(SpriteDepthVisual.OrderAt(origin - 1f, origin), Is.GreaterThan(building));
                Assert.That(SpriteDepthVisual.OrderAt(origin + 1f, origin), Is.LessThan(building));
                Assert.That(building, Is.GreaterThan(0));
            }
        }
        [Test]
        public void FlowField_ReusesInteriorObstacleSamplesWhenPlayerMovesOneCell()
        {
            var map = new StageTraversalMap(Data(0)); var field = new StageNavigationField(map);
            field.UpdateGoal(Vector2.zero);
            Assert.That(field.ObstacleSamplesLastBuild, Is.EqualTo(StageNavigationField.Width * StageNavigationField.Width));
            field.UpdateGoal(Vector2.right * StageNavigationField.CellSize);
            Assert.That(field.ObstacleSamplesLastBuild, Is.EqualTo(StageNavigationField.Width));
            Assert.That(field.BlockedCacheHitsLastBuild, Is.EqualTo(StageNavigationField.Width * (StageNavigationField.Width - 1)));
            var fresh = new StageNavigationField(map); fresh.UpdateGoal(Vector2.right * StageNavigationField.CellSize);
            foreach (var obstacle in map.Obstacles)
            {
                var point = obstacle.Footprint.center + Vector2.left * 5f;
                Assert.That(field.Direction(point, Vector2.right * StageNavigationField.CellSize, .38f), Is.EqualTo(fresh.Direction(point, Vector2.right * StageNavigationField.CellSize, .38f)));
            }
        }
    }
}
