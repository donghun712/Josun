using Joseon.Core.Content;
using UnityEngine;

namespace Joseon.Gameplay.Data
{
    public enum EnemyBehaviourType
    {
        InfantryContact,
        SpearThrust,
        ArcherProjectile,
        BossCommander,
        Charger,
        BurstArcher
    }

    public enum BossPatternStyle { Mixed, Fan, Radial, Cross, SweepingFan, RotatingRadial }

    [CreateAssetMenu(menuName = "Joseon/Enemy", fileName = "Enemy_")]
    public sealed class EnemyData : ContentDefinition
    {
        [SerializeField, Min(1f)] private float maxHealth = 48f;
        [SerializeField, Min(0f)] private float moveSpeed = 1.75f;
        [SerializeField, Min(0f)] private float contactDamage = 9f;
        [SerializeField, Min(1)] private int experienceValue = 2;
        [SerializeField] private EnemyBehaviourType behaviour;
        [SerializeField] private BossPatternStyle bossPatternStyle;
        [SerializeField, Min(0.1f)] private float attackRange = 0.72f;
        [SerializeField, Min(0.05f)] private float attackCooldown = 0.8f;
        [SerializeField, Min(0f)] private float attackWindup;
        [SerializeField, Min(0.05f)] private float attackWidth = 0.7f;
        [SerializeField, Min(0.1f)] private float projectileSpeed = 7.5f;
        [SerializeField, Min(0.1f)] private float projectileLifetime = 1.8f;
        [SerializeField] private Color prototypeColor = new Color(0.88f, 0.25f, 0.2f);
        [SerializeField] private Vector2 prototypeSize = new Vector2(0.7f, 0.7f);
        [SerializeField] private string animationResource;
        [SerializeField] private Color spriteTint = Color.white;

        public float MaxHealth => maxHealth;
        public float MoveSpeed => moveSpeed;
        public float ContactDamage => contactDamage;
        public int ExperienceValue => experienceValue;
        public EnemyBehaviourType Behaviour => behaviour;
        public BossPatternStyle BossPatternStyle => bossPatternStyle;
        public float AttackRange => attackRange;
        public float AttackCooldown => attackCooldown;
        public float AttackWindup => attackWindup;
        public float AttackWidth => attackWidth;
        public float ProjectileSpeed => projectileSpeed;
        public float ProjectileLifetime => projectileLifetime;
        public Color PrototypeColor => prototypeColor;
        public Vector2 PrototypeSize => prototypeSize;
        public string AnimationResource => animationResource;
        public Color SpriteTint => spriteTint.a > 0f ? spriteTint : Color.white;
    }
}
