using System.Collections.Generic;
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
    public sealed class UpgradeCardPresentationTests
    {
        private static T[] Assets<T>() where T : Object => AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/_Project/Data" })
            .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
        private static UpgradeDefinition[] Catalog => Assets<WeaponData>().Select(w => w.ToUpgradeDefinition())
            .Concat(Assets<PassiveData>().Select(p => p.ToUpgradeDefinition())).ToArray();
        private static EvolutionDefinition[] Recipes => Assets<WeaponEvolutionData>().Where(e => e.IsConfigured).Select(e => e.ToEvolutionDefinition()).ToArray();
        public static IEnumerable<string> PassiveIds => PrototypeItemIcons.PassiveIds.Select(id => "passive." + id).Concat(NavalEvolutionRules.RequiredPassives);
        public static IEnumerable<string> WeaponIds => HistoricalItemIconCatalog.Entries.Where(e => e.Id.StartsWith("weapon.")).Select(e => e.Id)
            .Concat(new[] { "weapon.naval.cannon", "weapon.naval.archers", "weapon.naval.scatter", "weapon.naval.flame" });

        [Test]
        public void MapaeNamesTheStatAndKeepsTheAdditiveLevelValues()
        {
            var catalog = Catalog;
            var definition = catalog.Single(d => d.Id.Value == "passive.projectile_speed");
            Assert.That(definition.MaxLevel, Is.EqualTo(5));
            for (int level = 0; level < 5; level++)
            foreach (var english in new[]{false, true})
            {
                var card = UpgradeCardPresentation.Create(new UpgradeChoice(definition, level), catalog, Recipes, english);
                Assert.That(card.EffectCaption, Does.Contain(english ? "Projectile speed" : "투사체 속도")
                    .And.Contain(english ? "Same range" : "사거리 유지"));
                Assert.That(card.Description, Is.EqualTo($"+{level*10}% → +{(level+1)*10}%"));
            }
        }
        [TestCaseSource(nameof(PassiveIds))]
        public void PassiveCardsOnlyShowActualAdditiveBeforeAndAfterNumbers(string id)
        {
            var definition = Catalog.Single(d => d.Id.Value == id);
            for (var level = 0; level < definition.MaxLevel; level++)
            {
                var card = UpgradeCardPresentation.Create(new UpgradeChoice(definition, level), Catalog, Recipes);
                Assert.That(card.NumericOnly, Is.True);
                Assert.That(card.Hints, Is.Empty); Assert.That(card.RecommendationHeader, Is.Empty);
                Assert.That(card.Description, Does.Match(@"^\+[0-9.]+%? → \+[0-9.]+(%|회| 체력/초)?$"));
                var percent = (definition.Effect != UpgradeType.MaxHealth || id.StartsWith("passive.naval.")) && definition.Effect != UpgradeType.Revival && definition.Effect != UpgradeType.Regeneration;
                var next = definition.EffectValue * (level + 1) * (percent ? 100 : 1);
                var suffix = definition.Effect == UpgradeType.Revival ? "회" : definition.Effect == UpgradeType.Regeneration ? " 체력/초" : percent ? "%" : "";
                Assert.That(card.Description.Split('→')[1].Trim(), Is.EqualTo("+" + next.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + suffix));
            }
        }
        [TestCaseSource(nameof(WeaponIds))]
        public void EveryWeaponHasBilingualNumericChangesAndNoExplanationParagraphs(string id)
        {
            var definition = Catalog.Single(d => d.Id.Value == id);
            foreach (var english in new[] { false, true })
            {
                var card = UpgradeCardPresentation.Create(new UpgradeChoice(definition, 0), Catalog, Recipes, english,
                    contentId => Assets<WeaponData>().SingleOrDefault(w => w.Id == contentId));
                Assert.That(card.NumericOnly, Is.False);
                Assert.That(card.Description.Length, Is.InRange(4, 200), id);
                // Acquisition presents the actual initial stats; only an owned weapon
                // upgrade compares before/after. A zero-second cooldown is misleading.
                Assert.That(card.Description, Does.Not.Contain("→"));
                Assert.That(card.Description, Does.Not.Contain("합니다").And.Not.Contain("Ranks").And.Not.Contain("강화:"));
                Assert.That(card.RecommendedPassives, Does.Not.Contain("Lv").And.Not.Contain("weapon.").And.Not.Contain("소모"));
                Assert.That(card.Description, Does.Not.Contain("임시").And.Not.Contain("Temporary").And.Not.Contain("Lv5 +"));
            }
        }
        [Test] public void ActualSwordRecipesShowBothBranchesAndBothSaingeomPassives()
        {
            var sword = Catalog.Single(d => d.Id.Value == "weapon.sword");
            var card = UpgradeCardPresentation.Create(new UpgradeChoice(sword, 1), Catalog, Recipes);
            Assert.That(card.Hints.Count, Is.EqualTo(2));
            Assert.That(card.Hints.Any(h => h.Title.Contains("쌍룡검") && h.Requirements.Contains("공격력 Lv3")), Is.True);
            Assert.That(card.Hints.Any(h => h.Title.Contains("사인검") && h.Requirements.Contains("행운 Lv3") && h.Requirements.Contains("공격력 Lv3")), Is.True);
            Assert.That(card.RecommendedPassives, Is.EqualTo("공격력 · 행운"));
        }
        [TestCase("weapon.sword", "피해 24 → 26.4", "사거리 1.35 → 1.42")]
        [TestCase("weapon.bow", "화살 1 → 2발", "화살 1 → 2발")]
        [TestCase("weapon.matchlock", "피해 72 → 79.2", "관통 1 → 2명")]
        [TestCase("weapon.shield", "재생 시간 12 → 10.91초", "재생 시간 12 → 10.91초")]
        public void WeaponChangesComeFromAuthoredNumbers(string id, string first, string second)
        {
            var assets = Assets<WeaponData>();
            var card = UpgradeCardPresentation.Create(new UpgradeChoice(Catalog.Single(d => d.Id.Value == id), 1), Catalog, Recipes,
                weaponData: contentId => assets.SingleOrDefault(w => w.Id == contentId));
            Assert.That(card.Description, Does.Contain(first).And.Contain(second));
        }
        [Test] public void FusionIsShownFromEitherIngredientAndUsesFiveNotThreeForFire()
        {
            foreach (var id in new[] { "weapon.bow", "weapon.fire" })
            {
                var card = UpgradeCardPresentation.Create(new UpgradeChoice(Catalog.Single(d => d.Id.Value == id), 0), Catalog, Recipes);
                var fusion = card.Hints.Single(h => h.Title.Contains("주작궁"));
                Assert.That(fusion.Title, Does.Contain("Lv5"));
                Assert.That(fusion.Requirements, Does.Contain("공격 속도 Lv3"));
                Assert.That(fusion.Requirements, Does.Contain(id == "weapon.bow" ? "화염 지대 Lv5 (소모)" : "활 Lv5"));
            }
        }
        [Test] public void RecipeHintsFollowDefinitionChangesInsteadOfHardcodedRequirements()
        {
            var definitions = Catalog; var source = definitions.Single(d => d.Id.Value == "weapon.sword");
            var original = Recipes.Single(e => e.EvolvedWeapon.Id.Value == "weapon.sword.evolved");
            var changed = new EvolutionDefinition(original.Id, original.SourceWeaponId, 4, original.RequiredPassiveId, 2,
                original.EvolvedWeapon, original.Title, original.Description, additionalRequiredPassiveId: original.AdditionalRequiredPassiveId,
                additionalRequiredPassiveLevel: 4);
            var card = UpgradeCardPresentation.Create(new UpgradeChoice(source, 0), definitions, new[] { changed });
            Assert.That(card.Hints[0].Title, Does.Contain("Lv4"));
            Assert.That(card.Hints[0].Requirements, Does.Contain("공격력 Lv2").And.Contain("행운 Lv4"));
        }
        [Test] public void HorsePreservesTheMovementStatAndNavalRefitIsNotAnOrdinaryPassive()
        {
            var definitions = Catalog;
            var horse = PassiveEvolutionCatalog.Horse(definitions.Single(d => d.Id.Value == PassiveEvolutionCatalog.MovementId));
            var card = UpgradeCardPresentation.Create(new UpgradeChoice(horse), definitions, Recipes);
            Assert.That(card.NumericOnly, Is.True); Assert.That(card.Description, Is.EqualTo("+50% → +50%")); Assert.That(card.Hints, Is.Empty);
            card = UpgradeCardPresentation.Create(new NavalEvolutionRules().Choice, definitions, Recipes);
            Assert.That(card.NumericOnly, Is.False); Assert.That(card.Description, Does.Contain("100 → 85%").And.Contain("0 → 1"));
            Assert.That(card.Hints[0].Title, Does.Contain("5종"));
            foreach (var id in NavalEvolutionRules.RequiredPassives) Assert.That(card.Hints[0].Requirements, Does.Contain(definitions.Single(d => d.Id.Value == id).Title + " Lv3"));
        }
        [TestCase(960,540,3)] [TestCase(960,540,6)] [TestCase(1280,720,3)] [TestCase(1280,720,6)]
        [TestCase(1600,900,6)] [TestCase(1920,1080,6)] [TestCase(1280,1024,6)]
        public void CardsAndPanelFitSmallWideAndTallScreens(int width, int height, int count)
        {
            var screen = new Vector2(width, height); var bounds = new Rect(Vector2.zero, screen);
            var panel = UpgradeCardView.PanelRect(screen, count);
            Assert.That(bounds.Contains(panel.min) && bounds.Contains(panel.max), Is.True);
            for (var i = 0; i < count; i++)
            {
                var card = UpgradeCardView.CardRect(screen, i, count);
                Assert.That(panel.Contains(card.min) && panel.Contains(card.max), Is.True);
                var logical = new Rect(Vector2.zero, card.size / UpgradeCardView.CanvasScale(screen));
                for (var hint = 0; hint < 2; hint++)
                {
                    var region = UpgradeCardView.HintRect(logical, hint, 2);
                    Assert.That(region.height, Is.GreaterThan(36)); Assert.That(logical.Contains(region.max), Is.True);
                }
                for (var j = 0; j < i; j++) Assert.That(card.Overlaps(UpgradeCardView.CardRect(screen, j, count)), Is.False);
            }
        }
    }
}
