using Joseon.Core.Content;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using UnityEngine;

namespace Joseon.Gameplay.Data
{
    public enum WeaponBehaviourType
    {
        SwordArc,
        SpearThrust,
        BowProjectile,
        MatchlockShot,
        OrbitCoins,
        FireArea,
        ThrownExplosion,
        RegeneratingShield,
        NavalCannon,
        NavalArchers,
        NavalScatter,
        NavalMouthFlame,
        RoyalAura,
        SingijeonRocket,
        RoyalSeal
    }

    [CreateAssetMenu(menuName = "Joseon/Weapon", fileName = "Weapon_")]
    public sealed class WeaponData : ContentDefinition
    {
        [SerializeField, Min(0f)] private float damage = 24f;
        [SerializeField, Min(0.05f)] private float cooldown = 0.65f;
        [SerializeField, Min(0.1f)] private float range = 2.1f;
        [SerializeField, Range(1f, 360f)] private float arcDegrees = 90f;
        [SerializeField, Min(1)] private int maxLevel = 5;
        [SerializeField] private UpgradeType levelUpEffect = UpgradeType.SwordDamage;
        [SerializeField] private float levelUpEffectValue = 0.10f;
        [SerializeField] private string debugDisplayName = "임시 도검";
        [SerializeField] private string debugLevelUpDescription = "강화마다 피해량·범위·공격 속도 +10% (합산)";
        [SerializeField] private WeaponBehaviourType behaviour;
        [SerializeField, Min(0.05f)] private float secondarySize = 0.65f;
        [SerializeField, Min(0.1f)] private float projectileSpeed = 9f;
        [SerializeField, Min(0.1f)] private float projectileLifetime = 2f;
        [SerializeField, Range(1, 12)] private int projectileCount = 3;
        [SerializeField, Range(1, 2)] private int orbitRings = 1;
        [SerializeField, Min(0.1f)] private float orbitSpeed = 2.4f;
        [SerializeField, Min(0.05f)] private float effectDuration = 3f;
        [SerializeField, Min(0.05f)] private float tickInterval = 0.5f;
        [SerializeField, Min(0f)] private float activationDelay = 0.75f;
        [SerializeField] private bool cancelsEnemyProjectiles;
        [SerializeField, Min(1)] private int penetrationTargetCount = 1;
        [SerializeField, Min(0f)] private float knockbackDistance;
        [SerializeField] private bool leavesFireTrail;
        [SerializeField] private bool piercesToMaximumRange;
        [SerializeField, Min(0f)] private float fireTrailDamage = 12f;

        public float Damage => damage;
        public float Cooldown => cooldown;
        public float Range => range;
        public float ArcDegrees => arcDegrees;
        public int MaxLevel => maxLevel;
        public float LevelUpEffectValue => levelUpEffectValue;
        public WeaponBehaviourType Behaviour => behaviour;
        public float SecondarySize => secondarySize;
        public float ProjectileSpeed => projectileSpeed;
        public float ProjectileLifetime => projectileLifetime;
        public int ProjectileCount => projectileCount;
        public int OrbitRings => orbitRings;
        public float OrbitSpeed => orbitSpeed;
        public float EffectDuration => effectDuration;
        public float TickInterval => tickInterval;
        public float ActivationDelay => activationDelay;
        public bool CancelsEnemyProjectiles => cancelsEnemyProjectiles;
        public int PenetrationTargetCount => Mathf.Max(1, penetrationTargetCount);
        public float KnockbackDistance => knockbackDistance;
        public bool LeavesFireTrail => leavesFireTrail;
        public bool PiercesToMaximumRange => piercesToMaximumRange;
        public float FireTrailDamage => fireTrailDamage;
        public const float SwordRangePerLevel = .05f;
        public float LevelUpRangeBonus => behaviour == WeaponBehaviourType.SwordArc ? SwordRangePerLevel :
            behaviour == WeaponBehaviourType.FireArea || behaviour == WeaponBehaviourType.ThrownExplosion || behaviour == WeaponBehaviourType.RoyalAura ||
            behaviour == WeaponBehaviourType.SingijeonRocket || behaviour == WeaponBehaviourType.RoyalSeal ? levelUpEffectValue : 0f;
        public float LevelUpAttackSpeedBonus => behaviour == WeaponBehaviourType.SwordArc || behaviour == WeaponBehaviourType.RegeneratingShield ? levelUpEffectValue : 0f;
        public float LevelUpDurationBonus => behaviour == WeaponBehaviourType.FireArea ? levelUpEffectValue : 0f;

        public UpgradeDefinition ToUpgradeDefinition()
        {
            return new UpgradeDefinition(
                Id,
                LoadoutCategory.Weapon,
                maxLevel,
                levelUpEffect,
                levelUpEffectValue,
                PrototypeLocalization.Get(NameLocalizationKey, debugDisplayName),
                PrototypeLocalization.Get(DescriptionLocalizationKey, debugLevelUpDescription));
        }
    }
}
