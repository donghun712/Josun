using System;
using UnityEngine;

namespace Joseon.Gameplay.Combat
{
    public sealed class Health : MonoBehaviour
    {
        public static event Action<Health, DamageRequest, DamageResult> AnyDamaged;
        public static event Action<Health, DamageRequest> AnyBlocked;
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(0f)] private float invulnerabilitySeconds;
        [SerializeField] private CombatTeam team = CombatTeam.Neutral;

        private float invulnerableUntil;
        private float damageTakenMultiplier = 1f;
        public int RevivalCharges { get; private set; }
        public float RegenerationPerSecond { get; private set; }
        public event Action<Health> AutomaticallyRevived;
        public void AddRevivalCharges(int amount) => RevivalCharges += Mathf.Max(0, amount);
        public void AddRegeneration(float amount) => RegenerationPerSecond = Mathf.Max(0, RegenerationPerSecond + amount);
        public void AdvanceRegeneration(float seconds)
        { if (seconds > 0 && !float.IsInfinity(seconds) && IsAlive) Heal(RegenerationPerSecond * seconds); }
        private void Update() => AdvanceRegeneration(Time.deltaTime);

        public event Action<Health, DamageResult> Damaged;
        public event Action<Health> Died;

        public float MaxHealth => maxHealth;
        public float CurrentHealth { get; private set; }
        public float NormalizedHealth => maxHealth <= 0f ? 0f : CurrentHealth / maxHealth;
        public CombatTeam Team => team;
        public bool IsAlive => CurrentHealth > 0f;
        public bool IsInvulnerable => Time.time < invulnerableUntil;
        public float DamageTakenMultiplier => damageTakenMultiplier;

        private void Awake()
        {
            CurrentHealth = maxHealth;
        }

        public void Initialize(CombatTeam newTeam, float newMaxHealth, float newInvulnerabilitySeconds = 0f)
        {
            team = newTeam;
            maxHealth = Mathf.Max(1f, newMaxHealth);
            invulnerabilitySeconds = Mathf.Max(0f, newInvulnerabilitySeconds);
            CurrentHealth = maxHealth;
            invulnerableUntil = 0f;
            damageTakenMultiplier = 1f;
            RevivalCharges = 0;
            RegenerationPerSecond = 0;
        }

        public DamageResult TakeDamage(DamageRequest request)
        {
            return TakeDamage(request, Time.time);
        }

        public DamageResult TakeDamage(DamageRequest request, float currentTime)
        {
            if (!IsAlive || request.Amount <= 0f || request.SourceTeam == team ||
                request.SourceTeam == CombatTeam.Neutral || currentTime < invulnerableUntil)
            {
                return new DamageResult(false, 0f, CurrentHealth, false);
            }

            var shield = GetComponent<Joseon.Gameplay.Weapons.RegeneratingShieldWeapon>();
            if (shield != null && shield.isActiveAndEnabled && shield.TryBlock())
            {
                invulnerableUntil = currentTime + invulnerabilitySeconds;
                AnyBlocked?.Invoke(this, request);
                return new DamageResult(false, 0f, CurrentHealth, false, true);
            }
            var damage = Mathf.Min(CurrentHealth, request.Amount * damageTakenMultiplier);
            invulnerableUntil = currentTime + invulnerabilitySeconds;
            return ApplyDamage(request, damage, currentTime);
        }

        // Hypothermia is not a weapon hit: do not consume a shield or change combat
        // invulnerability. Existing defense reduction and death/telemetry events still apply.
        public DamageResult TakeEnvironmentalDamage(float amount, string sourceId)
        {
            if (!IsAlive || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount))
                return new DamageResult(false, 0f, CurrentHealth, false);
            return ApplyDamage(new DamageRequest(null, CombatTeam.Neutral, amount, sourceId),
                Mathf.Min(CurrentHealth, amount * damageTakenMultiplier), Time.time);
        }

        private DamageResult ApplyDamage(DamageRequest request, float damage, float currentTime)
        {
            CurrentHealth -= damage;
            var killed = CurrentHealth <= 0f;
            var revived = killed && team == CombatTeam.Player && RevivalCharges > 0;
            if (revived)
            {
                RevivalCharges--;
                Revive(.5f, 2f, currentTime);
                killed = false;
            }
            var result = new DamageResult(true, damage, CurrentHealth, killed, revived: revived);
            Damaged?.Invoke(this, result);
            AnyDamaged?.Invoke(this, request, result);
            if (revived) AutomaticallyRevived?.Invoke(this);

            if (killed)
            {
                Died?.Invoke(this);
            }

            return result;
        }

        public void RestoreFull()
        {
            CurrentHealth = maxHealth;
            invulnerableUntil = 0f;
        }

        public float Heal(float amount)
        {
            if (amount <= 0f || !IsAlive) return 0f;
            var previous = CurrentHealth;
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            return CurrentHealth - previous;
        }

        public void MultiplyDamageTaken(float multiplier)
        {
            damageTakenMultiplier = Mathf.Clamp(damageTakenMultiplier * multiplier, 0.1f, 1f);
        }

        public bool Revive(float normalizedHealth, float invulnerabilityDuration, float currentTime)
        {
            if (IsAlive || normalizedHealth <= 0f || normalizedHealth > 1f || invulnerabilityDuration < 0f)
            {
                return false;
            }

            CurrentHealth = Mathf.Max(1f, maxHealth * normalizedHealth);
            invulnerableUntil = currentTime + invulnerabilityDuration;
            return true;
        }

        public void IncreaseMaxHealth(float amount, bool healByAmount)
        {
            if (amount <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            maxHealth += amount;
            if (healByAmount)
            {
                CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            }
        }
    }
}
