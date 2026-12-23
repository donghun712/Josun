using System;
using System.Collections.Generic;
using System.Globalization;
using Joseon.Core.Content;
using Joseon.Gameplay.Progression;

namespace Joseon.Gameplay.Prototype
{
    // Presentation only. Recipe hints are derived from the same definitions as eligibility.
    public sealed class UpgradeCardPresentation
    {
        public readonly struct RecipeHint
        {
            public readonly string Title, Requirements, IconId;
            public RecipeHint(string title, string requirements, string iconId)
            { Title = title; Requirements = requirements; IconId = iconId; }
        }
        public string Description { get; private set; }
        public string EffectCaption { get; private set; } = string.Empty;
        public string RecommendationHeader { get; private set; } = string.Empty;
        public bool NumericOnly { get; private set; }
        public string RecommendedPassives { get; private set; } = string.Empty;
        public IReadOnlyList<RecipeHint> Hints { get; private set; } = Array.Empty<RecipeHint>();

        public static UpgradeCardPresentation Create(UpgradeChoice choice,
            IReadOnlyList<UpgradeDefinition> catalog, IReadOnlyList<EvolutionDefinition> recipes, bool english = false,
            Func<ContentId, Joseon.Gameplay.Data.WeaponData> weaponData = null, bool turtle = false)
        {
            var result = new UpgradeCardPresentation();
            var id = choice.Definition.Id.Value;
            if (id == "ship.turtle")
            {
                result.Description = english ? "Firing directions 1/2 → 4\nDamage taken 100 → 85%\nInnate weapons 0 → 1" : "사격 방향 1/2 → 4\n받는 피해 100 → 85%\n고유 무장 0 → 1";
                result.RecommendationHeader = english ? "Refit requirements" : "거북선 개조 조건";
                result.Hints = NavalHints(catalog, english);
                result.RecommendedPassives = string.Join(" · ", Array.ConvertAll(NavalEvolutionRules.RequiredPassives, p => Name(catalog, new ContentId(p))));
                return result;
            }
            if (choice.Definition.Category == LoadoutCategory.Passive)
            {
                result.NumericOnly = true;
                // Omit redundant captions when the title already names the stat.
                result.EffectCaption = id switch
                {
                    "passive.projectile_speed" => english ? "Projectile speed · Same range" : "투사체 속도 증가 · 사거리 유지",
                    "passive.phoenix" => english ? "Revive at 50% HP · 2s immunity" : "부활 시 체력 50% · 2초 무적",
                    "passive.regeneration" => english ? "Health restored per second" : "초당 체력 회복",
                    "passive.defense" => english ? "Damage reduction" : "받는 피해 감소율",
                    "passive.magnetism" => english ? "XP pickup radius" : "경험치 흡수 범위",
                    "passive.luck" => english ? "Relic drops and chest rewards" : "수집품 획득과 상자 보상 확률",
                    "passive.vitality" => english ? "Maximum health" : "최대 체력 증가",
                    PassiveEvolutionCatalog.HorseId => english ? "Mount up · Keep speed bonus" : "말 탑승 · 이동 속도 보너스 유지",
                    "passive.naval.oars" => english ? "Sailing speed" : "항해 속도",
                    "passive.naval.hull" => english ? "Maximum hull integrity" : "최대 선체 내구도",
                    "passive.naval.firepower" => english ? "Naval weapon damage" : "함선 무기 피해량",
                    "passive.naval.reload" => english ? "Firing speed" : "함선 공격 속도",
                    _ => string.Empty
                };
                if (choice.IsEvolution && id == PassiveEvolutionCatalog.HorseId)
                {
                    var source = Find(catalog, choice.Evolution.SourceWeaponId);
                    var amount = source.EffectValue * choice.Evolution.RequiredWeaponLevel;
                    result.Description = Bonus(amount, true) + " → " + Bonus(amount, true);
                }
                else
                {
                    var percent = choice.Type != UpgradeType.Revival && choice.Type != UpgradeType.Regeneration &&
                        (choice.Type != UpgradeType.MaxHealth || id.StartsWith("passive.naval.", StringComparison.Ordinal));
                    result.Description = Bonus(choice.Definition.EffectValue * choice.CurrentLevel, percent) + " → " +
                        Bonus(choice.Definition.EffectValue * choice.NextLevel, percent);
                    if (choice.Type == UpgradeType.Revival) result.Description += english ? " revives" : "회";
                    if (choice.Type == UpgradeType.Regeneration) result.Description += english ? " HP/s" : " 체력/초";
                }
                return result;
            }

            result.Description = WeaponCardNumbers.Compare(choice, weaponData?.Invoke(choice.Definition.Id),
                choice.IsEvolution ? weaponData?.Invoke(choice.Evolution.SourceWeaponId) : null, english, turtle);
            if (id.StartsWith("weapon.naval.", StringComparison.Ordinal))
            {
                result.RecommendationHeader = english ? "Recommended passives · ship refit" : "추천 패시브 · 거북선 개조";
                result.Hints = NavalHints(catalog, english);
                result.RecommendedPassives = string.Join(" · ", Array.ConvertAll(NavalEvolutionRules.RequiredPassives, p => Name(catalog, new ContentId(p))));
                return result;
            }
            var hints = new List<RecipeHint>();
            if (choice.IsEvolution)
            {
                var recipe = choice.Evolution;
                var requirements = Name(catalog, recipe.SourceWeaponId) + " Lv" + recipe.RequiredWeaponLevel;
                requirements = Add(requirements, PassiveRequirements(recipe, catalog));
                if (!recipe.ConsumedWeaponId.IsEmpty)
                    requirements = Add(requirements, Name(catalog, recipe.ConsumedWeaponId) + " Lv" + recipe.RequiredConsumedWeaponLevel +
                        (english ? " (consumed)" : " (소모)"));
                hints.Add(new RecipeHint(string.Empty, requirements, recipe.RequiredPassiveId.Value));
            }
            else if (recipes != null)
            {
                foreach (var recipe in recipes)
                {
                    if (recipe.IsPassiveEvolution || recipe.SourceWeaponId != choice.Definition.Id && recipe.ConsumedWeaponId != choice.Definition.Id) continue;
                    var level = recipe.SourceWeaponId == choice.Definition.Id ? recipe.RequiredWeaponLevel : recipe.RequiredConsumedWeaponLevel;
                    var requirements = PassiveRequirements(recipe, catalog);
                    var other = recipe.SourceWeaponId == choice.Definition.Id ? recipe.ConsumedWeaponId : recipe.SourceWeaponId;
                    if (!other.IsEmpty)
                    {
                        var otherLevel = recipe.SourceWeaponId == choice.Definition.Id ? recipe.RequiredConsumedWeaponLevel : recipe.RequiredWeaponLevel;
                        requirements = Add(requirements, Name(catalog, other) + " Lv" + otherLevel +
                            (recipe.ConsumedWeaponId == other ? english ? " (consumed)" : " (소모)" : string.Empty));
                    }
                    hints.Add(new RecipeHint(recipe.Title + (english ? " · weapon Lv" : " · 무기 Lv") + level,
                        requirements, recipe.RequiredPassiveId.Value));
                }
            }
            result.RecommendationHeader = hints.Count == 0 ? string.Empty : choice.IsEvolution
                ? english ? "Evolution requirements" : "진화 재료"
                : english ? "Recommended passives" : "추천 패시브";
            result.Hints = hints.AsReadOnly();
            var passiveNames = new List<string>();
            void AddPassive(ContentId passive)
            {
                if (passive.IsEmpty) return;
                var name = Name(catalog, passive); if (!passiveNames.Contains(name)) passiveNames.Add(name);
            }
            if (choice.IsEvolution) { AddPassive(choice.Evolution.RequiredPassiveId); AddPassive(choice.Evolution.AdditionalRequiredPassiveId); }
            else if (recipes != null) foreach (var recipe in recipes)
                if (!recipe.IsPassiveEvolution && (recipe.SourceWeaponId == choice.Definition.Id || recipe.ConsumedWeaponId == choice.Definition.Id))
                { AddPassive(recipe.RequiredPassiveId); AddPassive(recipe.AdditionalRequiredPassiveId); }
            result.RecommendedPassives = string.Join(" · ", passiveNames);
            return result;
        }

        private static RecipeHint[] NavalHints(IReadOnlyList<UpgradeDefinition> catalog, bool english)
        {
            var first = string.Empty; var second = string.Empty;
            for (var i = 0; i < NavalEvolutionRules.RequiredPassives.Length; i++)
            {
                var item = Name(catalog, new ContentId(NavalEvolutionRules.RequiredPassives[i])) + " Lv3";
                if (i < 3) first = Add(first, item); else second = Add(second, item);
            }
            return new[] { new RecipeHint(english ? "All five at Lv3" : "5종 모두 Lv3", first + "\n" + second, "passive.naval.hull") };
        }
        private static string PassiveRequirements(EvolutionDefinition recipe, IReadOnlyList<UpgradeDefinition> catalog)
        {
            var text = recipe.RequiredPassiveId.IsEmpty ? string.Empty : Name(catalog, recipe.RequiredPassiveId) + " Lv" + recipe.RequiredPassiveLevel;
            if (!recipe.AdditionalRequiredPassiveId.IsEmpty)
                text = Add(text, Name(catalog, recipe.AdditionalRequiredPassiveId) + " Lv" + recipe.AdditionalRequiredPassiveLevel);
            return text;
        }
        private static string Add(string first, string second) => string.IsNullOrEmpty(first) ? second : string.IsNullOrEmpty(second) ? first : first + " + " + second;
        private static UpgradeDefinition Find(IReadOnlyList<UpgradeDefinition> catalog, ContentId id)
        {
            if (catalog != null) foreach (var item in catalog) if (item.Id == id) return item;
            return default;
        }
        internal static string Name(IReadOnlyList<UpgradeDefinition> catalog, ContentId id)
        {
            var definition = Find(catalog, id);
            return string.IsNullOrEmpty(definition.Title) ? PrototypeLocalization.Get(id.Value + ".name", id.Value) : ContentDisplayNames.Clean(definition.Title);
        }
        private static string Bonus(float value, bool percent) => "+" + (value * (percent ? 100 : 1)).ToString("0.#", CultureInfo.InvariantCulture) + (percent ? "%" : string.Empty);
    }
}
