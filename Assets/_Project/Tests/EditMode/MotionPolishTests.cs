using System;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class MotionPolishTests
    {
        [TestCase(EnemyBehaviourType.InfantryContact)] [TestCase(EnemyBehaviourType.SpearThrust)]
        [TestCase(EnemyBehaviourType.ArcherProjectile)] [TestCase(EnemyBehaviourType.Charger)]
        [TestCase(EnemyBehaviourType.BurstArcher)] [TestCase(EnemyBehaviourType.BossCommander)]
        public void EveryEnemyHasEighteenIsolatedDirectionalAttackFrames(EnemyBehaviourType type)
        {
            var sources = EnemyAnimationCatalog.Sources(type); Assert.That(sources.Length, Is.EqualTo(18));
            foreach (var prefix in new[] { "attackfront_", "attackside_", "attackback_" })
            {
                var sequence = sources.Where(s => s.name.StartsWith(prefix)).OrderBy(s => s.name).ToArray();
                Assert.That(sequence.Length, Is.EqualTo(6));
                for (var i = 0; i < 6; i++)
                {
                    Assert.That(sequence[i].name, Is.EqualTo(prefix + i));
                    Assert.That(PlayerAnimationCatalog.BodyPixels(sequence[i]), Is.EqualTo(PlayerAnimationCatalog.BodyPixels(sequence[0])).And.GreaterThan(32));
                    Assert.That(sequence[i].rect.height, Is.EqualTo(sequence[0].rect.height));
                }
            }
        }

        [TestCase(EnemyBehaviourType.InfantryContact)] [TestCase(EnemyBehaviourType.SpearThrust)]
        [TestCase(EnemyBehaviourType.ArcherProjectile)] [TestCase(EnemyBehaviourType.Charger)]
        [TestCase(EnemyBehaviourType.BurstArcher)] [TestCase(EnemyBehaviourType.BossCommander)]
        public void EnemyAttackIsDirectionalTimedPauseSafeAndPoolReusable(EnemyBehaviourType type)
        {
            var actor = Enemy(type);
            try
            {
                var visual = actor.GetComponent<EnemySpriteAnimation>(); var renderer = actor.GetComponent<SpriteRenderer>();
                foreach (var direction in new[] { Vector2.down, Vector2.right, Vector2.up, Vector2.left })
                {
                    visual.Cancel(); visual.Prepare(direction, .3f);
                    Assert.That(visual.CurrentFrame, Is.Zero); visual.Advance(.1f); visual.Apply(); Assert.That(visual.CurrentFrame, Is.EqualTo(1));
                    visual.Advance(.1f); visual.Apply(); Assert.That(visual.CurrentFrame, Is.EqualTo(2));
                    visual.Strike(direction); Assert.That(visual.CurrentFrame, Is.EqualTo(3));
                    var mesh = visual.ActiveMesh; visual.Advance(0f); visual.Apply(); Assert.That(visual.ActiveMesh, Is.SameAs(mesh));
                    visual.Face(-direction); Assert.That(visual.IsFacingLeft, Is.EqualTo(direction == Vector2.left));
                    visual.Advance(.08f); visual.Apply(); Assert.That(visual.CurrentFrame, Is.EqualTo(4));
                    visual.Strike(-direction); Assert.That(visual.CurrentFrame, Is.EqualTo(4), "No active strike rewinds.");
                    visual.Advance(.08f); visual.Apply(); Assert.That(visual.CurrentFrame, Is.EqualTo(5));
                    visual.Advance(.09f); visual.Apply(); Assert.That(visual.IsAttacking, Is.False); Assert.That(visual.CurrentFrame, Is.Zero);
                    Assert.That(visual.RenderedBodyHeight, Is.EqualTo(1f).Within(.001f));
                    Assert.That(renderer.forceRenderingOff, Is.True);
                }
                visual.Prepare(Vector2.right, .1f); visual.Advance(1f); Assert.That(visual.IsAttacking, Is.False);
                visual.Configure(EnemyBehaviourType.InfantryContact, true, ProductionArtCatalog.Enemy(type, true));
                Assert.That(renderer.sprite.texture.name, Is.EqualTo("Enemy_Commander_Attack_v6"));
                Assert.That(visual.CurrentFrame, Is.Zero);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void EnemyMeshesAreSharedBetweenPooledActors()
        {
            var a = Enemy(EnemyBehaviourType.SpearThrust); var b = Enemy(EnemyBehaviourType.SpearThrust);
            try
            {
                var va = a.GetComponent<EnemySpriteAnimation>(); var vb = b.GetComponent<EnemySpriteAnimation>();
                va.Strike(Vector2.right); vb.Strike(Vector2.right); Assert.That(va.ActiveMesh, Is.SameAs(vb.ActiveMesh));
                typeof(EnemySpriteAnimation).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(va, null);
                Assert.That(va.IsAttacking, Is.False); va.Apply();
                Assert.That(va.CurrentFrame, Is.Zero);
            }
            finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void PrimaryWeaponKeepsDistanceDrivenLegsAndRejectsSecondaryAnimations(int index)
        {
            var actor = Player(index);
            try
            {
                var visual = actor.GetComponent<PlayerSpriteFacingVisual>();
                foreach (var style in new[] { (WeaponBehaviourType)index })
                    foreach (var direction in new[] { Vector2.down, Vector2.right, Vector2.up, Vector2.left })
                    {
                        visual.CancelSpriteAttack(); visual.AdvanceGait(.3f, .1f);
                        visual.CommitSpriteAttack(style, direction); Assert.That(visual.UsesMovingAttackLegs, Is.True);
                        var first = visual.MovingLegFrameName;
                        visual.AdvanceGait(.4f, .1f); visual.ApplyFacing();
                        Assert.That(visual.MovingLegFrameName, Is.Not.EqualTo(first));
                        Assert.That(visual.CurrentAttackFrame, Is.EqualTo(3), "Foot phase must not advance attack timing.");
                        var paused = visual.MovingLegFrameName; visual.AdvanceGait(1f, 0); visual.AdvanceSpriteAttack(0); visual.ApplyFacing();
                        Assert.That(visual.MovingLegFrameName, Is.EqualTo(paused));
                        visual.AdvanceGait(0, .2f); visual.ApplyFacing(); Assert.That(visual.UsesMovingAttackLegs, Is.False);
                    }
                visual.CancelSpriteAttack();
                foreach (WeaponBehaviourType style in Enum.GetValues(typeof(WeaponBehaviourType)))
                    if (style != (WeaponBehaviourType)index)
                    {
                        Assert.That(visual.PrepareSpriteAttack(style, Vector2.right, .1f), Is.False);
                        Assert.That(visual.CommitSpriteAttack(style, Vector2.right), Is.False);
                    }
                actor.GetComponent<PlayerFacing>().SetFromMovement(Vector2.right);
                visual.AdvanceGait(0, .2f); visual.ApplyFacing(); Assert.That(visual.CurrentFrame, Is.Zero, "Stopping settles onto the contact pose.");
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void GeometryLayeringPreservesTotalAreaAndTextureCoordinates()
        {
            var source = new Mesh(); source.vertices = new[] { Vector3.zero, Vector3.up, new Vector3(1, 1, 0), Vector3.right };
            source.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            var region = new Rect(.25f, .25f, .5f, .5f);
            var inside = MotionMeshSlice.Crop(source, region, true); var outside = MotionMeshSlice.Crop(source, region, false);
            try
            {
                Assert.That(Area(inside), Is.EqualTo(.25f).Within(.00001f));
                Assert.That(Area(outside), Is.EqualTo(.75f).Within(.00001f));
                foreach (var uv in inside.uv.Concat(outside.uv))
                { Assert.That(uv.x, Is.InRange(0f, 1f)); Assert.That(uv.y, Is.InRange(0f, 1f)); }
            }
            finally { Object.DestroyImmediate(source); Object.DestroyImmediate(inside); Object.DestroyImmediate(outside); }
        }

        [TestCase(WeaponBehaviourType.SwordArc)] [TestCase(WeaponBehaviourType.SpearThrust)]
        [TestCase(WeaponBehaviourType.BowProjectile)] [TestCase(WeaponBehaviourType.MatchlockShot)]
        [TestCase(WeaponBehaviourType.OrbitCoins)] [TestCase(WeaponBehaviourType.FireArea)]
        [TestCase(WeaponBehaviourType.ThrownExplosion)]
        public void AllAttackClipsPreserveOriginalCoatDetailsWithoutChangingUvs(WeaponBehaviourType style)
        {
            foreach (var sprite in PlayerAnimationCatalog.Attack(style))
            {
                var full = PlayerAnimationCatalog.CreateSilhouetteMesh(sprite, sprite);
                var detail = PlayerAnimationCatalog.CreateSilhouetteMesh(sprite, sprite, true);
                try
                {
                    Assert.That(Area(detail), Is.GreaterThan(0f).And.LessThanOrEqualTo(Area(full) + .00001f));
                    foreach (var uv in detail.uv)
                    {
                        Assert.That(uv.x, Is.InRange(sprite.rect.xMin / sprite.texture.width, sprite.rect.xMax / sprite.texture.width));
                        Assert.That(uv.y, Is.InRange(sprite.rect.yMin / sprite.texture.height, sprite.rect.yMax / sprite.texture.height));
                    }
                }
                finally { Object.DestroyImmediate(full); Object.DestroyImmediate(detail); }
            }
        }

        private static float Area(Mesh mesh)
        {
            var v = mesh.vertices; var t = mesh.triangles; var result = 0f;
            for (var i = 0; i < t.Length; i += 3) result += Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).magnitude * .5f;
            return result;
        }
        private static GameObject Enemy(EnemyBehaviourType type)
        {
            var actor = new GameObject("Enemy Animation Test"); actor.AddComponent<SpriteRenderer>();
            var fallback = ProductionArtCatalog.Enemy(type, false);
            actor.AddComponent<PrototypeVisual>().Initialize(fallback, Color.white, 1f, 5);
            actor.AddComponent<EnemySpriteAnimation>().Configure(type, false, fallback); return actor;
        }
        private static GameObject Player(int index)
        {
            var actor = new GameObject("Moving Attack Test"); actor.AddComponent<SpriteRenderer>();
            var definition = TemporaryCharacterCatalog.Get(index);
            actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
            actor.AddComponent<PlayerFacing>(); actor.AddComponent<PlayerSpriteFacingVisual>().InitializeForCharacter(definition); return actor;
        }
    }
}
