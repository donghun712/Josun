using System;
using System.Collections.Generic;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class MotionSoundPolishTests
    {
        [Test]
        public void RuntimeClipCanBeCompletedForAuthoringWithIdenticalFrameGeometry()
        {
            const string path = "EnemyMotion/Enemy_Goryeo_Infantry_v1";
            const float height = 1.03125f;
            var clip = EnemyAnimationCatalog.Get(EnemyBehaviourType.InfantryContact, false, height, path, true);
            var complete = EnemyAnimationCatalog.Get(EnemyBehaviourType.InfantryContact, false, height, path);
            Assert.That(complete, Is.SameAs(clip));
            var raw = Resources.LoadAll<Sprite>(path);
            var source = raw.Single(s => s.name == "attackside_3");
            var reference = PlayerAnimationCatalog.CreateSilhouetteMesh(source, complete.Frames[1][3]);
            try {
                CollectionAssert.AreEqual(reference.vertices, complete.Meshes[1][3].vertices);
                CollectionAssert.AreEqual(reference.uv, complete.Meshes[1][3].uv);
                foreach (var view in complete.WalkMeshes) Assert.That(view.All(m => m != null), Is.True);
            }
            finally { Object.DestroyImmediate(reference); }
        }
        public static IEnumerable<string> Atlases => CampaignEnemyArtCatalog.Factions.SelectMany(f => CampaignEnemyArtCatalog.Roles.Select(r => "EnemyMotion/Enemy_" + f + "_" + r + "_v1"))
            .Concat(EnemyAnimationCatalog.Names.Select(n => "EnemyMotion/Enemy_" + n + "_Attack_v6"))
            .Concat(new[] { "EnemyMotion/Enemy_WihwadoPursuer_v1", "EnemyMotion/Enemy_WihwadoBlocker_v1" });
        [TestCaseSource(nameof(Atlases))]
        public void WalkFramesHaveAllThreeViewsAndStableScaleWithoutTouchingAttacks(string path)
        {
            var clip = EnemyAnimationCatalog.Get(EnemyBehaviourType.InfantryContact, false, 1, path);
            Assert.That(clip.HasWalk, Is.True, path);
            foreach (var view in Enumerable.Range(0, 3)) foreach (var frame in Enumerable.Range(0, 6))
            {
                Assert.That(clip.WalkFrames[view][frame].name, Does.StartWith("walk"));
                Assert.That(clip.WalkMeshes[view][frame].vertexCount, Is.GreaterThan(100));
                Assert.That(clip.WalkMeshes[view][frame].bounds.size.y, Is.InRange(.72f, 1.55f), path + "/" + view + "/" + frame);
                Assert.That(clip.Frames[view][frame].name, Does.StartWith("attack"));
            }
        }
        [Test] public void GaitUsesDistanceStopsAtWallsAndYieldsToAttackThenResetsForReuse()
        {
            var actor = new GameObject("Walking enemy test"); actor.AddComponent<SpriteRenderer>();
            try
            {
                var motion = actor.AddComponent<EnemySpriteAnimation>();
                motion.Configure(EnemyBehaviourType.InfantryContact, false, ProductionArtCatalog.Enemy(EnemyBehaviourType.InfantryContact, false));
                motion.AdvanceGait(.15f, .1f); Assert.That(motion.IsWalking, Is.True); var phase = motion.GaitPhase;
                motion.AdvanceGait(.2f, 0); Assert.That(motion.GaitPhase, Is.EqualTo(phase));
                motion.AdvanceGait(0, .2f); Assert.That(motion.IsWalking, Is.False);
                motion.Prepare(Vector2.right, .3f); motion.AdvanceGait(.15f, .1f);
                Assert.That(motion.IsWalking, Is.False); motion.Advance(.15f); Assert.That(motion.IsPreparing, Is.True);
                motion.Strike(Vector2.right); motion.Advance(.25f); Assert.That(motion.IsAttacking, Is.False);
                motion.AdvanceGait(.15f, .1f); Assert.That(motion.IsWalking, Is.True);
                motion.AdvanceGait(100, .1f); Assert.That(motion.GaitPhase, Is.Zero);
                actor.SetActive(false); actor.SetActive(true); Assert.That(motion.IsWalking, Is.False); Assert.That(motion.IsAttacking, Is.False);
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test] public void AllWeaponFamiliesMapToDistinctRelevantSounds()
        {
            foreach (var type in Enum.GetValues(typeof(WeaponBehaviourType)).Cast<WeaponBehaviourType>())
                Assert.That(Enum.IsDefined(typeof(CombatSoundCue), PrototypeFeedbackController.WeaponCue(type)), Is.True);
            Assert.That(PrototypeFeedbackController.WeaponCue(WeaponBehaviourType.BowProjectile), Is.Not.EqualTo(PrototypeFeedbackController.WeaponCue(WeaponBehaviourType.MatchlockShot)));
            Assert.That(CombatSoundBus.Priority(CombatSoundCue.PlayerHit), Is.GreaterThan(CombatSoundBus.Priority(CombatSoundCue.Experience)));
        }
        [Test] public void ExistingEnemySkinTemplatesAlsoContainWalkClips()
        {
            foreach (var id in EnemyAnimationCatalog.Names.Select(n => "enemy." + n.ToLowerInvariant()).Concat(new[] { "enemy.wihwado.pursuer", "enemy.wihwado.blocker" }))
            {
                var template = MotionSkinTemplateCatalog.Load().Find(id);
                foreach (var direction in new[] { "front", "side", "back" })
                    Assert.That(template.Clips.Single(c => c.id == "walk." + direction).frames.Length, Is.EqualTo(6));
            }
        }
        [Test] public void OverlapOnlyReducesVisualOpacityAndPreservesGroundBoundaryAndFrames()
        {
            var actors = Enumerable.Range(0, 4).Select(i => new GameObject("Overlap opacity " + i)).ToArray();
            try
            {
                foreach (var actor in actors)
                { var effect = actor.AddComponent<WeaponEffectVisual>(); effect.Configure(2, false, true); effect.Advance(.1f, 0, 3, false); }
                var last = actors[3].GetComponent<WeaponEffectVisual>();
                Assert.That(last.ReadabilityOpacity, Is.LessThanOrEqualTo(1));
                Assert.That(last.AreaTint.a, Is.LessThanOrEqualTo(.12f)); Assert.That(last.VisiblePoisonMoteCount, Is.EqualTo(9));
            }
            finally { foreach (var actor in actors) Object.DestroyImmediate(actor); }
        }
        [Test] public void SynthesizedCuesAreFiniteAudibleBoundedAndDoNotConsumeGameplayRandom()
        {
            var random = UnityEngine.Random.state;
            try
            {
                foreach (var cue in Enum.GetValues(typeof(CombatSoundCue)).Cast<CombatSoundCue>())
                {
                    var clip = CombatSoundBus.Synthesize(cue);
                    try
                    {
                        var data = new float[clip.samples]; Assert.That(clip.GetData(data, 0), Is.True);
                        Assert.That(data.All(v => !float.IsNaN(v) && Mathf.Abs(v) <= .85f), Is.True, cue.ToString());
                        Assert.That(data.Max(v => Mathf.Abs(v)), Is.GreaterThan(.02f), cue.ToString());
                        Assert.That(data[0], Is.Zero); Assert.That(Mathf.Abs(data[data.Length - 1]), Is.LessThan(.005f));
                    }
                    finally { Object.DestroyImmediate(clip); }
                }
                Assert.That(JsonUtility.ToJson(UnityEngine.Random.state), Is.EqualTo(JsonUtility.ToJson(random)));
            }
            finally { UnityEngine.Random.state = random; }
        }
        [Test] public void FeedbackLifetimeUsesScaledTimeAndReleaseIsIdempotent()
        {
            var actor = new GameObject("Feedback pause test"); var effect = actor.AddComponent<PrototypeFeedbackEffect>(); var releases = 0;
            try
            {
                effect.Play(Vector3.zero, Color.white, .1f, .2f, 2, _ => releases++);
                effect.Advance(0); Assert.That(releases, Is.Zero); effect.Advance(.3f); effect.Stop(); Assert.That(releases, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
