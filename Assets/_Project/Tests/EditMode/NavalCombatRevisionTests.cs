using System;
using System.Collections.Generic;
using System.Linq;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class NavalCombatRevisionTests
    {
        private readonly List<GameObject> fixtures = new List<GameObject>();
        private static PrototypeStageData Stage => AssetDatabase.LoadAssetAtPath<PrototypeStageData>("Assets/_Project/Data/Prototype/Stage_Chapter04_05.asset");
        private GameObject Fixture(string name) { var g = new GameObject(name); fixtures.Add(g); return g; }
        [TearDown] public void TearDown()
        {
            // These component fixtures do not enter Play Mode; explicitly run teardown
            // for detached projectile pools rather than relying on engine lifetime events.
            foreach (var g in fixtures) if (g != null)
            {
                foreach (var weapon in g.GetComponents<NavalWeapon>())
                {
                    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    typeof(NavalWeapon).GetMethod("OnDisable", flags).Invoke(weapon, null);
                    typeof(NavalWeapon).GetMethod("OnDestroy", flags).Invoke(weapon, null);
                }
                Object.DestroyImmediate(g);
            }
            fixtures.Clear(); if (NavalCombatEffects.Current != null) Object.DestroyImmediate(NavalCombatEffects.Current.gameObject); Time.timeScale = 1;
        }
        private NavalWeapon Weapon(string id, int level, bool turtle, int direction)
        {
            var g = Fixture("Battery fixture"); g.AddComponent<Health>().Initialize(CombatTeam.Player, 250);
            var ship = g.AddComponent<NavalShipVisual>(); ship.Configure(); if (turtle) ship.SetTurtle(); ship.RenderPose(direction, 0, false);
            var weapon = g.AddComponent<NavalWeapon>(); weapon.Initialize(Stage.WeaponPool.Single(w => w.Id.Value == id)); weapon.SetLevel(level); return weapon;
        }
        private void Target(Vector2 position)
        { var g = Fixture("Enemy target"); g.transform.position = position; g.AddComponent<CircleCollider2D>().radius = .3f; g.AddComponent<Health>().Initialize(CombatTeam.Enemy, 10000); Physics2D.SyncTransforms(); }
        [TestCase("weapon.naval.cannon", 1, false, 1, 1)]
        [TestCase("weapon.naval.cannon", 2, false, 2, 2)]
        [TestCase("weapon.naval.cannon", 5, false, 2, 2)]
        [TestCase("weapon.naval.cannon", 1, true, 4, 4)]
        [TestCase("weapon.naval.archers", 1, false, 1, 3)]
        [TestCase("weapon.naval.archers", 2, false, 2, 8)]
        [TestCase("weapon.naval.archers", 5, false, 2, 14)]
        [TestCase("weapon.naval.archers", 1, true, 4, 12)]
        [TestCase("weapon.naval.archers", 5, true, 4, 28)]
        public void OneEnemyTriggersAnEntireSimultaneousDirectionalSalvo(string id, int level, bool turtle, int banks, int count)
        {
            var weapon = Weapon(id, level, turtle, 1); Target(Vector2.right * 4); weapon.Advance(.01f);
            Assert.That(weapon.LastSalvoBatteries, Is.EqualTo(banks)); Assert.That(weapon.ActiveProjectiles, Is.EqualTo(count)); Assert.That(weapon.LastSalvoProjectiles, Is.EqualTo(count));
            var shots = Object.FindObjectsByType<NavalProjectile>(FindObjectsSortMode.None).Where(p => p.Active).ToArray();
            foreach (var shot in shots) Assert.That(shot.ShotDamage, Is.EqualTo(weapon.Damage));
            Assert.That(shots.Any(p => p.Direction.x > .8f), Is.True);
            Assert.That(shots.Any(p => p.Direction.x < -.8f), Is.EqualTo(banks >= 2));
            Assert.That(shots.Any(p => p.Direction.y > .8f), Is.EqualTo(banks == 4));
            Assert.That(shots.Any(p => p.Direction.y < -.8f), Is.EqualTo(banks == 4));
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void LevelOneCannotAttackOnlyABehindEnemyButLevelTwoCan(int direction)
        {
            var weapon = Weapon("weapon.naval.cannon", 1, false, direction); var ship = weapon.GetComponent<NavalShipVisual>(); Target(-ship.BowDirection * 4);
            weapon.Advance(.01f); Assert.That(weapon.ActiveProjectiles, Is.Zero);
            weapon.SetLevel(2); weapon.Advance(.01f); Assert.That(weapon.ActiveProjectiles, Is.EqualTo(2));
        }
        [Test] public void PauseFreezesShotsAndEffectsAndAFullVolleyIsNeverPartiallyDropped()
        {
            var weapon = Weapon("weapon.naval.archers", 5, true, 1); Target(Vector2.right * 4);
            weapon.Advance(0); Assert.That(weapon.ActiveProjectiles, Is.Zero);
            for (var i = 0; i < 10; i++) weapon.Advance(10);
            Assert.That(weapon.ActiveProjectiles, Is.EqualTo(56)); Assert.That(weapon.ActiveProjectiles, Is.LessThanOrEqualTo(NavalWeapon.MaximumActiveProjectiles));
            NavalCombatEffects.Muzzle(Vector2.zero, Vector2.right, false); var effect = NavalCombatEffects.Current;
            effect.Advance(0); Assert.That(effect.ActiveCount, Is.EqualTo(1)); effect.Advance(1); Assert.That(effect.ActiveCount, Is.Zero);
        }
        [TestCase("weapon.naval.cannon", ImpactKind.Cannon)]
        [TestCase("weapon.naval.archers", ImpactKind.Arrow)]
        public void NavalHitReportsItsOwnFeedbackAtTarget(string id, ImpactKind expected)
        {
            var weapon = Weapon(id, 1, false, 1);
            var position = Vector2.right * 4;
            Target(position);
            var contacts = new List<DamageContact>();
            void Record(Health health, DamageRequest request, DamageResult result) => contacts.Add(request.Contact);
            Health.AnyDamaged += Record;
            try
            {
                weapon.Advance(.01f);
                foreach (var shot in Object.FindObjectsByType<NavalProjectile>(FindObjectsSortMode.None))
                    if (shot.Active) shot.Advance(.5f);
            }
            finally { Health.AnyDamaged -= Record; }
            Assert.That(contacts, Is.Not.Empty);
            foreach (var hit in contacts)
            {
                Assert.That(hit.Kind, Is.EqualTo(expected));
                Assert.That(Vector2.Distance(hit.Point, position), Is.LessThan(.32f));
            }
        }

        [Test] public void CannonHasLargerRasterShortTrailAndRealHitImpact()
        {
            var weapon = Weapon("weapon.naval.cannon", 1, false, 1); Target(Vector2.right * 4); weapon.Advance(.01f);
            var shot = Object.FindObjectsByType<NavalProjectile>(FindObjectsSortMode.None).Single(p => p.Active);
            Assert.That(shot.GetComponent<SpriteRenderer>().transform.localScale.x, Is.EqualTo(.5f));
            Assert.That(shot.GetComponentInChildren<LineRenderer>().enabled, Is.True);
            var before = NavalCombatEffects.Current.ActiveCount; shot.Advance(.5f);
            Assert.That(shot.Active, Is.False); Assert.That(NavalCombatEffects.Current.ActiveCount, Is.GreaterThan(before));
        }
        [Test] public void FirstThreeMinutesContainAShootingEnemyRatherThanOnlyContactShips()
        {
            foreach (var segment in Stage.Wave.Segments.Take(3))
                Assert.That(segment.EnemyWeights.Any(e => e.Weight > 0 && (e.Enemy.Behaviour == EnemyBehaviourType.ArcherProjectile || e.Enemy.Behaviour == EnemyBehaviourType.BurstArcher)), Is.True);
            var small = Stage.EnemyPool.Single(e => e.Id.Value == "enemy.naval.small");
            Assert.That(small.Behaviour, Is.EqualTo(EnemyBehaviourType.ArcherProjectile)); Assert.That(small.AttackRange, Is.EqualTo(11));
        }
        [Test] public void PointBlankCannonImpactStaysAtTheTargetRatherThanWorldOrigin()
        {
            var weapon = Weapon("weapon.naval.cannon", 1, false, 1); Target(Vector2.right * 1.35f); weapon.Advance(.01f);
            var shot = Object.FindObjectsByType<NavalProjectile>(FindObjectsSortMode.None).Single(p => p.Active); shot.Advance(.03f);
            Assert.That(shot.Active, Is.False); Assert.That(NavalCombatEffects.Current.LastSpawnPosition.x, Is.GreaterThan(.8f));
        }
        [Test] public void EffectPoolStaysBoundedAndExpiresAllEffects()
        { for (var i = 0; i < 100; i++) NavalCombatEffects.Impact(Vector2.right * i, Vector2.right); Assert.That(NavalCombatEffects.Current.ActiveCount, Is.EqualTo(NavalCombatEffects.Capacity)); NavalCombatEffects.Current.Advance(1); Assert.That(NavalCombatEffects.Current.ActiveCount, Is.Zero); }
        [Test] public void NavalContactAttackHasAVisibleWindupAndActuallyDealsDamage()
        {
            var target = Fixture("Player hull"); target.AddComponent<CircleCollider2D>().radius = .75f;
            var hp = target.AddComponent<Health>(); hp.Initialize(CombatTeam.Player, 250);
            var enemy = Fixture("Contact ship"); enemy.transform.position = Vector2.right * 1.46f; enemy.AddComponent<SpriteRenderer>();
            enemy.AddComponent<Rigidbody2D>().gravityScale = 0; enemy.AddComponent<CircleCollider2D>().radius = .6f; enemy.AddComponent<Health>();
            enemy.AddComponent<NavalShipVisual>().Configure(true, false, 2.2f); var actor = enemy.AddComponent<EnemyActor>();
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(EnemyActor).GetMethod("Awake", flags).Invoke(actor, null);
            actor.Initialize(target.transform, Stage.EnemyPool.Single(d => d.Id.Value == "enemy.naval.medium"), 1, 1, 1, 1, false, false, null);
            typeof(EnemyActor).GetMethod("UpdateContact", flags).Invoke(actor, new object[] { Vector2.left * 1.46f, 1.46f });
            Assert.That(actor.IsWindingUp, Is.True); Assert.That(actor.IsTelegraphVisible, Is.True);
            typeof(EnemyActor).GetMethod("ExecuteCommittedAttack", flags).Invoke(actor, null);
            Assert.That(hp.CurrentHealth, Is.EqualTo(238)); Assert.That(NavalCombatEffects.Current.ActiveCount, Is.EqualTo(1));
        }
    }
}
