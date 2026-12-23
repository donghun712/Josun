using System;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class FullPlayerMotionTests
    {
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void FourCharactersHaveCompleteOrderedFrontBackWalks(int index)
        {
            var frames = PlayerAnimationCatalog.Walk(index);
            Assert.That(frames.Length, Is.EqualTo(12));
            VerifyClip(frames, "walkfront_"); VerifyClip(frames, "walkback_");
        }

        [TestCase(WeaponBehaviourType.SwordArc)] [TestCase(WeaponBehaviourType.SpearThrust)]
        [TestCase(WeaponBehaviourType.BowProjectile)] [TestCase(WeaponBehaviourType.MatchlockShot)]
        [TestCase(WeaponBehaviourType.OrbitCoins)] [TestCase(WeaponBehaviourType.FireArea)]
        [TestCase(WeaponBehaviourType.ThrownExplosion)]
        public void EveryWeaponHasSixFrontSideBackAttackFrames(WeaponBehaviourType style)
        {
            var frames = PlayerAnimationCatalog.Attack(style);
            Assert.That(frames.Length, Is.EqualTo(18));
            VerifyClip(frames, "attackfront_"); VerifyClip(frames, "attackside_"); VerifyClip(frames, "attackback_");
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void GameplayStartupUsesSixFramesBothViewsWithoutWarpOrSizeChange(int index)
        {
            var actor = Actor(index);
            try
            {
                var visual = actor.GetComponent<PlayerSpriteFacingVisual>(); var renderer = actor.GetComponent<SpriteRenderer>();
                Assert.That(visual.HasFrontBackWalk, Is.True);
                foreach (var view in new[] { Vector2.down, Vector2.up })
                {
                    actor.GetComponent<PlayerFacing>().SetFromMovement(view);
                    var names = new System.Collections.Generic.HashSet<string>();
                    for (var i = 0; i < 6; i++)
                    {
                        visual.ApplyFacing(); names.Add(renderer.sprite.name);
                        var source = PlayerAnimationCatalog.Walk(index).Single(s => s.name == renderer.sprite.name);
                        Assert.That(PlayerAnimationCatalog.BodyPixels(source) / renderer.sprite.pixelsPerUnit * actor.transform.localScale.y,
                            Is.EqualTo(1.15f).Within(.001f));
                        Assert.That(visual.MotionGeometryVertexCount, Is.GreaterThan(4), "Silhouette mesh must exclude neighboring poses.");
                        Assert.That(renderer.forceRenderingOff, Is.True, "The unmasked rectangle must not draw over the silhouette.");
                        var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block);
                        Assert.That(block.GetVector("_Gait").y, Is.Zero);
                        Assert.That(block.GetVector("_Motion"), Is.EqualTo(Vector4.zero));
                        visual.AdvanceGait(PlayerSpriteFacingVisual.StrideDistance / 6f, .15f);
                    }
                    Assert.That(names.Count, Is.EqualTo(6));
                }
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [TestCase(WeaponBehaviourType.SwordArc)] [TestCase(WeaponBehaviourType.SpearThrust)]
        [TestCase(WeaponBehaviourType.BowProjectile)] [TestCase(WeaponBehaviourType.MatchlockShot)]
        [TestCase(WeaponBehaviourType.OrbitCoins)] [TestCase(WeaponBehaviourType.FireArea)]
        [TestCase(WeaponBehaviourType.ThrownExplosion)]
        public void AttackHasPreparationImpactRecoveryAndRestoresWalk(WeaponBehaviourType style)
        {
            var actor = Actor(0);
            try
            {
                var visual = actor.GetComponent<PlayerSpriteFacingVisual>(); var renderer = actor.GetComponent<SpriteRenderer>();
                // Library art QA is separate from the primary-only gameplay policy.
                visual.InitializeSpriteAttack(style, PlayerAnimationCatalog.Attack(style)); visual.ConfigurePrimaryAttack(style);
                var facing = actor.GetComponent<PlayerFacing>(); facing.SetFromMovement(Vector2.down);
                Assert.That(visual.PrepareSpriteAttack(style, Vector2.down, .3f), Is.True);
                Assert.That(renderer.sprite.name, Is.EqualTo("attackfront_0"));
                visual.AdvanceSpriteAttack(.101f); visual.ApplyFacing(); Assert.That(visual.CurrentAttackFrame, Is.EqualTo(1));
                visual.AdvanceSpriteAttack(.101f); visual.ApplyFacing(); Assert.That(visual.CurrentAttackFrame, Is.EqualTo(2));
                visual.AdvanceGait(.4f, .15f); visual.ApplyFacing(); Assert.That(renderer.sprite.name, Is.EqualTo("attackfront_2"));
                Assert.That(visual.CommitSpriteAttack(style, Vector2.right), Is.True);
                Assert.That(renderer.sprite.name, Is.EqualTo("attackside_3"));
                visual.AdvanceSpriteAttack(.081f); visual.ApplyFacing(); Assert.That(visual.CurrentAttackFrame, Is.EqualTo(4));
                Assert.That(visual.CommitSpriteAttack(style, Vector2.left), Is.False);
                Assert.That(visual.CurrentAttackFrame, Is.EqualTo(4)); Assert.That(visual.IsFacingLeft, Is.False);
                visual.AdvanceSpriteAttack(0f); visual.ApplyFacing(); Assert.That(visual.CurrentAttackFrame, Is.EqualTo(4));
                visual.AdvanceSpriteAttack(.081f); visual.ApplyFacing(); Assert.That(visual.CurrentAttackFrame, Is.EqualTo(5));
                visual.AdvanceSpriteAttack(.09f); visual.ApplyFacing();
                Assert.That(visual.IsSpriteAttacking, Is.False); Assert.That(renderer.sprite.name, Does.StartWith("walkfront_"));
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void SideMirrorAndBackAttackDirectionsAreLatchedUntilRecovery()
        {
            var actor = Actor(0);
            try
            {
                var visual = actor.GetComponent<PlayerSpriteFacingVisual>();
                visual.CommitSpriteAttack(WeaponBehaviourType.SwordArc, Vector2.left);
                actor.GetComponent<PlayerFacing>().SetFromMovement(Vector2.up); visual.ApplyFacing();
                Assert.That(visual.IsFacingLeft, Is.True);
                Assert.That(actor.GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo("attackside_3"));
                visual.CancelSpriteAttack(); visual.CommitSpriteAttack(WeaponBehaviourType.SwordArc, Vector2.up);
                Assert.That(visual.IsFacingLeft, Is.False);
                Assert.That(actor.GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo("attackback_3"));
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void PausingFreezesWalkAndAttackAndStalePreparationExpires()
        {
            var actor = Actor(0);
            try
            {
                var visual = actor.GetComponent<PlayerSpriteFacingVisual>(); visual.AdvanceGait(.5f, .2f);
                var phase = visual.GaitPhase;
                visual.PrepareSpriteAttack(WeaponBehaviourType.SwordArc, Vector2.down, .12f);
                visual.AdvanceSpriteAttack(.05f); var frame = visual.CurrentAttackFrame;
                visual.AdvanceGait(1f, 0f); visual.AdvanceSpriteAttack(0f); visual.ApplyFacing();
                Assert.That(visual.GaitPhase, Is.EqualTo(phase)); Assert.That(visual.CurrentAttackFrame, Is.EqualTo(frame));
                visual.AdvanceSpriteAttack(1f); visual.ApplyFacing(); Assert.That(visual.IsSpriteAttacking, Is.False);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void WeaponFeedbackUsesOnlyItsOwnActorAndNeverRewindsForConcurrentWeapons()
        {
            var actor = Actor(0); var other = new GameObject("Other source");
            try
            {
                var visual = actor.GetComponent<PlayerSpriteFacingVisual>(); var feedback = actor.AddComponent<PlayerAttackVisual>();
                // EditMode does not run normal MonoBehaviour play-mode lifecycle callbacks.
                var callbacks = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(PlayerAttackVisual).GetMethod("Awake", callbacks).Invoke(feedback, null);
                typeof(PlayerAttackVisual).GetMethod("OnEnable", callbacks).Invoke(feedback, null);
                WeaponAttackFeedback.Prepare(other, WeaponBehaviourType.SwordArc, Vector2.right, .12f);
                Assert.That(visual.IsSpriteAttacking, Is.False);
                WeaponAttackFeedback.Prepare(actor, WeaponBehaviourType.SwordArc, Vector2.right, .12f);
                Assert.That(visual.IsPreparingAttack, Is.True);
                WeaponAttackFeedback.Report(actor, WeaponBehaviourType.SwordArc, Vector2.right);
                visual.AdvanceSpriteAttack(.081f);
                WeaponAttackFeedback.Report(actor, WeaponBehaviourType.BowProjectile, Vector2.down);
                Assert.That(visual.ActiveAttackStyle, Is.EqualTo(WeaponBehaviourType.SwordArc));
                Assert.That(visual.CurrentAttackFrame, Is.EqualTo(4));
                typeof(PlayerAttackVisual).GetMethod("OnDisable", callbacks).Invoke(feedback, null);
                Assert.That(visual.IsSpriteAttacking, Is.False);
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(other); }
        }

        private static void VerifyClip(Sprite[] frames, string prefix)
        {
            var ordered = frames.Where(s => s.name.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(s => s.name).ToArray();
            Assert.That(ordered.Length, Is.EqualTo(6));
            for (var i = 0; i < 6; i++)
            {
                Assert.That(ordered[i].name, Is.EqualTo(prefix + i));
                Assert.That(ordered[i].rect.height, Is.EqualTo(ordered[0].rect.height));
                Assert.That(PlayerAnimationCatalog.BodyPixels(ordered[i]), Is.EqualTo(PlayerAnimationCatalog.BodyPixels(ordered[0])).And.GreaterThan(32));
                Assert.That(ordered[i].pivot.y, Is.InRange(0f, ordered[i].rect.height));
            }
            Assert.That(ordered.Select(s => s.rect.position).Distinct().Count(), Is.EqualTo(6));
        }

        private static GameObject Actor(int index)
        {
            var actor = new GameObject("Full Motion Test"); actor.AddComponent<SpriteRenderer>();
            var definition = TemporaryCharacterCatalog.Get(index);
            actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
            actor.AddComponent<PlayerFacing>(); actor.AddComponent<PlayerSpriteFacingVisual>().InitializeForCharacter(definition);
            return actor;
        }
    }
}
