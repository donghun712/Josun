using Joseon.Gameplay.Prototype;

namespace Joseon.Gameplay.Persistence
{
    public enum CollectionCategory { Weapons, NationalTreasures }
    public static class CollectionBonusCatalog
    {
        // Both collection kinds add within one collection layer; account/passive layers multiply it.
        public static float GetBonus(ProfileSaveData profile, CollectibleBonusKind kind) =>
            (profile == null ? 0f : NationalTreasureCatalog.GetBonus(profile, (int)kind)) + WeaponCollectionCatalog.GetBonus(profile, kind);
        public static string StatName(CollectibleBonusKind kind) => kind switch
        {
            CollectibleBonusKind.Attack => PrototypeLocalization.Get("collectible.stat.attack", "공격력"),
            CollectibleBonusKind.Health => PrototypeLocalization.Get("collectible.stat.health", "최대 체력"),
            CollectibleBonusKind.MoveSpeed => PrototypeLocalization.Get("collectible.stat.move", "이동 속도"),
            CollectibleBonusKind.Defense => PrototypeLocalization.Get("collectible.stat.defense", "방어력"),
            CollectibleBonusKind.Luck => PrototypeLocalization.Get("collectible.stat.luck", "행운"),
            CollectibleBonusKind.Experience => PrototypeLocalization.Get("collectible.stat.experience", "경험치 획득"),
            CollectibleBonusKind.AttackSpeed => PrototypeLocalization.Get("collectible.stat.attack_speed", "공격 속도"),
            CollectibleBonusKind.Area => PrototypeLocalization.Get("collectible.stat.area", "공격 범위"),
            CollectibleBonusKind.Duration => PrototypeLocalization.Get("collectible.stat.duration", "지속시간"),
            CollectibleBonusKind.Magnetism => PrototypeLocalization.Get("collectible.stat.magnetism", "자력"),
            CollectibleBonusKind.Currency => PrototypeLocalization.Get("collectible.stat.currency", "재화 획득"),
            CollectibleBonusKind.ProjectileSpeed => PrototypeLocalization.Get("collectible.stat.projectile_speed", "투사체 속도"),
            _ => throw new System.ArgumentOutOfRangeException(nameof(kind))
        };
        public static string WeaponEffect(WeaponCollectibleDefinition entry)
        {
            var parts = new string[entry.bonusKinds.Length];
            for (var i = 0; i < parts.Length; i++) parts[i] = StatName((CollectibleBonusKind)entry.bonusKinds[i]) + " +1%";
            return string.Join(" · ", parts);
        }
    }
}
