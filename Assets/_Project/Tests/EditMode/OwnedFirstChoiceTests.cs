using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Progression;
using NUnit.Framework;

namespace Joseon.Core.Tests
{
    public sealed class OwnedFirstChoiceTests
    {
        private static UpgradeDefinition Item(string id, LoadoutCategory category = LoadoutCategory.Weapon, int max = 5)
            => new UpgradeDefinition(new ContentId(id), category, max, UpgradeType.SwordDamage, .1f, id, "Temporary");
        private static UpgradeDefinition[] NewItems() => Enumerable.Range(0, 15)
            .Select(i => Item("passive.new" + i, LoadoutCategory.Passive)).ToArray();

        [TestCase(LoadoutCategory.Weapon)] [TestCase(LoadoutCategory.Passive)]
        public void OwnedUpgradeHasOnePointFiveWeightButIsNotGuaranteed(LoadoutCategory category)
        {
            var owned = Item("owned.single", category); var loadout = new LoadoutRuntime(); loadout.TryAddStartingItem(owned);
            var fresh = NewItems(); var catalog = fresh.Append(owned).ToArray(); var service = new UpgradeChoiceService();
            var ownedFirst = 0; var freshFirst = 0; var absent = 0;
            Assert.That(UpgradeChoiceService.SelectionWeight(new UpgradeChoice(owned, 1)), Is.EqualTo(1.5));
            Assert.That(UpgradeChoiceService.SelectionWeight(new UpgradeChoice(fresh[0], 0)), Is.EqualTo(1.0));
            for (var seed = 0; seed < 10000; seed++)
            {
                var choices = service.CreateChoices(seed, 7, loadout, catalog);
                if (choices[0].Definition.Id == owned.Id) ownedFirst++;
                if (choices[0].Definition.Id == fresh[0].Id) freshFirst++;
                if (!choices.Any(c => c.Definition.Id == owned.Id)) absent++;
                Assert.That(choices.Length, Is.EqualTo(3));
                Assert.That(choices.All(c => loadout.CanApply(c.Definition)), Is.True);
                Assert.That(choices.Select(c => c.Definition.Id).Distinct().Count(), Is.EqualTo(3));
            }
            Assert.That(ownedFirst / (double)freshFirst, Is.InRange(1.3, 1.7));
            Assert.That(absent, Is.GreaterThan(0), "Owned cards must not be forced into any slot.");
        }
        [Test] public void WeightedOrderIsDeterministicAndBothOwnedCategoriesAndNewCardsCanBeFirst()
        {
            var weapon = Item("weapon.owned"); var passive = Item("passive.owned", LoadoutCategory.Passive);
            var loadout = new LoadoutRuntime(); loadout.TryAddStartingItem(weapon); loadout.TryAddStartingItem(passive);
            var catalog = NewItems().Concat(new[] { weapon, passive }).ToArray(); var service = new UpgradeChoiceService();
            var seen = new System.Collections.Generic.HashSet<ContentId>();
            for (var seed = 0; seed < 200; seed++)
            {
                var choices = service.CreateChoices(seed, 5, loadout, catalog); seen.Add(choices[0].Definition.Id);
                CollectionAssert.AreEqual(choices.Select(c => c.Definition.Id),
                    service.CreateChoices(seed, 5, loadout, catalog).Select(c => c.Definition.Id));
            }
            Assert.That(seen.Contains(weapon.Id) && seen.Contains(passive.Id), Is.True);
            Assert.That(seen.Any(id => id != weapon.Id && id != passive.Id), Is.True);
        }
        [Test] public void MaximumOwnedItemsRemainExcluded()
        {
            var maximum = Item("weapon.maximum", max: 1); var loadout = new LoadoutRuntime(); loadout.TryAddStartingItem(maximum);
            for (var seed = 0; seed < 100; seed++)
                Assert.That(new UpgradeChoiceService().CreateChoices(seed, 9, loadout, NewItems().Append(maximum).ToArray())
                    .Any(c => c.Definition.Id == maximum.Id), Is.False);
        }
        [Test] public void EvolutionIsGuaranteedOnceThenCanBeAbsentOrAppearInAnySlotAndFreshRunResetsIt()
        {
            var weapon = Item("weapon.source"); var passive = Item("passive.required", LoadoutCategory.Passive);
            var loadout = new LoadoutRuntime(); loadout.TryAddStartingItem(weapon); loadout.TryAddStartingItem(passive);
            var evolution = new EvolutionDefinition(new ContentId("evolution.test"), weapon.Id, 1, passive.Id, 1,
                Item("weapon.evolved", max: 1), "Temporary evolution", "");
            var service = new UpgradeChoiceService(); var catalog = NewItems().Concat(new[] { weapon, passive }).ToArray();
            var first = service.CreateChoices(1, 10, loadout, catalog, new[] { evolution });
            Assert.That(first[0].IsEvolution, Is.True); Assert.That(loadout.WasEvolutionGuaranteed(evolution.Id), Is.True);
            Assert.That(UpgradeChoiceService.SelectionWeight(first[0]), Is.EqualTo(1.0));
            var absent = 0; var laterSlot = 0;
            for (var seed = 0; seed < 1000; seed++)
            {
                var choices = service.CreateChoices(seed, 11, loadout, catalog, new[] { evolution });
                Assert.That(choices.Length, Is.EqualTo(3));
                if (!choices.Any(c => c.IsEvolution)) absent++;
                if (choices.Skip(1).Any(c => c.IsEvolution)) laterSlot++;
            }
            Assert.That(absent, Is.GreaterThan(0)); Assert.That(laterSlot, Is.GreaterThan(0));
            var fresh = new LoadoutRuntime(); fresh.TryAddStartingItem(weapon); fresh.TryAddStartingItem(passive);
            Assert.That(service.CreateChoices(1, 10, fresh, catalog, new[] { evolution })[0].IsEvolution, Is.True);
        }
        [Test] public void EmptyAndOnlyNewPoolsStayValid()
        {
            var maximum = Item("weapon.maximum", max: 1); var loadout = new LoadoutRuntime(); loadout.TryAddStartingItem(maximum);
            var service = new UpgradeChoiceService(); var choices = service.CreateChoices(3, 4, loadout, NewItems().Append(maximum).ToArray());
            Assert.That(choices.Length, Is.EqualTo(3)); Assert.That(choices.All(c => c.IsNew && loadout.CanApply(c.Definition)), Is.True);
            Assert.That(service.CreateChoices(3, 4, loadout, new[] { maximum }), Is.Empty);
        }
        [Test] public void ChestStillOffersOnlyOwnedAndDoesNotConsumeEvolutionGuarantee()
        {
            var weapon = Item("weapon.source"); var passive = Item("passive.required", LoadoutCategory.Passive);
            var loadout = new LoadoutRuntime(); loadout.TryAddStartingItem(weapon); loadout.TryAddStartingItem(passive);
            var evolution = new EvolutionDefinition(new ContentId("evolution.test"), weapon.Id, 1, passive.Id, 1,
                Item("weapon.evolved", max: 1), "Temporary evolution", "");
            var choices = new UpgradeChoiceService().CreateOwnedChoices(3, 4, loadout,
                NewItems().Concat(new[] { weapon, passive }).ToArray(), new[] { evolution });
            Assert.That(choices.Length, Is.EqualTo(2)); Assert.That(choices.All(c => !c.IsEvolution && !c.IsNew), Is.True);
            Assert.That(loadout.WasEvolutionGuaranteed(evolution.Id), Is.False);
        }
    }
}
