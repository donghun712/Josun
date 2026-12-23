using System.Collections.Generic;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Joseon.Core.Tests
{
    public sealed class RangedProjectileVisualTests
    {
        private readonly List<GameObject> actors = new List<GameObject>();
        private GameObject Actor() { var actor = new GameObject("Ranged visual test"); actors.Add(actor); return actor; }
        [TearDown] public void TearDown() { foreach (var actor in actors) if (actor != null) Object.DestroyImmediate(actor); actors.Clear(); }

        [TestCase(false)] [TestCase(true)]
        public void HistoricalArrowUsesNaturalPaletteAndSlenderPoint(bool hostile)
        {
            var pixels = RangedProjectileArt.CreateArrowPixels(hostile);
            Assert.That(pixels.Length, Is.EqualTo(64 * 24));
            var visible = 0; var feathers = 0; var hostileBindings = 0;
            for (var y = 0; y < 24; y++) for (var x = 0; x < 64; x++)
            {
                var pixel = pixels[y * 64 + x];
                if (pixel.a == 0) continue;
                visible++;
                Assert.That(pixel.r, Is.GreaterThanOrEqualTo(pixel.g));
                Assert.That(pixel.g, Is.GreaterThanOrEqualTo(pixel.b), "No blue/cyan arrow pixels.");
                if (x < 18 && pixel.r > 200 && pixel.g > 200) feathers++;
                if (pixel.r == 177 && pixel.g == 63 && pixel.b == 43) hostileBindings++;
                if (x >= 48) Assert.That(Mathf.Abs(y - 11.5f), Is.LessThanOrEqualTo(3.5f));
            }
            Assert.That(visible, Is.GreaterThan(180));
            Assert.That(feathers, Is.GreaterThan(4));
            Assert.That(hostileBindings > 0, Is.EqualTo(hostile));
            Assert.That(pixels[11 * 64 + 62].a, Is.EqualTo(255), "Front tip still coincides with the sweep origin.");
            Assert.That(pixels[11 * 64 + 63].a, Is.Zero, "No art extends ahead of the collision tip.");
        }

        [TestCase(false)] [TestCase(true)]
        public void ArrowSilhouetteIsCachedAndTipAnchored(bool hostile)
        {
            var sprite = RangedProjectileArt.Arrow(hostile);
            Assert.That(RangedProjectileArt.Arrow(hostile), Is.SameAs(sprite));
            Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(sprite.rect.width / sprite.rect.height, Is.GreaterThan(2));
            Assert.That(sprite.pivot.x, Is.EqualTo(62f));
            Assert.That(RangedProjectileArt.Arrow(!hostile), Is.Not.SameAs(sprite));
        }

        [TestCase(.07f, false)] [TestCase(.35f, true)] [TestCase(2f, false)]
        public void ArrowWorldSizeAndLayerDoNotDependOnOwnerScale(float scale, bool hostile)
        {
            var owner = Actor(); owner.transform.localScale = Vector3.one * scale;
            var arrow = Actor(); arrow.transform.SetParent(owner.transform, false);
            var renderer = arrow.AddComponent<SpriteRenderer>();
            RangedProjectileArt.ApplyArrow(renderer, hostile, .1f);
            Assert.That(renderer.sprite.bounds.size.x * arrow.transform.lossyScale.x, Is.EqualTo(.88f).Within(.001f));
            Assert.That(renderer.sprite.bounds.size.y * arrow.transform.lossyScale.y, Is.EqualTo(.2f).Within(.001f));
            Assert.That(arrow.GetComponent<SortingGroup>().sortAtRoot, Is.True);
            Assert.That(arrow.GetComponent<SortingGroup>().sortingOrder, Is.EqualTo(30004));
        }

        [Test] public void GunWarningIsOneThinRedLineWithoutFilledBox()
        {
            var owner = Actor(); owner.transform.position = Vector3.up; owner.transform.localScale = Vector3.one * .07f;
            var warning = PrototypeAttackTelegraph.Create(owner.transform, "Warning", Color.yellow);
            warning.SetStyle(AttackTelegraphStyle.ThinAimLine); warning.Show(Vector2.right, 9, .4f);
            var line = warning.GetComponentInChildren<LineRenderer>();
            Assert.That(warning.IsVisible, Is.True); Assert.That(warning.GetComponent<SpriteRenderer>().enabled, Is.False);
            Assert.That(line.positionCount, Is.EqualTo(2)); Assert.That(line.loop, Is.False);
            Assert.That(line.widthMultiplier, Is.EqualTo(.018f)); Assert.That(line.startColor.r, Is.GreaterThan(line.startColor.g * 5));
            Assert.That(line.GetPosition(0), Is.EqualTo(Vector3.up)); Assert.That(line.GetPosition(1), Is.EqualTo(new Vector3(9, 1)));
            Assert.That(warning.WorldWidth, Is.EqualTo(.4f));
            var count = warning.GetComponentsInChildren<Renderer>().Length;
            for (var i = 0; i < 30; i++) warning.Show(Vector2.up, 9, .4f);
            Assert.That(warning.GetComponentsInChildren<Renderer>().Length, Is.EqualTo(count));
            warning.Hide(); Assert.That(warning.IsVisible, Is.False); Assert.That(line.enabled, Is.False);
        }

        [TestCase(false)] [TestCase(true)]
        public void PooledRangedWarningCanReturnToOriginalMeleeBox(bool hostile)
        {
            var owner = Actor(); owner.transform.localScale = Vector3.one * .07f;
            var warning = PrototypeAttackTelegraph.Create(owner.transform, "Warning", Color.white);
            var renderer = warning.GetComponent<SpriteRenderer>(); var square = renderer.sprite;
            warning.Show(Vector2.right, 1.35f, .55f);
            warning.SetStyle(AttackTelegraphStyle.ArrowMarker, hostile); warning.Show(Vector2.up, 5, .2f);
            Assert.That(renderer.sprite, Is.SameAs(RangedProjectileArt.Arrow(hostile)));
            Assert.That(warning.GetComponentInChildren<LineRenderer>().enabled, Is.False);
            warning.SetStyle(AttackTelegraphStyle.AreaBox); warning.Show(Vector2.right, 1.35f, .55f);
            Assert.That(renderer.sprite, Is.SameAs(square)); Assert.That(renderer.enabled, Is.True);
            Assert.That(warning.transform.lossyScale.x, Is.EqualTo(1.35f).Within(.001f));
            Assert.That(warning.transform.lossyScale.y, Is.EqualTo(.55f).Within(.001f));
            Assert.That(warning.GetComponentInChildren<LineRenderer>().positionCount, Is.EqualTo(4));
        }

        [TestCase(false)] [TestCase(true)]
        public void RenderedArrowStillHitsOnceAndReturnsOnce(bool hostile)
        {
            var shotActor = Actor(); var renderer = shotActor.AddComponent<SpriteRenderer>();
            var target = Actor(); target.transform.position = Vector3.right * 2;
            target.AddComponent<CircleCollider2D>().radius = .1f;
            var health = target.AddComponent<Health>(); health.Initialize(hostile ? CombatTeam.Player : CombatTeam.Enemy, 100);
            Physics2D.SyncTransforms(); var releases = 0;
            if (hostile)
            {
                var shot = shotActor.AddComponent<EnemyProjectile>();
                shot.Launch(Vector2.zero, Vector2.right, 10, 10, 5, .1f, _ => releases++);
                shot.Advance(0); Assert.That(shotActor.transform.position, Is.EqualTo(Vector3.zero));
                shot.Advance(.3f); shot.Advance(.3f); shot.Cancel();
            }
            else
            {
                var shot = shotActor.AddComponent<ArrowProjectile>();
                shot.Launch(Vector2.zero, Vector2.right, 10, 10, 5, .1f, "weapon.bow", _ => releases++);
                renderer.color = Color.red;
                shot.Cancel(); releases = 0;
                shot.Launch(Vector2.zero, Vector2.right, 10, 10, 5, .1f, "weapon.bow", _ => releases++);
                Assert.That(renderer.color, Is.EqualTo(Color.white));
                shot.Advance(.3f); shot.Advance(.3f); shot.Cancel();
            }
            Assert.That(renderer.sprite, Is.SameAs(RangedProjectileArt.Arrow(hostile)));
            Assert.That(health.CurrentHealth, Is.EqualTo(90)); Assert.That(releases, Is.EqualTo(1));
        }

        [Test] public void MatchlockBallIsRoundAndTracerIsShort()
        {
            var shot = Actor().AddComponent<MatchlockShotVisual>(); shot.Show(Vector2.zero, Vector2.right, 10); shot.Advance(.08f);
            var bullet = shot.transform.Find("Bright matchlock bullet").GetComponent<SpriteRenderer>();
            var rim = shot.transform.Find("Lead ball dark rim").GetComponent<SpriteRenderer>();
            Assert.That(bullet.transform.localScale.x, Is.EqualTo(bullet.transform.localScale.y));
            Assert.That(rim.transform.localScale.x, Is.GreaterThan(bullet.transform.localScale.x));
            var tracer = shot.transform.Find("Shot golden tracer").GetComponent<LineRenderer>();
            Assert.That(Vector3.Distance(tracer.GetPosition(0), tracer.GetPosition(1)), Is.EqualTo(.65f).Within(.001f));
            shot.Hide(); foreach (var renderer in shot.GetComponentsInChildren<Renderer>()) Assert.That(renderer.enabled, Is.False);
        }
    }
}
