using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Pickups;
using Joseon.Gameplay.Progression;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class ExpandedPassiveTests
    {
        private GameObject player;
        private GameObject gemObject;

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(gemObject);
        }

        [Test]
        public void DamageReduction_ReducesIncomingDamageMultiplicatively()
        {
            player = new GameObject("Defended Player");
            var health = player.AddComponent<Health>();
            health.Initialize(CombatTeam.Player, 100f);
            health.MultiplyDamageTaken(0.8f);

            var result = health.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 25f), 1f);

            Assert.That(result.Damage, Is.EqualTo(20f));
            Assert.That(health.CurrentHealth, Is.EqualTo(80f));
        }

        [Test]
        public void ProgressionPassiveMultipliers_AccumulateAndConfigureGemRadius()
        {
            player = new GameObject("Progression Player");
            var progression = player.AddComponent<PlayerProgression>();
            progression.MultiplyExperienceGain(1.12f);
            progression.MultiplyPickupRadius(1.5f);
            progression.MultiplyCurrencyGain(1.15f);
            Assert.That(progression.ExperienceGainMultiplier, Is.EqualTo(1.12f).Within(0.001f));
            Assert.That(progression.CurrencyGainMultiplier, Is.EqualTo(1.15f).Within(0.001f));

            gemObject = new GameObject("Gem");
            var gem = gemObject.AddComponent<ExperienceGem>();
            gem.Initialize(player.transform, progression, 1, null);
            Assert.That(gem.AttractionRadius, Is.EqualTo(6f).Within(0.001f));
        }
    }
}
