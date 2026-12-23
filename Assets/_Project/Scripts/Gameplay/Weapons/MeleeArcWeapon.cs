using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Data;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    [RequireComponent(typeof(PlayerFacing))]
    public sealed class MeleeArcWeapon : MonoBehaviour, IWeaponRuntime
    {
        [SerializeField, Min(0.05f)] private float cooldown = 0.65f;
        public const float InitialHwandoRange = 1.35f;
        public const float InitialHwandoArc = 60f;
        [SerializeField, Min(0.1f)] private float range = InitialHwandoRange;
        [SerializeField, Range(1f, 360f)] private float arcDegrees = InitialHwandoArc;
        [SerializeField, Min(0f)] private float damage = 24f;

        private readonly Collider2D[] hits = new Collider2D[64];
        private PlayerFacing facing;
        private float nextAttackTime;
        private bool preparing;
        private int repeatRemaining;
        private float repeatAt;
        private Vector2 attackDirection;
        private readonly System.Collections.Generic.HashSet<Health> damagedTargets = new System.Collections.Generic.HashSet<Health>();
        public const float DoubleSlashDelay = .20f;
        public int StrikesPerAttack { get; private set; } = 1;
        public bool HasPendingRepeat => repeatRemaining > 0;
        public float ArcDegrees => arcDegrees;
        public void SetStrikesPerAttack(int count)
        {
            count = Mathf.Clamp(count, 1, 2);
            if (StrikesPerAttack == count) return;
            StrikesPerAttack = count; repeatRemaining = 0;
        }
        private MeleeWeaponEffectVisual effectVisual;
        public MeleeWeaponEffectVisual EffectVisual => effectVisual;
        public bool IsSaingeom { get; private set; }
        public void SetSaingeom(bool enabled) => IsSaingeom = enabled;
        public bool HasAlternatingStrikes { get; private set; }
        public int SpecialAttackStep { get; private set; }
        public SaingeomSpecialStrike LastSpecialStrike { get; private set; }
        private readonly System.Collections.Generic.List<SaingeomSpecialStrike> specialStrikes = new System.Collections.Generic.List<SaingeomSpecialStrike>();
        private int recycleStrike;
        public const int MaximumSpecialStrikes = 8;
        public void SetAlternatingStrikes(bool enabled)
        {
            if (HasAlternatingStrikes == enabled) return;
            HasAlternatingStrikes = enabled; ResetSpecialStrikes();
        }

        public event System.Action Attacked;
        public float Cooldown => cooldown;
        public float AttackInterval => Mathf.Max(cooldown, StrikesPerAttack > 1 ? DoubleSlashDelay + .10f : cooldown);
        public float Range => range;
        public float Damage => damage;
        public string TelemetryId { get; set; } = "weapon.sword";

        private void Awake()
        {
            facing = GetComponent<PlayerFacing>();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || Time.deltaTime <= 0f) return;
            if (repeatRemaining > 0)
            {
                if (Time.time >= repeatAt)
                {
                    repeatRemaining--; PerformStrike(attackDirection);
                    // Allow a visible recovery after the second slash, even on a slow frame.
                    nextAttackTime = Mathf.Max(nextAttackTime, Time.time + .10f);
                }
                return;
            }
            // Show anticipation near the end of the existing cooldown, without delaying damage.
            var remaining = nextAttackTime - Time.time;
            if (!preparing && remaining > 0f && remaining <= Mathf.Min(.12f, cooldown * .3f))
            {
                preparing = true;
                WeaponAttackFeedback.Prepare(gameObject, WeaponBehaviourType.SwordArc, facing.Direction, remaining);
            }
            if (Time.time < nextAttackTime)
            {
                return;
            }

            Attack();
        }

        public int Attack()
        {
            preparing = false;
            attackDirection = facing.Direction;
            repeatRemaining = StrikesPerAttack - 1; repeatAt = Time.time + DoubleSlashDelay;
            nextAttackTime = Time.time + AttackInterval;
            return PerformStrike(attackDirection);
        }

#if JOSEON_RELEASE_DIAGNOSTICS
        internal int Swings, NearbyTargets, HitsApplied;
#endif
        private int PerformStrike(Vector2 forward)
        {
#if JOSEON_RELEASE_DIAGNOSTICS
            Swings++;
#endif
            var count = Physics2D.OverlapCircle(transform.position, range, ContactFilter2D.noFilter, hits);
            damagedTargets.Clear();
            var damaged = 0;
            for (var i = 0; i < count; i++)
            {
                var candidate = hits[i].GetComponentInParent<Health>();
                if (candidate == null || candidate.Team != CombatTeam.Enemy || !candidate.IsAlive)
                {
                    continue;
                }

#if JOSEON_RELEASE_DIAGNOSTICS
                NearbyTargets++;
#endif
                var direction = ((Vector2)candidate.transform.position - (Vector2)transform.position).normalized;
                // Subtracting large world coordinates can push an exact edge hit just outside the arc.
                const float boundaryToleranceDegrees = .01f;
                if (Vector2.Angle(forward, direction) > arcDegrees * 0.5f + boundaryToleranceDegrees || !damagedTargets.Add(candidate))
                {
                    continue;
                }

                var contact = DamageContact.OnCollider(hits[i], direction.sqrMagnitude > .001f ? direction : forward, ImpactKind.Sword);
                if (candidate.TakeDamage(new DamageRequest(gameObject, CombatTeam.Player, damage, TelemetryId, contact)).Applied)
                {
                    damaged++;
#if JOSEON_RELEASE_DIAGNOSTICS
                    HitsApplied++;
#endif
                }
            }

            Attacked?.Invoke();
            if (effectVisual == null)
            {
                var actor = new GameObject("Temporary Sword Stroke"); actor.transform.SetParent(transform, false);
                effectVisual = actor.AddComponent<MeleeWeaponEffectVisual>();
            }
            effectVisual.Show(transform.position, forward, range, arcDegrees, 0f, false, IsSaingeom);
            PlayerCosmeticsController.BindWeapon(effectVisual.gameObject, gameObject, TelemetryId);
            if (HasAlternatingStrikes)
            {
                SpecialAttackStep = (SpecialAttackStep + 1) % 4;
                if (SpecialAttackStep == 2 || SpecialAttackStep == 0)
                    LaunchSpecialStrike(SpecialAttackStep == 2 ? SaingeomStrikeKind.BladeWave : SaingeomStrikeKind.Lightning, forward);
            }
            WeaponAttackFeedback.Report(gameObject, WeaponBehaviourType.SwordArc, forward);
            return damaged;
        }

        private void LaunchSpecialStrike(SaingeomStrikeKind kind, Vector2 forward)
        {
            var strike = specialStrikes.Find(candidate => !candidate.IsActive);
            if (strike == null && specialStrikes.Count < MaximumSpecialStrikes)
            {
                var actor = new GameObject("Saingeom special strike (pooled)"); actor.transform.SetParent(transform, false);
                strike = actor.AddComponent<SaingeomSpecialStrike>(); specialStrikes.Add(strike);
            }
            if (strike == null) { strike = specialStrikes[recycleStrike++ % specialStrikes.Count]; strike.Cancel(); }
            strike.Launch(gameObject, kind, transform.position, forward, damage, range);
            PlayerCosmeticsController.BindWeapon(strike.gameObject, gameObject, TelemetryId);
            LastSpecialStrike = strike;
        }

        private void ResetSpecialStrikes()
        {
            SpecialAttackStep = 0; LastSpecialStrike = null; recycleStrike = 0;
            foreach (var strike in specialStrikes) if (strike != null) strike.Cancel();
        }

        private void OnDisable()
        {
            if (preparing) WeaponAttackFeedback.CancelPreparation(gameObject, WeaponBehaviourType.SwordArc);
            preparing = false; repeatRemaining = 0;
            if (effectVisual != null) effectVisual.Hide();
            ResetSpecialStrikes();
        }
        private void OnDestroy()
        {
            foreach (var strike in specialStrikes) if (strike != null)
            { if (Application.isPlaying) Destroy(strike.gameObject); else DestroyImmediate(strike.gameObject); }
            specialStrikes.Clear();
            if (effectVisual == null) return; effectVisual.Hide();
            if (Application.isPlaying) Destroy(effectVisual.gameObject); else DestroyImmediate(effectVisual.gameObject);
        }

        public void Initialize(float initialDamage, float initialCooldown, float initialRange, float initialArcDegrees)
        {
            if (facing == null) facing = GetComponent<PlayerFacing>();
            damage = Mathf.Max(0f, initialDamage);
            cooldown = Mathf.Max(0.05f, initialCooldown);
            range = Mathf.Max(0.1f, initialRange);
            arcDegrees = Mathf.Clamp(initialArcDegrees, 1f, 360f);
        }

        public void MultiplyDamage(float multiplier)
        {
            damage = Mathf.Max(0f, damage * multiplier);
        }

        public void MultiplyCooldown(float multiplier)
        {
            cooldown = Mathf.Max(0.12f, cooldown * multiplier);
        }

        public void MultiplyRange(float multiplier)
        {
            range = Mathf.Max(0.1f, range * multiplier);
        }
    }
}
