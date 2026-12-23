using System.Linq;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class NavalShipVisualRevisionTests
    {
        [TestCase("Ships_v1", 4, 2, true)]
        [TestCase("EnemyShips_v3", 4, 2, true)]
        [TestCase("SeaTerrain_v2", 2, 2, false)]
        [TestCase("Icons_v2", 4, 3, false)]
        public void BakedCellsMatchImportedPixels(string atlas, int columns, int rows, bool hulls)
        {
            var file = Resources.Load<TextAsset>(NavalArtCatalog.Root + "CellMetrics");
            Assert.That(file, Is.Not.Null);
            var baked = JsonUtility.FromJson<NavalArtCatalog.MetricsFile>(file.text).atlases.Single(a => a.name == atlas);
            var measured = NavalArtCatalog.BakeAtlas(atlas, columns, rows, hulls);
            Assert.That(baked.cells.Length, Is.EqualTo(measured.cells.Length));
            for (var i = 0; i < measured.cells.Length; i++)
            {
                Assert.That(baked.cells[i].rect, Is.EqualTo(measured.cells[i].rect));
                Assert.That(baked.cells[i].area, Is.EqualTo(measured.cells[i].area).Within(.000001));
                Assert.That((baked.cells[i].center - measured.cells[i].center).magnitude, Is.LessThan(.000001));
                Assert.That((baked.cells[i].size - measured.cells[i].size).magnitude, Is.LessThan(.000001));
            }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void FourDirectionsMatchCoverageWithoutStretchingOrChangingActorScale(int kind)
        {
            var g = new GameObject("Hull scale verification");
            try
            {
                var visual = g.AddComponent<NavalShipVisual>(); visual.Configure(kind >= 2, kind == 3); if (kind == 1) visual.SetTurtle();
                var areas = new float[4]; var opaqueAreas = new float[4];
                for (var direction = 0; direction < 4; direction++)
                {
                    visual.RenderPose(direction, 0, false);
                    var hull = g.GetComponentsInChildren<SpriteRenderer>().Single(r => r.name == "Ship hull");
                    areas[direction] = visual.ProjectedHullArea;
                    Assert.That(areas[direction], Is.GreaterThan(1));
                    var projection = NavalArtCatalog.Projection(hull.sprite);
                    Assert.That(projection.Area / (projection.Bounds.size.x * projection.Bounds.size.y), Is.GreaterThan(.5f), "A detached atlas neighbor must not inflate hull bounds.");
                    Assert.That(hull.transform.localScale.x, Is.EqualTo(hull.transform.localScale.y).Within(.00001));
                    Assert.That(g.transform.localScale, Is.EqualTo(Vector3.one), "Physics and motor scale stay unchanged.");
                    Assert.That(Vector3.Distance(visual.HullWorldBounds.center, g.transform.position), Is.LessThan(.0001f), "Pennants do not move the hull off its actor center.");
                    // Independently count all solid raster pixels, including flags and narrow ends.
                    var rect = hull.sprite.rect; var pixels = hull.sprite.texture.GetPixels32(); var count = 0;
                    for (var y = (int)rect.y; y < (int)rect.yMax; y++) for (var x = (int)rect.x; x < (int)rect.xMax; x++)
                        if (pixels[y * hull.sprite.texture.width + x].a >= 128) count++;
                    opaqueAreas[direction] = count / Mathf.Pow(hull.sprite.pixelsPerUnit, 2) * Mathf.Pow(hull.transform.localScale.x, 2);
                }
                Assert.That(areas.Max() / areas.Min(), Is.LessThan(1.001f));
                Assert.That(opaqueAreas.Max() / opaqueAreas.Min(), Is.LessThan(1.15f), "Full visible ship coverage should also remain comparable.");
            }
            finally { Object.DestroyImmediate(g); }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void NoOarsReturnWhenMovingTurningEvolvingOrReusingShips(int kind)
        {
            var g = new GameObject("No-oar regression");
            try
            {
                var legacy = new GameObject("Physical oar 0"); legacy.transform.SetParent(g.transform); var oldLine = legacy.AddComponent<LineRenderer>();
                var attack = new GameObject("Keep weapon telegraph"); attack.transform.SetParent(g.transform); var attackLine = attack.AddComponent<LineRenderer>();
                var visual = g.AddComponent<NavalShipVisual>(); visual.Configure(kind >= 2, kind == 3);
                if (kind == 1) visual.SetTurtle();
                for (var direction = 0; direction < 4; direction++) for (var sample = 0; sample < 12; sample++)
                {
                    visual.RenderPose(direction, sample * .5f, sample % 2 == 0);
                    Assert.That(oldLine.enabled, Is.False); Assert.That(visual.OarCount, Is.Zero);
                    Assert.That(attackLine.enabled, Is.True, "Do not hide weapon/projectile lines.");
                    Assert.That(g.GetComponentsInChildren<LineRenderer>().Length, Is.EqualTo(2), "No new oar primitives are allocated.");
                }
                visual.Configure(kind >= 2, kind == 3); Assert.That(oldLine.enabled, Is.False);
            }
            finally { Object.DestroyImmediate(g); }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void ScaledMouthAndPortsStayOnTheSameVisibleHull(int direction)
        {
            var g = new GameObject("Socket verification"); g.transform.position = new Vector3(3, -2);
            try
            {
                var visual = g.AddComponent<NavalShipVisual>(); visual.Configure(); visual.SetTurtle(); visual.RenderPose(direction, 0, false);
                var hull = g.GetComponentsInChildren<SpriteRenderer>().Single(r => r.name == "Ship hull");
                var expected = (Vector2)hull.transform.TransformPoint(NavalShipVisual.MouthOffset(direction, 1));
                Assert.That(Vector2.Distance(visual.Mouth, expected), Is.LessThan(.0001f));
                Assert.That(Vector2.Dot(visual.Mouth - (Vector2)g.transform.position, visual.BowDirection), Is.GreaterThan(0));
                var localLeft = hull.transform.InverseTransformPoint(visual.Port(true)); var localRight = hull.transform.InverseTransformPoint(visual.Port(false));
                Assert.That(Vector3.Distance(localLeft, -localRight), Is.LessThan(.0001f));
                Assert.That(hull.bounds.Contains(visual.Mouth), Is.True, "Flame starts at the hull/dragon mouth, not detached in the water.");
            }
            finally { Object.DestroyImmediate(g); }
        }
        [TestCase(false)] [TestCase(true)]
        public void EnemyArtUsesTheMuseumBasedRevision(bool commander)
        {
            for (var direction = 0; direction < 4; direction++)
                Assert.That(NavalArtCatalog.EnemyHull(commander, direction).name, Does.StartWith("EnemyShips_v3/"));
        }
    }
}
