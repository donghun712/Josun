using System.Collections.Generic;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Joseon.Core.Tests
{
    public sealed class ShotEffectReadabilityTests
    {
        private readonly List<GameObject> actors = new List<GameObject>();
        private GameObject Actor() { var actor = new GameObject("Shot test"); actors.Add(actor); return actor; }
        [TearDown] public void Cleanup() { foreach (var actor in actors) if (actor != null) Object.DestroyImmediate(actor); actors.Clear(); }
        [Test] public void ExplosionHasExpandingRingAndSparksNotPersistentFlames()
        {
            var visual = Actor().AddComponent<WeaponEffectVisual>(); visual.Configure(2f, true);
            visual.Advance(.75f, .75f, .35f, true); var first = visual.BlastRingRadius;
            visual.Advance(.9f, .75f, .35f, true);
            Assert.That(visual.BlastRingRadius, Is.GreaterThan(first)); Assert.That(visual.BlastRingRadius, Is.LessThanOrEqualTo(2f));
            Assert.That(visual.VisibleSparkCount, Is.EqualTo(12)); Assert.That(visual.VisibleFlameCount, Is.Zero);
            visual.Hide(); Assert.That(visual.VisibleSparkCount, Is.Zero); Assert.That(visual.IsBlastVisible, Is.False);
        }
        [Test] public void FriendlyLandingRingStaysAtDestinationAndClearsOnReuse()
        {
            var area=Actor().AddComponent<WeaponEffectVisual>();
            area.Configure(1.6f,true);
            var point=new Vector2(4,2);
            area.SetLandingPoint(point);
            var ring=area.transform.Find("Friendly landing radius").GetComponent<LineRenderer>();
            foreach(float t in new[]{0,.25f,.7f})
            {
                area.transform.position=point*t/.75f;
                area.Advance(t,.75f,.35f,false);
                Assert.True(ring.enabled);
                Assert.Less(Vector2.Distance(point,ring.transform.position),.001f);
                Assert.That(ring.GetPosition(0).magnitude,Is.EqualTo(1.6f).Within(.001f));
            }
            area.Advance(.76f,.75f,.35f,true);
            Assert.False(ring.enabled);
            area.Configure(1,false);
            area.Advance(0,0,2,false);
            Assert.False(ring.enabled);
        }

        [Test] public void ReusedExplosionCanReturnToFireOrFuseWithoutOldSparks()
        {
            var visual = Actor().AddComponent<WeaponEffectVisual>(); visual.Configure(2f, true); visual.Advance(.85f, .75f, .35f, true);
            visual.Configure(1f, false); visual.Advance(.1f, 0f, 3f, false);
            Assert.That(visual.VisibleFlameCount, Is.EqualTo(9)); Assert.That(visual.VisibleSparkCount, Is.Zero);
            visual.Configure(2f, true); visual.Advance(.1f, .75f, .35f, false);
            Assert.That(visual.VisibleFlameCount, Is.EqualTo(1)); Assert.That(visual.IsBlastVisible, Is.False);
        }
        [Test] public void BulletIgnoresActorScaleDepthAndMovementAndReusesRenderers()
        {
            var owner = Actor(); owner.transform.localScale = Vector3.one * .35f; owner.AddComponent<SortingGroup>().sortingOrder = 100;
            var child = new GameObject("Shot"); child.transform.SetParent(owner.transform, false); var shot = child.AddComponent<MatchlockShotVisual>();
            shot.Show(Vector2.zero, Vector2.right, 8f); shot.Advance(.078f);
            Assert.That(shot.BulletPosition.x, Is.EqualTo(4f).Within(.01f));
            Assert.That(shot.GetComponent<SortingGroup>().sortAtRoot, Is.True);
            var count = shot.GetComponentsInChildren<Renderer>().Length;
            owner.transform.position = Vector3.up * 20f; shot.Advance(0f);
            typeof(MatchlockShotVisual).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(shot, null);
            Assert.That(shot.BulletPosition.y, Is.EqualTo(0f).Within(.001f));
            for (var i = 0; i < 50; i++) shot.Show(Vector2.zero, Vector2.up, 4f);
            Assert.That(shot.GetComponentsInChildren<Renderer>().Length, Is.EqualTo(count));
            shot.Advance(MatchlockShotVisual.Lifetime); Assert.That(shot.IsVisible, Is.False);
        }
        [TestCase(1, 2f)] [TestCase(2, 4f)]
        public void VisualEndsAtLastHitButDamageRemainsImmediateAndUnique(int count, float distance)
        {
            var owner = Actor(); owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right); var weapon = owner.AddComponent<MatchlockWeapon>();
            weapon.Initialize(10f, 1f, 9f, .4f); weapon.SetTargetCount(count);
            var targets = new Health[2];
            for (var i = 0; i < 2; i++)
            {
                var target = Actor(); target.transform.position = Vector3.right * (i + 1) * 2f;
                target.AddComponent<CircleCollider2D>().radius = .1f; target.AddComponent<BoxCollider2D>().size = Vector2.one * .1f;
                targets[i] = target.AddComponent<Health>(); targets[i].Initialize(CombatTeam.Enemy, 100f);
            }
            Physics2D.SyncTransforms(); weapon.FireImmediate();
            Assert.That(targets[0].CurrentHealth, Is.EqualTo(90f)); Assert.That(targets[1].CurrentHealth, Is.EqualTo(count == 2 ? 90f : 100f));
            Assert.That(weapon.ShotVisual.Distance, Is.EqualTo(distance)); Assert.That(weapon.ShotVisual.IsVisible, Is.True);
            weapon.ShotVisual.Advance(1f); Assert.That(targets[0].CurrentHealth, Is.EqualTo(90f));
            weapon.FireImmediate(); typeof(MatchlockWeapon).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(weapon, null);
            Assert.That(weapon.ShotVisual.IsVisible, Is.False);
        }
        [Test] public void MissShowsFullRangeAndZeroDeltaPausesVisual()
        {
            var owner = Actor(); owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.up);
            var weapon = owner.AddComponent<MatchlockWeapon>(); weapon.Initialize(10f, 1f, 11f, .4f);
            weapon.FireImmediate(); Assert.That(weapon.ShotVisual.Distance, Is.EqualTo(11f));
            weapon.ShotVisual.Advance(.1f); var position = weapon.ShotVisual.BulletPosition;
            weapon.ShotVisual.Advance(0f); Assert.That(weapon.ShotVisual.BulletPosition, Is.EqualTo(position));
        }
    }
}
