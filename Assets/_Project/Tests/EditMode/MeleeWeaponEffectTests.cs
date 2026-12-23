using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Joseon.Core.Tests
{
    public sealed class MeleeWeaponEffectTests
    {
        private GameObject owner;
        [TearDown] public void Cleanup() { if (owner != null) Object.DestroyImmediate(owner); }
        private void Archer()
        {
            owner = new GameObject("Scaled archer"); owner.transform.localScale = Vector3.one * .35f;
            owner.AddComponent<SortingGroup>().sortingOrder = 30000;
            owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            owner.AddComponent<SpriteRenderer>();
            owner.AddComponent<PlayerSpriteFacingVisual>().ConfigurePrimaryAttack(WeaponBehaviourType.BowProjectile);
            owner.AddComponent<PlayerAttackVisual>();
        }
        [TestCase(false)] [TestCase(true)]
        public void SecondaryMeleeStrokeIsReadableAtFullRangeWithoutChangingArcherBody(bool spear)
        {
            Archer(); MeleeWeaponEffectVisual effect;
            if (spear)
            {
                var weapon = owner.AddComponent<LinearMeleeWeapon>(); weapon.Initialize(10, 1, 4.4f, .7f);
                weapon.Attack(); effect = weapon.EffectVisual;
            }
            else
            {
                var weapon = owner.AddComponent<MeleeArcWeapon>(); weapon.Initialize(10, 1, 3.5f, 125);
                weapon.Attack(); effect = weapon.EffectVisual;
            }
            Assert.That(effect.IsVisible, Is.True);
            Assert.That(effect.Reach, Is.EqualTo(spear ? 4.4f : 3.5f));
            Assert.That(effect.transform.lossyScale.x, Is.EqualTo(1f).Within(.001f));
            Assert.That(effect.GetComponent<SortingGroup>().sortAtRoot, Is.True);
            Assert.That(effect.GetComponent<SortingGroup>().sortingOrder, Is.GreaterThan(30000));
            var lines = effect.GetComponentsInChildren<LineRenderer>();
            Assert.That(lines.All(l => l.enabled), Is.True);
            if (spear)
            {
                Assert.That(lines[0].widthMultiplier, Is.EqualTo(MeleeWeaponEffectVisual.SpearShaftWidth));
                Assert.That(lines[1].widthMultiplier, Is.EqualTo(.01f));
                Assert.That(effect.GetComponentInChildren<MeshRenderer>().enabled, Is.True);
            }
            else Assert.That(lines.All(l => l.widthMultiplier > .04f), Is.True);
            Assert.That(owner.GetComponent<PlayerAttackVisual>().FeedbackCount, Is.Zero);
            Assert.That(owner.GetComponent<PlayerSpriteFacingVisual>().PrimaryAttackStyle, Is.EqualTo(WeaponBehaviourType.BowProjectile));
            effect.Advance(.08f);
            Assert.That(effect.GetComponentsInChildren<LineRenderer>().Max(l => l.GetPosition(1).magnitude),
                Is.GreaterThan(spear ? 4.39f : 2.9f));
        }
        [Test] public void StrokeIsReusedWorldAnchoredFrozenOnPauseAndHiddenWhenWeaponIsDisabled()
        {
            Archer(); var sword = owner.AddComponent<MeleeArcWeapon>(); sword.Initialize(10, 1, 3, 125);
            for (var i = 0; i < 50; i++) sword.Attack();
            var visual = sword.EffectVisual;
            Assert.That(owner.GetComponentsInChildren<MeleeWeaponEffectVisual>().Length, Is.EqualTo(1));
            var line = visual.GetComponentsInChildren<LineRenderer>()[0]; var original = line.GetPosition(0);
            visual.Advance(0); Assert.That(visual.IsVisible, Is.True); Assert.That(line.GetPosition(0), Is.EqualTo(original));
            owner.transform.position = Vector3.up * 2;
            visual.Advance(.01f);
            Assert.That(((Vector2)visual.transform.position).magnitude, Is.LessThan(.001f));
            typeof(MeleeArcWeapon).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(sword, null);
            Assert.That(visual.IsVisible, Is.False);
            sword.Attack(); visual.Advance(MeleeWeaponEffectVisual.Lifetime);
            Assert.That(visual.IsVisible, Is.False);
            typeof(MeleeArcWeapon).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(sword, null);
            Object.DestroyImmediate(sword);
            Assert.That(owner.GetComponentsInChildren<MeleeWeaponEffectVisual>().Length, Is.Zero);
        }

        [TestCase(false)] [TestCase(true)]
        public void BaseSlashIsTranslucentWhiteForHwandoAndSaingeom(bool awakened)
        {
            owner = new GameObject("White slash"); var visual = owner.AddComponent<MeleeWeaponEffectVisual>();
            visual.Show(Vector2.zero, Vector2.right, 2, 90, 0, false, awakened);
            foreach (var line in visual.GetComponentsInChildren<LineRenderer>().Take(2))
            {
                var color = line.startColor;
                Assert.That(color.r, Is.EqualTo(1)); Assert.That(color.g, Is.EqualTo(1)); Assert.That(color.b, Is.EqualTo(1));
                Assert.That(color.a, Is.InRange(.1f, .4f));
            }
        }

        [Test] public void SpearShowsWoodShaftAndSteelHeadExtendsToDamageReachThenRetractsAndHides()
        {
            owner = new GameObject("Natural spear"); owner.transform.localScale = Vector3.one * .35f;
            var visual = owner.AddComponent<MeleeWeaponEffectVisual>(); visual.Show(new Vector2(2, 3), Vector2.up, 3, 0, .6f, true);
            var shaft = visual.GetComponentsInChildren<LineRenderer>()[0];
            var blade = visual.GetComponentInChildren<MeshFilter>().sharedMesh;
            Assert.That(shaft.startColor.r, Is.GreaterThan(shaft.startColor.b)); Assert.That(blade.triangles.Length, Is.EqualTo(6));
            var startTip = blade.vertices.Max(vertex => vertex.x);
            visual.Advance(.09f); Assert.That(blade.vertices.Max(vertex => vertex.x), Is.EqualTo(3).Within(.001f));
            Assert.That(startTip, Is.LessThan(3)); Assert.That(visual.transform.lossyScale.x, Is.EqualTo(1).Within(.001f));
            visual.Advance(.1f); Assert.That(blade.vertices.Max(vertex => vertex.x), Is.LessThan(3));
            visual.Advance(1); Assert.That(visual.IsVisible, Is.False);
            Assert.That(visual.GetComponentInChildren<MeshRenderer>().enabled, Is.False);
        }
    }
}
