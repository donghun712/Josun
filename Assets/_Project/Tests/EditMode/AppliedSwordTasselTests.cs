using System.IO;
using System.Linq;
using Joseon.Gameplay.Persistence;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class AppliedSwordTasselTests
    {
        [Test] public void CorrectedStaticAndDirectionalAssetsAreUsedByGameplayCatalog()
        {
            var definition = TemporaryCharacterCatalog.Get(0);
            Assert.That(definition.SpriteResourcePath, Is.EqualTo("PrototypeArt/Player_Sword_HandleTassel_v2"));
            Assert.That(definition.WalkSheetResourcePath, Is.EqualTo("PrototypeArt/Player_Sword_WalkSheet_HandleTassel_v3"));
            Assert.That(Resources.Load<Sprite>(definition.SpriteResourcePath), Is.Not.Null);
            var frames = Resources.LoadAll<Sprite>(definition.WalkSheetResourcePath);
            Assert.That(frames.Length, Is.EqualTo(12));
            foreach (var direction in new[] { "front", "side", "back" })
                for (var i = 0; i < 4; i++) Assert.That(frames.Count(s => s.name == direction + "_" + i), Is.EqualTo(1));
            Assert.That(Resources.Load<Sprite>("PrototypeArt/Player_Sword"), Is.Not.Null, "Original image must remain available.");
            Assert.That(Resources.LoadAll<Sprite>("PrototypeArt/Player_Sword_WalkSheet_v1").Length, Is.EqualTo(12));
        }

        [Test] public void EveryActiveViewContainsPommelTasselAndSideBladeTipsAreBare()
        {
            var definition = TemporaryCharacterCatalog.Get(0);
            var frames = Resources.LoadAll<Sprite>(definition.WalkSheetResourcePath);
            var readable = new Texture2D(2, 2);
            try
            {
                readable.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(frames[0].texture)));
                foreach (var frame in frames)
                {
                    var front = frame.name.StartsWith("front_"); var side = frame.name.StartsWith("side_");
                    Assert.That(CountRed(readable, frame.rect, front ? .38f : side ? .25f : .35f,
                        front ? .55f : side ? .39f : .54f, side ? .64f : .52f, side ? .80f : .70f),
                        Is.GreaterThan(8), "Missing grip/pommel cord or tassel: " + frame.name);
                    if (side)
                    {
                        Assert.That(CountRed(readable, frame.rect, .82f, .99f, .43f, .77f), Is.Zero, "Blade-tip tassel: " + frame.name);
                        Assert.That(CountRed(readable, frame.rect, .01f, .14f, .65f, .80f), Is.Zero, "Scabbard-end tassel: " + frame.name);
                    }
                    if (frame.name.StartsWith("back_"))
                        // Stop above the red coat hem, which rises in the stepped poses.
                        Assert.That(CountRed(readable, frame.rect, .73f, .88f, .63f, .70f), Is.Zero, "Extra free-hand/sheath ornament: " + frame.name);
                }
            }
            finally { Object.DestroyImmediate(readable); }
        }

        [Test] public void StaticSwordHasPommelCordAndNoSheathDecoration()
        {
            var source = Resources.Load<Sprite>(TemporaryCharacterCatalog.Get(0).SpriteResourcePath);
            var readable = new Texture2D(2, 2);
            try
            {
                readable.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(source.texture)));
                var rect = new Rect(0, 0, readable.width, readable.height);
                Assert.That(CountRed(readable, rect, .40f, .47f, .52f, .63f), Is.GreaterThan(20));
                Assert.That(CountRed(readable, rect, .70f, .83f, .64f, .76f), Is.Zero);
                Assert.That(CountRed(readable, rect, .03f, .23f, .75f, .86f), Is.Zero);
            }
            finally { Object.DestroyImmediate(readable); }
        }

        private static int CountRed(Texture2D texture, Rect rect, float left, float right, float top, float bottom)
        {
            var pixels = texture.GetPixels32(); var count = 0;
            for (var y = Mathf.CeilToInt(rect.y + rect.height * (1 - bottom)); y < rect.y + rect.height * (1 - top); y++)
                for (var x = Mathf.CeilToInt(rect.x + rect.width * left); x < rect.x + rect.width * right; x++)
                {
                    var pixel = pixels[y * texture.width + x];
                    if (pixel.a > 128 && pixel.r > 70 && pixel.r > pixel.g * 2.3f &&
                        pixel.r > pixel.b * 1.3f && pixel.b > pixel.g * 1.1f) count++;
                }
            return count;
        }
    }
}
