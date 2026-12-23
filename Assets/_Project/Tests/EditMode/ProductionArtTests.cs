using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class ProductionArtTests
    {
        [TestCase("Environment_Architecture_v1", 9)] [TestCase("Environment_Details_v1", 6)]
        [TestCase("Terrain_Materials_v1", 8)] [TestCase("Enemies_v1", 6)] [TestCase("Pickups_v1", 6)]
        public void GeneratedAtlases_HaveExactNonOverlappingPointFilteredSpriteImports(string atlas, int count)
        {
            var path = "Assets/_Project/Resources/ProductionArt/" + atlas + ".png";
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            Assert.That(sprites.Length, Is.EqualTo(count)); Assert.That(sprites.Select(s => s.name).Distinct().Count(), Is.EqualTo(count));
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point)); Assert.That(importer.mipmapEnabled, Is.False);
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
            for (var i = 0; i < count; i++)
            {
                Assert.That(sprites[i].rect.width, Is.GreaterThan(30)); Assert.That(sprites[i].rect.height, Is.GreaterThan(30));
                for (var j = i + 1; j < count; j++) Assert.That(sprites[i].rect.Overlaps(sprites[j].rect), Is.False);
            }
        }

        [TestCase("Environment_Architecture_v1")] [TestCase("Environment_Details_v1")]
        [TestCase("Enemies_v1")] [TestCase("Pickups_v1")]
        public void ObjectAtlases_ContainGenuineAlphaNotOpaqueCheckerboards(string atlas)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                ImageConversion.LoadImage(texture, File.ReadAllBytes("Assets/_Project/Resources/ProductionArt/" + atlas + ".png"));
                var pixels = texture.GetPixels32(); var transparent = pixels.Count(p => p.a == 0);
                Assert.That(transparent, Is.GreaterThan(pixels.Length * 0.25f));
                // The generator can leave sub-visible alpha (e.g. 1/255) at edges.
                // Require genuinely zero-alpha area above, and nearly clear corners
                // using the same 8/255 threshold as the import gutter detection.
                Assert.That(pixels[0].a, Is.LessThanOrEqualTo(8));
                Assert.That(pixels[pixels.Length - 1].a, Is.LessThanOrEqualTo(8));
            }
            finally { Object.DestroyImmediate(texture); }
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void EachTheme_UsesGeneratedMaterialsAndBuildingsWithoutChangingCollision(int theme)
        {
            var actor = new GameObject("Art Map Test");
            try
            {
                var map = actor.AddComponent<PrototypeArenaPresentation>();
                map.Build(AssetDatabase.LoadAssetAtPath<StageEnvironmentData>("Assets/_Project/Data/Prototype/Environment_" + (2 + theme * 5).ToString("00") + ".asset"));
                var renderers = map.EnvironmentRoot.GetComponentsInChildren<SpriteRenderer>();
                var ground = renderers.First(renderer => renderer.gameObject.name == "Generated Ground Material");
                var expectedGround = map.Environment.HasAuthoredScenery && (theme == 1 || theme == 2)
                    ? ProductionArtCatalog.Material("Ground_Grass") : ProductionArtCatalog.Ground((TemporaryEnvironmentTheme)theme);
                Assert.That(ground.sprite.name, Is.EqualTo(expectedGround.name));
                Assert.That(ground.drawMode, Is.EqualTo(SpriteDrawMode.Simple));
                Assert.That(ground.size.x * ground.transform.lossyScale.x, Is.EqualTo(48f).Within(0.001f));
                Assert.That(ground.size.y * ground.transform.lossyScale.y, Is.EqualTo(48f).Within(0.001f));
                Assert.That(map.EnvironmentRoot.GetComponentsInChildren<BoxCollider2D>().Length, Is.EqualTo(Joseon.Gameplay.Stage.StageObstacleLayout.Create(map.Environment).Length * 9));
                var solidVisualCount = renderers.Count(renderer => renderer.gameObject.name.StartsWith("Solid ") ||
                    renderer.gameObject.name == "Generated Building" || renderer.gameObject.name == "Generated Camp Tent" ||
                    renderer.gameObject.name == "Generated Tree" || renderer.gameObject.name == "Supply Cart");
                Assert.That(solidVisualCount, Is.EqualTo(Joseon.Gameplay.Stage.StageObstacleLayout.Create(map.Environment).Length * 9),
                    "Every collision footprint must have one corresponding structure/terrain visual.");
                Assert.That(renderers.All(renderer => renderer.sortingOrder < 0), Is.True);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [TestCase(EnemyBehaviourType.InfantryContact, "Enemy_Infantry")]
        [TestCase(EnemyBehaviourType.SpearThrust, "Enemy_Spearman")]
        [TestCase(EnemyBehaviourType.ArcherProjectile, "Enemy_Archer")]
        [TestCase(EnemyBehaviourType.Charger, "Enemy_Charger")]
        [TestCase(EnemyBehaviourType.BurstArcher, "Enemy_BurstArcher")]
        [TestCase(EnemyBehaviourType.BossCommander, "Enemy_Commander")]
        public void EnemyArchetypes_ResolveDistinctGeneratedSprites(EnemyBehaviourType behaviour, string name)
        {
            Assert.That(ProductionArtCatalog.Enemy(behaviour, false).name, Is.EqualTo(name));
            Assert.That(ProductionArtCatalog.Enemy(behaviour, true).name, Is.EqualTo("Enemy_Commander"));
        }
    }
}
