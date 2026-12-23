using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class PresentationPolishTests
    {
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void PolishedTerrain_QuietsGroundFeathersOnlyShortEdgesAndSharesOneMaterial(int theme)
        {
            var actor = new GameObject("Polish Map Test");
            try
            {
                var map = actor.AddComponent<PrototypeArenaPresentation>();
                map.Build(AssetDatabase.LoadAssetAtPath<StageEnvironmentData>("Assets/_Project/Data/Prototype/Environment_" + (2 + theme * 5).ToString("00") + ".asset"));
                var terrain = map.EnvironmentRoot.GetComponentsInChildren<SpriteRenderer>().Where(r => r.GetComponent<TerrainPolishVisual>() != null).ToArray();
                Assert.That(terrain.Select(r => r.sharedMaterial).Distinct().Count(), Is.EqualTo(1));
                Assert.That(terrain[0].sharedMaterial.shader.name, Is.EqualTo("Joseon/Terrain Polish"));
                foreach (var renderer in terrain)
                {
                    var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block);
                    var feather = block.GetVector("_Feather"); var size = block.GetVector("_WorldSize");
                    var rect = block.GetVector("_TextureRect");
                    Assert.That(rect.z, Is.EqualTo(.25f).Within(.001f)); Assert.That(rect.w, Is.EqualTo(.5f).Within(.001f));
                    Assert.That(renderer.sprite.bounds.size.x * renderer.transform.lossyScale.x, Is.EqualTo(size.x).Within(.001f));
                    Assert.That(renderer.sprite.bounds.size.y * renderer.transform.lossyScale.y, Is.EqualTo(size.y).Within(.001f));
                    if (renderer.name == "Generated Ground Material")
                    {
                        Assert.That(feather, Is.EqualTo(Vector4.zero));
                        Assert.That(block.GetFloat("_Contrast"), Is.EqualTo(TerrainPolishVisual.GroundContrast));
                    }
                    else
                    {
                        var edgeWidth = renderer.GetComponent<TerrainPolishVisual>().ConfiguredEdgeWidth;
                        Assert.That(feather.x, Is.EqualTo(size.x >= 48f ? 0f : edgeWidth / size.x).Within(.0001f));
                        Assert.That(feather.y, Is.EqualTo(size.y >= 48f ? 0f : edgeWidth / size.y).Within(.0001f));
                    }
                }
                Assert.That(map.GridLineCount, Is.Zero);
                map.UpdateVisibleChunks(new Vector2(240f, -192f));
                Assert.That(map.EnvironmentRoot.GetComponentsInChildren<SpriteRenderer>().Where(r => r.GetComponent<TerrainPolishVisual>() != null).All(r =>
                {
                    var properties = new MaterialPropertyBlock(); r.GetPropertyBlock(properties);
                    return properties.GetVector("_TextureRect").z > .24f;
                }), Is.True, "Cloned/repositioned terrain chunks retain per-sprite material settings.");
                Assert.That(map.EnvironmentRoot.GetComponentsInChildren<BoxCollider2D>().Length, Is.EqualTo(Joseon.Gameplay.Stage.StageObstacleLayout.Create(map.Environment).Length * 9));
                Assert.That(map.EnvironmentRoot.GetComponentsInChildren<Transform>().Any(t => t.name == "Courtyard Joint" || t.name == "Path Seam" || t.name == "Courtyard Paving"), Is.False);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void CosmeticMarkers_ReconfigureWithoutAddingChildrenOrChangingActorScale()
        {
            var actor = new GameObject("Marker Pool Test");
            try
            {
                actor.AddComponent<SpriteRenderer>(); var visual = actor.AddComponent<PrototypeVisual>();
                foreach (var name in new[] { "Pickup_Chest", "Pickup_Collectible", "Pickup_Healing", "Pickup_Magnet", "Pickup_Currency" })
                {
                    visual.Initialize(ProductionArtCatalog.Pickup(name), Color.white, .58f, 7); var scale = actor.transform.localScale;
                    PrototypeGroundMarker.ForPickup(actor, name, 7);
                    Assert.That(actor.transform.localScale, Is.EqualTo(scale));
                    Assert.That(actor.transform.childCount, Is.EqualTo(1));
                    Assert.That(actor.GetComponentsInChildren<Collider2D>().Length, Is.Zero);
                    var marker = actor.GetComponent<PrototypeGroundMarker>(); var renderer = actor.transform.GetChild(0).GetComponent<SpriteRenderer>();
                    Assert.That(renderer.bounds.size.x, Is.EqualTo(marker.WorldSize.x).Within(.001f));
                    Assert.That(renderer.bounds.size.y, Is.EqualTo(marker.WorldSize.y).Within(.001f));
                    Assert.That(renderer.color, Is.EqualTo(PrototypeGroundMarker.PickupColor(name)));
                    Assert.That(renderer.sortingOrder, Is.EqualTo(6));
                    marker.SetVisible(false); Assert.That(renderer.enabled, Is.False);
                    PrototypeGroundMarker.ForPickup(actor, name, 7); Assert.That(renderer.enabled, Is.True);
                }
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void PolishShaders_AreResourcesAndHaveNoImportErrors()
        {
            foreach (var name in new[] { "TerrainPolish", "GroundMarker" })
            {
                var shader = Resources.Load<Shader>("ProductionArt/" + name);
                Assert.That(shader, Is.Not.Null);
                Assert.That(ShaderUtil.GetShaderMessages(shader).Any(message => message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error), Is.False);
            }
        }
    }
}
