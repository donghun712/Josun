using System.Collections.Generic;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class CampaignMapPolishTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private static IEnumerable<int> Maps => Enumerable.Range(2, 30).Where(i => (i - 2) % 5 < 4);
        private static StageEnvironmentData Data(int index) => AssetDatabase.LoadAssetAtPath<StageEnvironmentData>(Root + $"Environment_{index:00}.asset");
        [Test] public void CampaignMapsHaveAuthoredSceneryAndDistinctIdentities()
        {
            Assert.That(Enumerable.Range(2, 30).Select(i => Data(i).MapIdentity).Distinct().Count(), Is.EqualTo(30));
            foreach (var index in Enumerable.Range(0, 32))
                Assert.That(Data(index).HasAuthoredScenery, Is.EqualTo(index >= 2), "Stage " + index);
        }
        [Test] public void FinalesReferenceDistinctPaintedLandmarksAndEveryStageHasBothStoryBeats()
        {
            var landmarks = new HashSet<Sprite>();
            var arrivals = new HashSet<string>();
            foreach (var index in Enumerable.Range(2, 30))
            {
                var story = CampaignChronicle.For(index);
                Assert.That(story.id, Is.EqualTo(CampaignStageCatalog.Get(index).Id));
                Assert.That(arrivals.Add(story.arrival), Is.True);
                foreach (var line in new[] { story.arrival, story.arrivalEn, story.aftermath, story.aftermathEn })
                    Assert.That(line, Is.Not.Null.And.Not.Empty);
                if (CampaignStageCatalog.Get(index).Number != 5) continue;
                var hero = StageObstacleLayout.Create(Data(index)).Single(o => o.Landmark != null);
                Assert.That(landmarks.Add(hero.Landmark), Is.True);
                Assert.That(Data(index).IsRepeating, Is.EqualTo(index == 21));
                Assert.That(hero.Landmark.texture.isReadable, Is.False);
            }
            Assert.That(landmarks.Count, Is.EqualTo(6));
            Assert.That(Resources.Load<Texture2D>("Presentation/CampaignCommanders"), Is.Not.Null);
        }
        [Test] public void StructureAtlasContainsTwelveOpaqueSilhouettesWithTransparentMargins()
        {
            var sprites = Resources.LoadAll<Sprite>("ProductionArt/Campaign_Structures_v2");
            Assert.That(sprites.Length, Is.EqualTo(12));
            foreach (var name in new[] { "ThatchedHouse", "Warehouse", "Palisade", "Watchtower", "CourtyardWall", "Hall", "Well", "SupplyStack", "Jetty", "CharredStorehouse", "Granite", "GuardHut" })
                Assert.That(ProductionArtCatalog.CampaignStructure(name), Is.Not.Null, name);
            var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/_Project/Resources/ProductionArt/Campaign_Structures_v2.png");
            Assert.That(importer.alphaIsTransparency, Is.True); Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
        }
        [TestCaseSource(nameof(Maps))] public void AuthoredMapsLeaveConnectedRoutesForLargeBodiesAndKeepSeamsOpen(int index)
        {
            var data = Data(index); var traversal = new StageTraversalMap(data);
            Assert.That(data.IsRepeating, Is.True); Assert.That(data.MapIdentity, Is.Not.Empty);
            Assert.That(data.SceneryPlacements.Length, Is.GreaterThanOrEqualTo(4));
            Assert.That(traversal.Obstacles.Count(o => (int)o.Kind >= (int)StageObstacleKind.ThatchedHouse), Is.GreaterThanOrEqualTo(4));
            foreach (var obstacle in traversal.Obstacles)
            {
                Assert.That(obstacle.Footprint.xMin, Is.GreaterThanOrEqualTo(-22)); Assert.That(obstacle.Footprint.xMax, Is.LessThanOrEqualTo(22));
                Assert.That(obstacle.Footprint.yMin, Is.GreaterThanOrEqualTo(-22)); Assert.That(obstacle.Footprint.yMax, Is.LessThanOrEqualTo(22));
                Assert.That(traversal.IsWalkable(obstacle.Footprint.center, .3f), Is.False);
                Assert.That(traversal.TravelFraction(obstacle.Footprint.center + Vector2.left * (obstacle.Footprint.width + 3),
                    Vector2.right * (obstacle.Footprint.width * 2 + 6), .3f), Is.LessThan(1));
            }
            var open = new HashSet<Vector2Int>();
            for (var x = -23; x <= 23; x++) for (var y = -23; y <= 23; y++)
                if (traversal.IsWalkable(new Vector2(x, y), .85f)) open.Add(new Vector2Int(x, y));
            var visited = new HashSet<Vector2Int> { Vector2Int.zero }; var queue = new Queue<Vector2Int>(); queue.Enqueue(Vector2Int.zero);
            var directions = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            while (queue.Count > 0)
            {
                var point = queue.Dequeue(); foreach (var direction in directions)
                    if (open.Contains(point + direction) && visited.Add(point + direction)) queue.Enqueue(point + direction);
            }
            Assert.That(visited.Count, Is.EqualTo(open.Count), "Large-body route disconnected: " + index);
            for (var x = -24; x <= 24; x++)
            {
                Assert.That(traversal.IsWalkable(new Vector2(x, 0), .85f), Is.True);
                Assert.That(traversal.IsWalkable(new Vector2(0, x), .85f), Is.True);
            }
            foreach (var offset in new[] { Vector2.zero, new Vector2(48, 48), new Vector2(-96, -48) })
                for (var direction = 0; direction < 32; direction++)
                {
                    Assert.That(traversal.TryFindSpawn(offset, direction * Mathf.PI / 16, 10, .85f, out var point), Is.True);
                    Assert.That(traversal.IsWalkable(point, .85f), Is.True);
                }
        }
        [TestCaseSource(nameof(Maps))] public void AuthoredMapRenderingMatchesSharedColliderAndSceneryBudgets(int index)
        {
            var actor = new GameObject("Authored Map QA");
            try
            {
                var presentation = actor.AddComponent<PrototypeArenaPresentation>(); presentation.Build(Data(index));
                Assert.That(presentation.ChunkCount, Is.EqualTo(9)); Assert.That(presentation.PerChunkSceneryCount, Is.InRange(35, 100));
                Assert.That(presentation.EnvironmentRoot.GetComponentsInChildren<BoxCollider2D>().Length, Is.EqualTo(StageObstacleLayout.Create(Data(index)).Length * 9));
                Assert.That(presentation.EnvironmentRoot.GetComponentsInChildren<SpriteRenderer>().All(s => s.sprite != null), Is.True);
                Assert.That(presentation.EnvironmentRoot.GetComponentsInChildren<SpriteRenderer>()
                    .Where(s => s.name == "Generated Building")
                    .All(s => s.sprite == ProductionArtCatalog.Environment("House") || s.sprite == ProductionArtCatalog.Environment("Ruin")),
                    Is.True, "Ordinary district houses must not use the legacy palace hall sprite.");
                Assert.That(presentation.EnvironmentRoot.GetComponentsInChildren<Transform>().Any(t => t.name == "Passable Gate Roof"), Is.False);
                var scenery = presentation.SceneryCount; var relocations = presentation.ChunkRelocations;
                presentation.UpdateVisibleChunks(new Vector2(23.9f, 0)); Assert.That(presentation.ChunkRelocations, Is.EqualTo(relocations));
                presentation.UpdateVisibleChunks(new Vector2(24.1f, -49)); Assert.That(presentation.SceneryCount, Is.EqualTo(scenery));
                Assert.That(presentation.ChunkCount, Is.EqualTo(9));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [TestCase(17)] [TestCase(18)] [TestCase(20)] [TestCase(25)]
        public void CoastalInletsBlockMovementAndSpawnsButNotFlyingShots(int index)
        {
            var traversal = new StageTraversalMap(Data(index));
            var water = traversal.Obstacles.First(o => o.Kind == StageObstacleKind.WaterBasin).Footprint;
            Assert.That(traversal.IsWalkable(water.center, .3f), Is.False);
            var from = water.center + Vector2.left * (water.width * .5f + .5f); var delta = Vector2.right * (water.width + 1);
            Assert.That(traversal.TravelFraction(from, delta, .1f), Is.LessThan(1));
            Assert.That(traversal.ProjectileTravelFraction(from, delta, .1f), Is.EqualTo(1));
            Assert.That(traversal.HasProjectileLine(from, from + delta, .1f), Is.True);
        }
    }
}
