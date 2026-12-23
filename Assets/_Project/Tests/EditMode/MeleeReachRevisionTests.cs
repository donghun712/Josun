using System.Collections.Generic;
using System.Linq;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class MeleeReachRevisionTests
    {
        private readonly List<GameObject> actors = new List<GameObject>();
        private GameObject Actor(string name, Vector2 position = default)
        { var actor = new GameObject(name); actor.transform.position = position; actors.Add(actor); return actor; }
        private Health Target(float distance, float degrees)
        {
            var actor = Actor("Arc target", Quaternion.Euler(0, 0, degrees) * Vector2.right * distance);
            actor.AddComponent<CircleCollider2D>().radius = .04f;
            var health = actor.AddComponent<Health>(); health.Initialize(CombatTeam.Enemy, 1000); return health;
        }
        [TearDown] public void Cleanup()
        { for (var i = actors.Count - 1; i >= 0; i--) Object.DestroyImmediate(actors[i]); actors.Clear(); }

        [TestCase(0, 0, 1)]
        [TestCase(640, 960, 5)]
        [TestCase(-640, -960, 1)]
        public void HwandoIncludesBothEdgesAcrossWorldPositions(int x, int y, int level)
        {
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/_Project/Data/Prototype/Weapon_Sword.asset");
            var offset = new Vector3(x, y);
            var owner = Actor("Hwando edge check", offset);
            owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var arsenal = owner.AddComponent<PlayerArsenal>();
            arsenal.Initialize(data, new WeaponData[0], new WeaponEvolutionData[0]);
            for (int i=1; i<level; i++) Assert.IsTrue(arsenal.AcquireOrUpgrade(data.Id, false));
            var targets = new[] { Target(1.14f, 30), Target(1.14f, -30), Target(1.14f, 30.05f), Target(1.14f, -30.05f) };
            foreach (var target in targets) target.transform.position += offset;
            Physics2D.SyncTransforms();
            Assert.That(owner.GetComponent<MeleeArcWeapon>().Attack(), Is.EqualTo(2));
            for (int i=0; i<targets.Length; i++)
                Assert.That(targets[i].CurrentHealth < targets[i].MaxHealth, Is.EqualTo(i<2));
        }

        [Test] public void ActualHwandoStartsShortAndSixtyDegreesWithMatchingDamageBoundary()
        {
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/_Project/Data/Prototype/Weapon_Sword.asset");
            Assert.That(data.Range, Is.EqualTo(1.35f)); Assert.That(data.ArcDegrees, Is.EqualTo(60));
            var owner = Actor("Actual Hwando"); owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(data, new WeaponData[0], new WeaponEvolutionData[0]);
            var sword = owner.GetComponent<MeleeArcWeapon>();
            var inside = Target(1.2f, 29); var wide = Target(1.2f, 31); var distant = Target(1.5f, 0); var rear = Target(1, 180);
            Physics2D.SyncTransforms(); Assert.That(sword.Attack(), Is.EqualTo(1));
            Assert.That(inside.CurrentHealth, Is.EqualTo(1000 - data.Damage));
            foreach (var target in new[] { wide, distant, rear }) Assert.That(target.CurrentHealth, Is.EqualTo(1000));
            for (var i = 0; i < 4; i++) arsenal.AcquireOrUpgrade(data.Id, false);
            Assert.That(sword.Range, Is.EqualTo(1.35f * 1.2f).Within(.001f)); Assert.That(sword.ArcDegrees, Is.EqualTo(60));
        }

        [Test] public void WideWaveSweepsNinetyDegreeFrontWithoutSkippingSideTargetsOnSlowFrames()
        {
            var strike = Actor("90 degree wave").AddComponent<SaingeomSpecialStrike>();
            var targets = new[] { Target(2.5f, -44), Target(2.5f, 0), Target(2.5f, 44) };
            var outside = Target(2.5f, 46); var rear = Target(1, 180); var distant = Target(4.3f, 0);
            Physics2D.SyncTransforms(); strike.Launch(strike.gameObject, SaingeomStrikeKind.BladeWave, Vector2.zero, Vector2.right, 50, 2.8f);
            strike.Advance(.21f);
            Assert.That(strike.Travelled, Is.EqualTo(2.52f).Within(.001f));
            Assert.That(Vector2.Angle(strike.WavePoint(0), strike.WavePoint(SaingeomSpecialStrike.WavePointCount - 1)), Is.EqualTo(90).Within(.001f));
            Assert.That(Vector2.Distance(strike.WavePoint(0), strike.WavePoint(SaingeomSpecialStrike.WavePointCount - 1)), Is.GreaterThan(3.5f));
            foreach (var target in targets) Assert.That(target.CurrentHealth, Is.EqualTo(950));
            foreach (var target in new[] { outside, rear, distant }) Assert.That(target.CurrentHealth, Is.EqualTo(1000));
            strike.Advance(.3f); Assert.That(strike.IsActive, Is.False); Assert.That(strike.Travelled, Is.EqualTo(4.2f).Within(.001f));
            Assert.That(strike.DamagedTargetCount, Is.EqualTo(3));
        }

        [Test] public void SpearheadIsSlimMetalAndNotScaledUpByAttackHitWidth()
        {
            var a = Actor("Narrow hit area").AddComponent<MeleeWeaponEffectVisual>();
            var b = Actor("Wide hit area").AddComponent<MeleeWeaponEffectVisual>();
            a.Show(Vector2.zero, Vector2.right, 2.8f, 0, .2f, true); b.Show(Vector2.zero, Vector2.right, 2.8f, 0, 2f, true);
            a.Advance(.09f); b.Advance(.09f);
            var meshA = a.GetComponentInChildren<MeshFilter>().sharedMesh; var meshB = b.GetComponentInChildren<MeshFilter>().sharedMesh;
            Assert.That(meshA.bounds.size.y, Is.LessThanOrEqualTo(.0641f)); Assert.That(meshA.bounds.size.x, Is.EqualTo(.26f).Within(.001f));
            Assert.That(meshA.vertices, Is.EqualTo(meshB.vertices));
            Assert.That(a.GetComponentsInChildren<LineRenderer>().First().widthMultiplier, Is.EqualTo(.04f));
            Assert.That(meshA.colors.All(color => Mathf.Abs(color.r - color.b) < .1f), Is.True, "Steel, not blue magic.");
        }
    }
}
