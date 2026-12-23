namespace Joseon.Gameplay.Combat
{
    public readonly struct DamageResult
    {
        public DamageResult(bool applied, float damage, float remainingHealth, bool killed, bool blocked = false,
            bool revived = false)
        {
            Applied = applied;
            Damage = damage;
            RemainingHealth = remainingHealth;
            Killed = killed;
            Blocked = blocked;
            Revived = revived;
        }

        public bool Applied { get; }
        public float Damage { get; }
        public float RemainingHealth { get; }
        public bool Killed { get; }
        public bool Blocked { get; }
        public bool Revived { get; }
    }
}
