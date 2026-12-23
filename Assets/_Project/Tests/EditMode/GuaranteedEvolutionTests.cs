using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class GuaranteedEvolutionTests
    {
        private WeaponEvolutionData[] Recipes() => AssetDatabase.FindAssets("t:WeaponEvolutionData", new[] { "Assets/_Project/Data/Prototype" })
            .Select(g => AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(AssetDatabase.GUIDToAssetPath(g))).Where(r => r.ConsumedWeapon == null).ToArray();
        private static void Level(LoadoutRuntime loadout, UpgradeDefinition definition, int level)
        { while (loadout.GetLevel(definition.Id) < level) Assert.That(loadout.TryApply(definition, out _), Is.True); }

        [Test] public void AllTwelveNonFusionRecipesRequireFiveAndThreeAndAppearNextLevelForEverySeed()
        {
            var recipes = Recipes(); Assert.That(recipes.Length, Is.EqualTo(12));
            foreach (var recipe in recipes)
            {
                Assert.That(recipe.RequiredWeaponLevel, Is.EqualTo(5), recipe.name);
                Assert.That(recipe.RequiredPassiveLevel, Is.EqualTo(3), recipe.name);
                var evolution = recipe.ToEvolutionDefinition(); var weapon = recipe.SourceWeapon.ToUpgradeDefinition(); var passive = recipe.RequiredPassive.ToUpgradeDefinition();
                var loadout = new LoadoutRuntime(); Level(loadout, weapon, 4); Level(loadout, passive, 3);
                if (recipe.AdditionalRequiredPassive != null) Level(loadout, recipe.AdditionalRequiredPassive.ToUpgradeDefinition(), recipe.AdditionalRequiredPassiveLevel);
                Assert.That(loadout.CanEvolve(evolution), Is.False);
                Level(loadout, weapon, 5); Assert.That(loadout.CanEvolve(evolution), Is.True);
                for (var seed = 0; seed < 100; seed++)
                {
                    var choices = new UpgradeChoiceService().CreateChoices(seed, 20, loadout, new[] { weapon, passive }, new[] { evolution });
                    Assert.That(choices.Count(c => c.IsEvolution && c.Evolution.Id == evolution.Id), Is.EqualTo(1));
                }
                Level(loadout, passive, 5);
                Assert.That(loadout.CanEvolve(evolution), Is.True, "Passive levels above three still qualify.");
                Assert.That(loadout.TryEvolve(evolution), Is.True);
                Assert.That(new UpgradeChoiceService().CreateChoices(1, 21, loadout, new[] { passive }, new[] { evolution }).Any(c => c.IsEvolution), Is.False);
                var lowPassive = new LoadoutRuntime(); Level(lowPassive, weapon, 5); Level(lowPassive, passive, 2);
                Assert.That(lowPassive.CanEvolve(evolution), Is.False);
            }
        }

        [TestCase(4)] [TestCase(5)]
        public void EverySimultaneouslyReadyEvolutionIsGuaranteedOnceThenReturnsToThreeRandomCards(int count)
        {
            // Include shared-passive recipes so five simultaneous evolutions fit five passive slots.
            var recipes = Recipes().GroupBy(recipe => recipe.SourceWeapon.Id).Select(group => group.First())
                .OrderBy(recipe => recipe.RequiredPassive.Id.Value).Take(count).ToArray(); var loadout = new LoadoutRuntime();
            foreach (var recipe in recipes)
            {
                Level(loadout, recipe.SourceWeapon.ToUpgradeDefinition(), 5);
                Level(loadout, recipe.RequiredPassive.ToUpgradeDefinition(), 3);
                if (recipe.AdditionalRequiredPassive != null) Level(loadout, recipe.AdditionalRequiredPassive.ToUpgradeDefinition(), recipe.AdditionalRequiredPassiveLevel);
            }
            var evolutions = recipes.Select(r => r.ToEvolutionDefinition()).ToArray();
            var catalog = recipes.Select(r => r.RequiredPassive.ToUpgradeDefinition()).GroupBy(d => d.Id).Select(g => g.First()).ToArray();
            var service = new UpgradeChoiceService();
            var choices = service.CreateChoices(7, 30, loadout, catalog, evolutions);
            Assert.That(choices.Length, Is.EqualTo(count)); Assert.That(choices.All(c => c.IsEvolution), Is.True);
            CollectionAssert.AreEquivalent(evolutions.Select(e => e.Id), choices.Select(c => c.Evolution.Id));
            Assert.That(evolutions.All(e => loadout.WasEvolutionGuaranteed(e.Id)), Is.True);
            loadout.TryEvolve(choices[0].Evolution);
            var next = service.CreateChoices(7, 31, loadout, catalog, evolutions);
            Assert.That(next.Length, Is.EqualTo(3));
            Assert.That(next.Where(c => c.IsEvolution).All(c => loadout.CanEvolve(c.Evolution)), Is.True);
            Assert.That(service.CreateOwnedChoices(7, 1, loadout, catalog, evolutions).Any(c => c.IsEvolution), Is.False);
        }

        [TestCase(1280,720,4)] [TestCase(1280,720,5)] [TestCase(1920,1080,5)]
        public void ExpandedEvolutionCardsFitWithoutOverlap(int width, int height, int count)
        {
            var screen = new Rect(0, 0, width, height);
            for (var i = 0; i < count; i++)
            {
                var card = CombatPrototypeHud.UpgradeCardRect(new Vector2(width, height), i, count);
                Assert.That(screen.Contains(card.min) && screen.Contains(card.max), Is.True);
                for (var j = 0; j < i; j++) Assert.That(card.Overlaps(CombatPrototypeHud.UpgradeCardRect(new Vector2(width, height), j, count)), Is.False);
            }
        }
    }
}
