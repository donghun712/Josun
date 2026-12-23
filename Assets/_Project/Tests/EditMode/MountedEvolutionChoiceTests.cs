using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class MountedEvolutionChoiceTests
    {
        private static UpgradeDefinition Movement => new UpgradeDefinition(new ContentId(PassiveEvolutionCatalog.MovementId),
            LoadoutCategory.Passive, 5, UpgradeType.MoveSpeed, .1f, "이동 속도", "Speed");
        private static void Max(LoadoutRuntime loadout, UpgradeDefinition definition)
        { for (var i = 0; i < definition.MaxLevel; i++) Assert.That(loadout.TryApply(definition, out _), Is.True); }
        [Test] public void HorseEvolutionRequiresMaximumMovementButNoOtherIngredient()
        {
            var loadout = new LoadoutRuntime(); var recipe = PassiveEvolutionCatalog.Horse(Movement);
            Assert.That(recipe.IsPassiveEvolution, Is.True); Assert.That(recipe.RequiredPassiveId.IsEmpty, Is.True);
            Assert.That(recipe.RequiredPassiveLevel, Is.Zero);
            for (var level = 1; level <= 5; level++)
            {
                loadout.TryApply(Movement, out _);
                Assert.That(loadout.CanEvolve(recipe), Is.EqualTo(level == 5));
                Assert.That(loadout.HasCompletedEvolution(recipe.Id), Is.False);
                Assert.That(loadout.Passives[0].DisplayTitle, Is.EqualTo("이동 속도"));
            }
            Assert.That(loadout.TryEvolve(recipe), Is.True);
            Assert.That(loadout.Passives[0].DisplayTitle, Is.EqualTo("말 (승마)"));
            Assert.That(loadout.TryEvolve(recipe), Is.False); Assert.That(loadout.CanApply(Movement), Is.False);
            Assert.That(loadout.CanApply(recipe.EvolvedWeapon), Is.False);
            Assert.That(new LoadoutRuntime().WasEvolutionGuaranteed(recipe.Id), Is.False);
        }
        [Test] public void FirstHorseOfferGuaranteedOnceThenRandomAndNeverAChestEvolution()
        {
            var loadout = new LoadoutRuntime(); Max(loadout, Movement); var recipe = PassiveEvolutionCatalog.Horse(Movement);
            var catalog = new[] { Movement }.Concat(Enumerable.Range(0, 18).Select(i => new UpgradeDefinition(
                new ContentId("weapon.candidate" + i), LoadoutCategory.Weapon, 5, UpgradeType.SwordDamage, .1f, "Test", "Test"))).ToArray();
            var service = new UpgradeChoiceService();
            var chest = service.CreateOwnedChoices(9, 1, loadout, catalog, new[] { recipe });
            Assert.That(chest.Any(c => c.IsEvolution), Is.False);
            Assert.That(loadout.WasEvolutionGuaranteed(recipe.Id), Is.False);
            var first = service.CreateChoices(9, 2, loadout, catalog, new[] { recipe });
            Assert.That(first[0].Evolution.Id, Is.EqualTo(recipe.Id)); Assert.That(first[0].IsEvolution, Is.True);
            Assert.That(loadout.Passives[0].IsEvolved, Is.False, "Offer alone has no equipment effect.");
            var hits = 0;
            for (var seed = 0; seed < 200; seed++)
                if (service.CreateChoices(seed, 3, loadout, catalog, new[] { recipe }).Any(c => c.IsEvolution)) hits++;
            Assert.That(hits, Is.GreaterThan(0).And.LessThan(200));
            loadout.TryEvolve(recipe);
            Assert.That(service.CreateChoices(9, 4, loadout, catalog, new[] { recipe }).Any(c => c.IsEvolution), Is.False);
        }
        [Test] public void HorseEvolutionWorksWithFullPassiveSlotsAndPreservesGunRecipeSpeedRequirement()
        {
            var loadout = new LoadoutRuntime(); Max(loadout, Movement);
            for (var i = 0; i < 4; i++) loadout.TryApply(new UpgradeDefinition(new ContentId("passive.other" + i),
                LoadoutCategory.Passive, 5, UpgradeType.MaxHealth, 10, "Other", "Other"), out _);
            Assert.That(loadout.Passives.Count, Is.EqualTo(5));
            loadout.TryEvolve(PassiveEvolutionCatalog.Horse(Movement));
            Assert.That(loadout.Passives.Count, Is.EqualTo(5)); Assert.That(loadout.Weapons.Count, Is.Zero);
            var gun = new UpgradeDefinition(new ContentId("weapon.matchlock"), LoadoutCategory.Weapon, 5, UpgradeType.SwordDamage, .1f, "Gun", "Gun");
            var evolved = new UpgradeDefinition(new ContentId("weapon.matchlock.evolved"), LoadoutCategory.Weapon, 1, UpgradeType.SwordDamage, 0, "Gun+", "Gun+");
            Max(loadout, gun);
            var recipe = new EvolutionDefinition(new ContentId("evolution.gun"), gun.Id, 5, Movement.Id, 3, evolved, "Gun+", "Gun+");
            Assert.That(loadout.CanEvolve(recipe), Is.True); Assert.That(loadout.TryEvolve(recipe), Is.True);
            Assert.That(loadout.GetLevel(Movement.Id), Is.EqualTo(5));
        }
        [TestCase(1280, 720)] [TestCase(1920, 1080)]
        public void FiveWeaponEvolutionsPlusHorseHaveSixAccessibleNonOverlappingCards(int width, int height)
        {
            var loadout = new LoadoutRuntime(); Max(loadout, Movement);
            var horse = PassiveEvolutionCatalog.Horse(Movement);
            var recipes = Enumerable.Range(0, 5).Select(i =>
            {
                var weapon = new UpgradeDefinition(new ContentId("weapon.ready" + i), LoadoutCategory.Weapon, 5, UpgradeType.SwordDamage, .1f, "Weapon", "Weapon");
                Max(loadout, weapon);
                var evolved = new UpgradeDefinition(new ContentId("weapon.ready" + i + ".evolved"), LoadoutCategory.Weapon, 1, UpgradeType.SwordDamage, 0, "Weapon+", "Weapon+");
                return new EvolutionDefinition(new ContentId("evolution.ready" + i), weapon.Id, 5, Movement.Id, 3, evolved, "Weapon+", "Weapon+");
            }).Concat(new[] { horse }).ToArray();
            var choices = new UpgradeChoiceService().CreateChoices(1, 30, loadout, new[] { Movement }, recipes);
            Assert.That(choices.Length, Is.EqualTo(6)); Assert.That(choices.All(c => c.IsEvolution), Is.True);
            var screen = new Rect(0, 0, width, height);
            for (var i = 0; i < choices.Length; i++)
            {
                var rect = CombatPrototypeHud.UpgradeCardRect(new Vector2(width, height), i, choices.Length);
                Assert.That(screen.Contains(rect.min) && screen.Contains(rect.max), Is.True);
                for (var j = 0; j < i; j++) Assert.That(rect.Overlaps(CombatPrototypeHud.UpgradeCardRect(new Vector2(width, height), j, choices.Length)), Is.False);
            }
        }
    }
}
