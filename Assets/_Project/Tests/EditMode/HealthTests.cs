using Joseon.Gameplay.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class HealthTests
    {
        private GameObject target;
        private Health health;

        [SetUp]
        public void SetUp()
        {
            target = new GameObject("Health test target");
            health = target.AddComponent<Health>();
            health.Initialize(CombatTeam.Enemy, 50f, 0.5f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(target);
        }

        [Test]
        public void TakeDamage_AppliesEnemyDamageAndReportsKill()
        {
            var first = health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 20f), 1f);
            var second = health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 40f), 2f);

            Assert.That(first.Applied, Is.True);
            Assert.That(first.RemainingHealth, Is.EqualTo(30f));
            Assert.That(second.Killed, Is.True);
            Assert.That(second.Damage, Is.EqualTo(30f));
            Assert.That(health.IsAlive, Is.False);
        }

        [Test]
        public void TakeDamage_RejectsFriendlyFireAndInvulnerableWindow()
        {
            var friendly = health.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 10f), 1f);
            var first = health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 10f), 1f);
            var blocked = health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 10f), 1.2f);

            Assert.That(friendly.Applied, Is.False);
            Assert.That(first.Applied, Is.True);
            Assert.That(blocked.Applied, Is.False);
            Assert.That(health.CurrentHealth, Is.EqualTo(40f));
        }

        [Test]
        public void Revive_RestoresPartialHealthAndGrantsInvulnerability()
        {
            health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 999f), 1f);

            var revived = health.Revive(0.5f, 2f, 1f);
            var blocked = health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 10f), 2f);
            var applied = health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 10f), 3.1f);

            Assert.That(revived, Is.True);
            Assert.That(blocked.Applied, Is.False);
            Assert.That(applied.Applied, Is.True);
            Assert.That(health.CurrentHealth, Is.EqualTo(15f));
        }

        [Test]
        public void Revive_RejectsLivingTarget()
        {
            Assert.That(health.Revive(0.5f, 2f, 1f), Is.False);
            Assert.That(health.CurrentHealth, Is.EqualTo(50f));
        }
    }
}
