using Joseon.Core.Content;

namespace Joseon.Gameplay.Progression
{
    // Ship evolution is deliberately NOT an ordinary weapon Lv5 recipe and replaces no loadout item.
    public sealed class NavalEvolutionRules
    {
        public const string EvolutionId = "evolution.ship.turtle";
        public static readonly string[] RequiredPassives = { "passive.naval.hull", "passive.naval.firepower", "passive.naval.reload", "passive.naval.oars", "passive.naval.range" };
        public bool Evolved { get; private set; }
        public bool WasGuaranteed { get; private set; }
        public bool CanEvolve(LoadoutRuntime loadout)
        {
            if (Evolved || loadout == null) return false;
            foreach (var id in RequiredPassives) if (loadout.GetLevel(new ContentId(id)) < 3) return false;
            return true;
        }
        public UpgradeChoice Choice => new UpgradeChoice(new EvolutionDefinition(new ContentId(EvolutionId),
            new ContentId("ship.panok"), 1, default, 0,
            new UpgradeDefinition(new ContentId("ship.turtle"), LoadoutCategory.Passive, 1, UpgradeType.DamageReduction, .15f,
                "거북선 개조", "선박 패시브 5종 Lv3 이상 · 피해 15% 감소 · 전후좌우 사격 · 용머리 화염 Lv1 자동 지급"),
            "거북선 개조", "기존 장비와 내구도 유지 · 용머리 화염 Lv1을 고유무장 칸에 지급합니다."));
        public void MarkGuaranteed() => WasGuaranteed = true;
        public bool TryEvolve(LoadoutRuntime loadout)
        { if (!CanEvolve(loadout)) return false; Evolved = true; return true; }
    }
}
