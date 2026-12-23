using Joseon.Core.Content;
using Joseon.Gameplay.Progression;
using NUnit.Framework;

namespace Joseon.Core.Tests
{
    public sealed class LoadoutRuntimeTests
    {
        [Test]
        public void TryApply_AddsThenLevelsItemAndStopsAtMaximum()
        {
            var loadout = new LoadoutRuntime();
            var definition = Definition("passive.power", LoadoutCategory.Passive, 2);

            Assert.That(loadout.TryApply(definition, out var firstLevel), Is.True);
            Assert.That(firstLevel, Is.EqualTo(1));
            Assert.That(loadout.TryApply(definition, out var secondLevel), Is.True);
            Assert.That(secondLevel, Is.EqualTo(2));
            Assert.That(loadout.TryApply(definition, out var maximumLevel), Is.False);
            Assert.That(maximumLevel, Is.EqualTo(2));
            Assert.That(loadout.CanApply(definition), Is.False);
        }

        [Test]
        public void CanApply_RejectsNewPassiveWhenFiveSlotsAreFull()
        {
            var loadout = new LoadoutRuntime();
            for (var i = 0; i < LoadoutRuntime.MaximumPassiveSlots; i++)
            {
                Assert.That(loadout.TryAddStartingItem(
                    Definition("passive.slot" + i, LoadoutCategory.Passive, 5)), Is.True);
            }

            Assert.That(loadout.CanApply(Definition("passive.extra", LoadoutCategory.Passive, 5)), Is.False);
        }

        [Test]
        public void CandidateService_ExcludesMaximumAndItemsBlockedByFullSlots()
        {
            var loadout = new LoadoutRuntime();
            var maximum = Definition("weapon.maximum", LoadoutCategory.Weapon, 1);
            loadout.TryAddStartingItem(maximum);
            for (var i = 0; i < LoadoutRuntime.MaximumPassiveSlots; i++)
            {
                loadout.TryAddStartingItem(Definition("passive.owned" + i, LoadoutCategory.Passive, 5));
            }

            var eligibleOwned = Definition("passive.owned0", LoadoutCategory.Passive, 5);
            var blockedNew = Definition("passive.blocked", LoadoutCategory.Passive, 5);
            var choices = new UpgradeChoiceService().CreateChoices(
                7,
                2,
                loadout,
                new[] { maximum, eligibleOwned, blockedNew });

            Assert.That(choices.Length, Is.EqualTo(1));
            Assert.That(choices[0].Definition.Id, Is.EqualTo(eligibleOwned.Id));
            Assert.That(choices[0].CurrentLevel, Is.EqualTo(1));
        }

        [Test]
        public void Evolution_RequiresBothLevelsAndReplacesWeaponInTheSameSlot()
        {
            var loadout = new LoadoutRuntime();
            var sword = Definition("weapon.sword", LoadoutCategory.Weapon, 5);
            var power = Definition("passive.power", LoadoutCategory.Passive, 5);
            var evolved = Definition("weapon.sword.evolved", LoadoutCategory.Weapon, 1);
            var evolution = new EvolutionDefinition(
                new ContentId("evolution.sword.power"),
                sword.Id,
                3,
                power.Id,
                2,
                evolved,
                "Evolved Sword",
                "Sword 3 + Power 2");

            loadout.TryAddStartingItem(sword);
            loadout.TryApply(sword, out _);
            loadout.TryApply(sword, out _);
            loadout.TryApply(power, out _);
            Assert.That(loadout.CanEvolve(evolution), Is.False);
            loadout.TryApply(power, out _);

            Assert.That(loadout.CanEvolve(evolution), Is.True);
            Assert.That(loadout.TryEvolve(evolution), Is.True);
            Assert.That(loadout.Weapons.Count, Is.EqualTo(1));
            Assert.That(loadout.GetLevel(sword.Id), Is.Zero);
            Assert.That(loadout.GetLevel(evolved.Id), Is.EqualTo(1));
            Assert.That(loadout.HasCompletedEvolution(evolution.Id), Is.True);
            Assert.That(loadout.TryEvolve(evolution), Is.False);
        }

        [Test]
        public void CandidateService_PrioritizesEligibleEvolution()
        {
            var loadout = new LoadoutRuntime();
            var sword = Definition("weapon.sword", LoadoutCategory.Weapon, 3);
            var power = Definition("passive.power", LoadoutCategory.Passive, 2);
            var evolved = Definition("weapon.sword.evolved", LoadoutCategory.Weapon, 1);
            loadout.TryAddStartingItem(sword);
            loadout.TryApply(sword, out _);
            loadout.TryApply(sword, out _);
            loadout.TryApply(power, out _);
            loadout.TryApply(power, out _);
            var evolution = new EvolutionDefinition(
                new ContentId("evolution.sword.power"), sword.Id, 3, power.Id, 2,
                evolved, "Evolved Sword", "Ready");

            var choices = new UpgradeChoiceService().CreateChoices(
                99,
                8,
                loadout,
                new[] { Definition("weapon.bow", LoadoutCategory.Weapon, 5) },
                new[] { evolution });

            Assert.That(choices.Length, Is.EqualTo(2));
            Assert.That(choices[0].IsEvolution, Is.True);
            Assert.That(choices[0].Evolution.Id, Is.EqualTo(evolution.Id));
            var chestChoices = new UpgradeChoiceService().CreateOwnedChoices(99, 1, loadout,
                new[] { sword, power }, new[] { evolution });
            Assert.That(chestChoices, Is.Empty, "An eligible evolution must still be offered only by level-up selection.");
        }

        [Test]
        public void ChestCandidateService_OffersOnlyOwnedNonMaximumItems()
        {
            var loadout = new LoadoutRuntime();
            var owned = Definition("weapon.owned", LoadoutCategory.Weapon, 3);
            var maximum = Definition("passive.maximum", LoadoutCategory.Passive, 1);
            var unowned = Definition("weapon.unowned", LoadoutCategory.Weapon, 3);
            loadout.TryAddStartingItem(owned);
            loadout.TryAddStartingItem(maximum);

            var choices = new UpgradeChoiceService().CreateOwnedChoices(
                12,
                1,
                loadout,
                new[] { owned, maximum, unowned },
                new EvolutionDefinition[0]);

            Assert.That(choices.Length, Is.EqualTo(1));
            Assert.That(choices[0].Definition.Id, Is.EqualTo(owned.Id));
            Assert.That(choices[0].CurrentLevel, Is.EqualTo(1));
        }

        private static UpgradeDefinition Definition(string id, LoadoutCategory category, int maxLevel)
        {
            return new UpgradeDefinition(
                new ContentId(id), category, maxLevel, UpgradeType.SwordDamage, 0.1f, id, id);
        }
    }
}
