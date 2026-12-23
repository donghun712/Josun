using System.Linq;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class ReviewedSideWalkTests
    {
        private const string Path = "Assets/_Project/ArtReview/Player_Sword_SideWalk_candidate_v4.png";
        private static Sprite[] Frames => AssetDatabase.LoadAllAssetsAtPath(Path).OfType<Sprite>().ToArray();

        [Test] public void SwordTasselsAreAtHandlePommelsNotBladeTipsOrScabbards()
        {
            var texture = new Texture2D(2, 2);
            try
            {
                Assert.That(texture.LoadImage(System.IO.File.ReadAllBytes(Path)), Is.True);
                var pixels = texture.GetPixels32();
                for (var frame = 0; frame < 8; frame++)
                {
                    var originX = frame % 4 * texture.width / 4;
                    var originY = (1 - frame / 4) * texture.height / 2;
                    var width = texture.width / 4; var height = texture.height / 2;
                    int CountRed(float left, float right, float top, float bottom)
                    {
                        var count = 0;
                        for (var y = Mathf.CeilToInt(height * (1 - bottom)); y < height * (1 - top); y++)
                            for (var x = Mathf.CeilToInt(width * left); x < width * right; x++)
                            {
                                var pixel = pixels[(originY + y) * texture.width + originX + x];
                                // Exclude brown scabbard and gold fittings; red cloth has more blue than green.
                                if (pixel.a > 128 && pixel.r > 70 && pixel.r > pixel.g * 2.3f &&
                                    pixel.r > pixel.b * 1.3f && pixel.b > pixel.g * 1.1f) count++;
                            }
                        return count;
                    }
                    Assert.That(CountRed(.31f, .39f, .62f, .73f), Is.GreaterThan(20), "Missing pommel tassel in frame " + frame);
                    Assert.That(CountRed(.79f, .99f, .43f, .72f), Is.Zero, "Tassel at blade tip in frame " + frame);
                    Assert.That(CountRed(.08f, .18f, .63f, .78f), Is.Zero, "Tassel at scabbard end in frame " + frame);
                }
            }
            finally { Object.DestroyImmediate(texture); }
        }

        [Test] public void CandidateHasEightOrderedFramesWithSharedCanvasAndAnchor()
        {
            var frames = Frames.OrderBy(s => s.name).ToArray();
            Assert.That(frames.Length, Is.EqualTo(8));
            for (var i = 0; i < 8; i++)
            {
                Assert.That(frames[i].name, Is.EqualTo("walkside_" + i));
                Assert.That(frames[i].rect.size, Is.EqualTo(frames[0].rect.size));
                Assert.That(frames[i].pivot, Is.EqualTo(frames[0].pivot));
            }
            Assert.That(frames.Select(s => s.rect.position).Distinct().Count(), Is.EqualTo(8));
        }

        [Test] public void RawInitializationKeepsFallbackAndReviewSourceOutsideResources()
        {
            var actor = CreatePlayer();
            try
            {
                Assert.That(actor.GetComponent<PlayerSpriteFacingVisual>().HasReviewedSideWalk, Is.False);
                Assert.That(Resources.LoadAll<Sprite>("PrototypeArt/Player_Sword_WalkSheet_v1").Length, Is.EqualTo(12));
                Assert.That(Resources.Load<Sprite>("ArtReview/Player_Sword_SideWalk_candidate_v4"), Is.Null);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test] public void OptInWalkUsesAllEightSpritesWithoutWarpOrCrossFade()
        {
            var actor = CreatePlayer();
            try
            {
                var visual = actor.GetComponent<PlayerSpriteFacingVisual>(); var renderer = actor.GetComponent<SpriteRenderer>();
                visual.InitializeReviewedSideWalk(Frames); visual.AdvanceGait(.001f, .1f);
                var names = new System.Collections.Generic.HashSet<string>();
                for (var i = 0; i < 8; i++)
                {
                    visual.ApplyFacing(); names.Add(renderer.sprite.name);
                    var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block);
                    Assert.That(block.GetVector("_Gait").y, Is.Zero);
                    Assert.That(block.GetFloat("_FrameBlend"), Is.EqualTo(1f));
                    Assert.That(renderer.bounds.size.y, Is.EqualTo(1.15f).Within(.001f));
                    visual.AdvanceGait(PlayerSpriteFacingVisual.StrideDistance / 8f, .125f);
                }
                Assert.That(names.Count, Is.EqualTo(8));
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test] public void MirrorAndDirectionChangesPreservePhaseAndFallback()
        {
            var actor = CreatePlayer();
            try
            {
                var visual = actor.GetComponent<PlayerSpriteFacingVisual>(); var facing = actor.GetComponent<PlayerFacing>();
                visual.InitializeReviewedSideWalk(Frames); visual.AdvanceGait(.7f, .2f); visual.ApplyFacing();
                var phase = visual.GaitPhase; var sprite = actor.GetComponent<SpriteRenderer>().sprite;
                facing.SetFromMovement(Vector2.left); visual.ApplyFacing();
                Assert.That(visual.IsFacingLeft, Is.True); Assert.That(actor.GetComponent<SpriteRenderer>().sprite, Is.SameAs(sprite));
                facing.SetFromMovement(Vector2.up); visual.ApplyFacing();
                Assert.That(visual.UsesReviewedSideWalk, Is.False); Assert.That(visual.CurrentFrame, Is.Zero);
                facing.SetFromMovement(Vector2.right); visual.ApplyFacing();
                Assert.That(visual.UsesReviewedSideWalk, Is.True); Assert.That(visual.GaitPhase, Is.EqualTo(phase));
                Assert.That(actor.GetComponent<SpriteRenderer>().sprite, Is.SameAs(sprite));
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test] public void PauseAndBlockedDisplacementDoNotAdvanceRealFrames()
        {
            var actor = CreatePlayer();
            try
            {
                var visual = actor.GetComponent<PlayerSpriteFacingVisual>(); visual.InitializeReviewedSideWalk(Frames);
                visual.AdvanceGait(.7f, .2f); visual.ApplyFacing(); var frame = visual.CurrentFrame;
                visual.AdvanceGait(1f, 0f); visual.ApplyFacing(); Assert.That(visual.CurrentFrame, Is.EqualTo(frame));
                visual.AdvanceGait(0f, .5f); visual.ApplyFacing(); Assert.That(visual.CurrentFrame, Is.EqualTo(frame));
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test] public void InvalidSequenceDoesNotReplaceValidAnimation()
        {
            var actor = CreatePlayer();
            try
            {
                var visual = actor.GetComponent<PlayerSpriteFacingVisual>(); visual.InitializeReviewedSideWalk(Frames);
                var sprite = actor.GetComponent<SpriteRenderer>().sprite;
                Assert.Throws<System.ArgumentException>(() => visual.InitializeReviewedSideWalk(Frames.Take(7).ToArray()));
                Assert.Throws<System.ArgumentException>(() => visual.InitializeReviewedSideWalk(Enumerable.Repeat(Frames[0], 8).ToArray()));
                Assert.That(actor.GetComponent<SpriteRenderer>().sprite, Is.SameAs(sprite));
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test] public void GameplayTestCopyPreservesCandidatePixelsAndEightFrameLayout()
        {
            const string applied = "Assets/_Project/Resources/PrototypeArt/Player_Sword_SideWalk_Test_v4.png";
            CollectionAssert.AreEqual(System.IO.File.ReadAllBytes(Path), System.IO.File.ReadAllBytes(applied));
            var frames = Resources.LoadAll<Sprite>(TemporaryCharacterCatalog.Get(0).SideWalkResourcePath).OrderBy(s => s.name).ToArray();
            var source = Frames.OrderBy(s => s.name).ToArray();
            Assert.That(frames.Length, Is.EqualTo(8));
            for (var i = 0; i < 8; i++)
            {
                Assert.That(frames[i].name, Is.EqualTo(source[i].name));
                Assert.That(frames[i].rect, Is.EqualTo(source[i].rect));
                Assert.That(frames[i].pivot, Is.EqualTo(source[i].pivot));
            }
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void GameplayCatalogEnablesEightFrameSideCycleForEveryCharacter(int index)
        {
            var definition = TemporaryCharacterCatalog.Get(index);
            var actor = new GameObject("Gameplay Animation Startup Test"); actor.AddComponent<SpriteRenderer>();
            try
            {
                actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
                var facing = actor.AddComponent<PlayerFacing>(); facing.SetFromMovement(Vector2.right);
                var visual = actor.AddComponent<PlayerSpriteFacingVisual>(); visual.InitializeForCharacter(definition);
                Assert.That(visual.HasReviewedSideWalk, Is.True);
                Assert.That(visual.UsesReviewedSideWalk, Is.True);
                Assert.That(actor.GetComponent<SpriteRenderer>().sprite.name, Does.StartWith("walkside_"));
                facing.SetFromMovement(Vector2.up); visual.ApplyFacing();
                Assert.That(visual.UsesReviewedSideWalk, Is.False);
                Assert.That(actor.GetComponent<SpriteRenderer>().sprite.name, Does.StartWith("walkback_"));
            }
            finally { Object.DestroyImmediate(actor); }
        }

        private static GameObject CreatePlayer()
        {
            var actor = new GameObject("Reviewed Animation Test"); actor.AddComponent<SpriteRenderer>();
            var definition = TemporaryCharacterCatalog.Get(0);
            actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
            actor.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            actor.AddComponent<PlayerSpriteFacingVisual>().Initialize(Resources.LoadAll<Sprite>(definition.WalkSheetResourcePath));
            return actor;
        }
    }
}
