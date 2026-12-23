using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Pickups;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class FieldPickupTests
    {
        private GameObject player;
        private GameObject pickupObject;

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(pickupObject);
        }

        [Test]
        public void HealingPickup_RestoresHealthAndReleasesOnce()
        {
            player = new GameObject("Player");
            var health = player.AddComponent<Health>();
            health.Initialize(CombatTeam.Player, 100f);
            health.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 40f), 1f);
            pickupObject = new GameObject("Healing");
            var pickup = pickupObject.AddComponent<FieldPickup>();
            var releases = 0;
            pickup.Initialize(FieldPickupType.Healing, player.transform, health, 25f, null, null, _ => releases++);

            Assert.That(pickup.CollectNow(), Is.True);
            Assert.That(health.CurrentHealth, Is.EqualTo(85f));
            Assert.That(pickup.CollectNow(), Is.False);
            Assert.That(releases, Is.EqualTo(1));
        }

        [Test]
        public void MagnetAndCurrencyPickups_InvokeTheirRunCallbacks()
        {
            player = new GameObject("Player");
            var magnetInvoked = false;
            var currency = 0;
            pickupObject = new GameObject("Pickup");
            var pickup = pickupObject.AddComponent<FieldPickup>();
            pickup.Initialize(FieldPickupType.ExperienceMagnet, player.transform, null, 1f,
                () => magnetInvoked = true, null, null);
            pickup.CollectNow();
            Assert.That(magnetInvoked, Is.True);

            Object.DestroyImmediate(pickupObject);
            pickupObject = new GameObject("Currency");
            pickup = pickupObject.AddComponent<FieldPickup>();
            pickup.Initialize(FieldPickupType.Currency, player.transform, null, 3f, null,
                value => currency += value, null);
            pickup.CollectNow();
            Assert.That(currency, Is.EqualTo(3));
        }

        [Test]
        public void TemporaryDropSchedule_UsesDeterministicPrototypePriorities()
        {
            Assert.That(TemporaryFieldDropSchedule.TryGet(5, out var currency, out var currencyAmount), Is.True);
            Assert.That(currency, Is.EqualTo(FieldPickupType.Currency));
            Assert.That(currencyAmount, Is.EqualTo(3f));
            Assert.That(TemporaryFieldDropSchedule.TryGet(8, out _, out _), Is.False);
            Assert.That(TemporaryFieldDropSchedule.TryGet(16, out var healing, out var healingAmount), Is.True);
            Assert.That(healing, Is.EqualTo(FieldPickupType.Healing));
            Assert.That(healingAmount, Is.EqualTo(20f));
            Assert.That(TemporaryFieldDropSchedule.TryGet(12, out _, out _), Is.False);
            Assert.That(TemporaryFieldDropSchedule.TryGet(24, out var magnet, out _), Is.True);
            Assert.That(magnet, Is.EqualTo(FieldPickupType.ExperienceMagnet));
            Assert.That(TemporaryFieldDropSchedule.TryGet(7, out _, out _), Is.False);
        }
    }
}
