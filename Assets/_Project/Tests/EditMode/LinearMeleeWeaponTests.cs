using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class LinearMeleeWeaponTests
    {
        private GameObject player;
        private GameObject frontEnemy;
        private GameObject sideEnemy;

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(frontEnemy);
            Object.DestroyImmediate(sideEnemy);
        }

        [Test]
        public void Attack_DamagesOnlyEnemiesInsideForwardLane()
        {
            player = new GameObject("Spear Player");
            player.AddComponent<PlayerFacing>();
            var spear = player.AddComponent<LinearMeleeWeapon>();
            spear.Initialize(25f, 1f, 3f, 0.8f);

            frontEnemy = CreateEnemy("Front", new Vector2(2f, 0f));
            sideEnemy = CreateEnemy("Side", new Vector2(0f, 2f));
            Physics2D.SyncTransforms();

            var hitCount = spear.Attack();

            Assert.That(hitCount, Is.EqualTo(1));
            Assert.That(frontEnemy.GetComponent<Health>().CurrentHealth, Is.EqualTo(25f));
            Assert.That(sideEnemy.GetComponent<Health>().CurrentHealth, Is.EqualTo(50f));
        }

        private static GameObject CreateEnemy(string name, Vector2 position)
        {
            var enemy = new GameObject(name);
            enemy.transform.position = position;
            enemy.AddComponent<CircleCollider2D>().radius = 0.3f;
            var health = enemy.AddComponent<Health>();
            health.Initialize(CombatTeam.Enemy, 50f);
            return enemy;
        }
    }
}
