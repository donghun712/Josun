using Joseon.Core.Content;
using Joseon.Gameplay.Prototype;

namespace Joseon.Gameplay.Progression
{
    public static class PassiveEvolutionCatalog
    {
        public const string MovementId = "passive.move_speed";
        public const string HorseId = "passive.move_speed.mounted";
        public const string HorseEvolutionId = "evolution.move_speed.mount";
        public static EvolutionDefinition Horse(UpgradeDefinition movement)
        {
            var title = PrototypeLocalization.Get(HorseId + ".name", "말 (승마)");
            var description = PrototypeLocalization.Get(HorseId + ".description",
                "이동 속도 최대 강화 → 말 · 선택하면 승마 · 기존 이동 속도 보너스 유지");
            var horse = new UpgradeDefinition(new ContentId(HorseId), LoadoutCategory.Passive, 1,
                UpgradeType.MoveSpeed, 0f, title, description);
            // Unlike weapon evolution, this passive needs no second ingredient.
            return new EvolutionDefinition(new ContentId(HorseEvolutionId), movement.Id, movement.MaxLevel,
                default, 0, horse, title, description);
        }
    }
}
