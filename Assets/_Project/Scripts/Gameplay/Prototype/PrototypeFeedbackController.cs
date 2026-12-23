using System.Collections.Generic;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Pickups;
using Joseon.Gameplay.Pooling;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Weapons;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public sealed class PrototypeFeedbackController : MonoBehaviour
    {
        public const int EffectCapacity = 96;
        private const int PlayerEffectReserve = 8;
        private const float LossHold = .10f;
        private const float LossFade = .30f;
        private const float DirectionHold = .14f;
        private const float DirectionDuration = .42f;
        private ReusablePool<PrototypeFeedbackEffect> pool;
        private readonly Dictionary<Health, float> nextHit = new Dictionary<Health, float>();
        private readonly List<Health> expired = new List<Health>();
        private float cleanupAt;
        private CameraFollow2D cameraFollow;
        private Health trackedPlayer;
        private float lossStartHealth, lossStartedAt, lastMaxHealth;
        private float directionEndsAt;
        private Vector2 incomingSide;
        private bool coldLoss;
        private bool blockedDirection;
        public int EffectsCreated => pool == null ? 0 : pool.TotalCreated;
        public int ActiveEffects => pool == null ? 0 : pool.ActiveCount;
        public int WeaponFeedbackCount { get; private set; }
        private void Awake()
        {
            if (GetComponent<CombatDamageNumbers>() == null) gameObject.AddComponent<CombatDamageNumbers>();
            CombatSoundBus.Ensure(gameObject);
            pool = new ReusablePool<PrototypeFeedbackEffect>(CreateEffect, ActivateEffect, DeactivateEffect);
        }
        private void OnEnable()
        {
            Health.AnyDamaged += OnAnyDamaged; ExperienceGem.AnyCollected += OnExperienceCollected;
            Health.AnyBlocked += OnAnyBlocked;
            FieldPickup.AnyCollected += OnFieldPickupCollected; RewardChest.AnyCollected += OnRewardChestCollected;
            WeaponAttackFeedback.AnyPerformed += OnWeaponAttack;
        }
        private void OnDisable()
        {
            Health.AnyDamaged -= OnAnyDamaged; ExperienceGem.AnyCollected -= OnExperienceCollected;
            Health.AnyBlocked -= OnAnyBlocked;
            FieldPickup.AnyCollected -= OnFieldPickupCollected; RewardChest.AnyCollected -= OnRewardChestCollected;
            WeaponAttackFeedback.AnyPerformed -= OnWeaponAttack; nextHit.Clear();
            trackedPlayer = null;
            foreach (var effect in GetComponentsInChildren<PrototypeFeedbackEffect>(true)) effect.Stop();
        }
        private void Update()
        {
            if (Time.unscaledTime < cleanupAt) return; cleanupAt = Time.unscaledTime + 1;
            expired.Clear(); foreach (var entry in nextHit) if (entry.Key == null || entry.Value < Time.unscaledTime) expired.Add(entry.Key);
            foreach (var target in expired) nextHit.Remove(target);
        }
        private void OnAnyDamaged(Health target, DamageRequest request, DamageResult result)
        {
            if (!result.Applied || target == null) return;
            var player = target.Team == CombatTeam.Player;
            if (player)
            {
                OnPlayerDamaged(target, request, result);
                return;
            }

            // NavalProjectile already plays its own wood impact at the point of contact.
            if (request.Contact.Kind == ImpactKind.Cannon && request.SourceTeam == CombatTeam.Player) return;
            if (nextHit.TryGetValue(target, out var next) && Time.unscaledTime < next) return;
            nextHit[target] = Time.unscaledTime + .10f;
            var contact = request.Contact;
            var cue = contact.Kind switch
            {
                ImpactKind.Sword => CombatSoundCue.SwordImpact,
                ImpactKind.Spear => CombatSoundCue.SpearImpact,
                ImpactKind.Arrow => CombatSoundCue.ArrowImpact,
                ImpactKind.Matchlock => CombatSoundCue.MatchlockImpact,
                _ => result.Killed ? CombatSoundCue.EnemyDefeat : CombatSoundCue.EnemyHit
            };
            CombatSoundBus.Emit(cue, target.transform.position);
            if (PrototypeAccessibilitySettings.ReducedEffects) return;
            if (contact.Kind == ImpactKind.None)
            {
                Spawn(target.transform.position, new Color(1, .94f, .8f, .50f), result.Killed ? .24f : .12f, .10f, 1.6f);
                return;
            }

            var pattern = contact.Kind switch
            {
                ImpactKind.Sword => ImpactPattern.Slash,
                ImpactKind.Spear => ImpactPattern.Thrust,
                ImpactKind.Arrow => ImpactPattern.Chip,
                _ => ImpactPattern.Shot
            };
            var axis = pattern == ImpactPattern.Slash
                ? new Vector2(-contact.Direction.y, contact.Direction.x)
                : contact.Direction;
            if (!SpawnImpact(contact.Point, axis, pattern, false)) return;
            var heavy = contact.Kind == ImpactKind.Matchlock ||
                ((contact.Kind is ImpactKind.Sword or ImpactKind.Spear) && result.Damage >= target.MaxHealth * .40f);
            if (!result.Killed) target.GetComponent<EnemySpriteAnimation>()?.ReactToHit(contact.Direction, heavy);
        }

        private void OnPlayerDamaged(Health target, DamageRequest request, DamageResult result)
        {
            var cold = request.SourceId == PrototypeColdExposure.DamageSourceId;
            var now = Time.time;
            TrackPlayer(target);
            if (result.Revived)
            {
                lossStartHealth = target.NormalizedHealth;
            }
            else
            {
                var before = Mathf.Clamp01((result.RemainingHealth + result.Damage) / target.MaxHealth);
                lossStartHealth = target.MaxHealth != lastMaxHealth ? before : LossTrailAt(before, now);
            }
            lastMaxHealth = target.MaxHealth;
            lossStartedAt = now;
            coldLoss = cold;

            var cue = cold ? CombatSoundCue.ColdDamage
                : request.Contact.Kind == ImpactKind.Arrow ? CombatSoundCue.PlayerArrowHit : CombatSoundCue.PlayerHit;
            CombatSoundBus.Emit(cue, target.transform.position);
            if (cold)
            {
                target.GetComponent<PrototypeDamageFlash>()?.Flash(new Color(.57f, .83f, 1f));
                SpawnImpact((Vector2)target.transform.position + Vector2.down * .24f, Vector2.up, ImpactPattern.Frost, true);
                return;
            }

            RecordIncomingSide(target, request, false);
            if (request.Contact.Kind == ImpactKind.Arrow)
                SpawnImpact(request.Contact.Point, request.Contact.Direction, ImpactPattern.Chip, true);
        }

        private void OnAnyBlocked(Health target, DamageRequest request)
        {
            if (target == null || target.Team != CombatTeam.Player) return;
            RecordIncomingSide(target, request, true);
            var side = incomingSide == Vector2.zero ? Vector2.up : incomingSide;
            SpawnImpact((Vector2)target.transform.position + side * .63f, side, ImpactPattern.Shield, true);
        }

        private void RecordIncomingSide(Health target, DamageRequest request, bool blocked)
        {
            TrackPlayer(target);
            incomingSide = request.Contact.Kind != ImpactKind.None ? -request.Contact.Direction :
                request.Source != null ? ((Vector2)(request.Source.transform.position - target.transform.position)).normalized : Vector2.zero;
            directionEndsAt = Time.time + DirectionDuration;
            blockedDirection = blocked;
        }

        private void TrackPlayer(Health target)
        {
            if (trackedPlayer == target) return;
            trackedPlayer = target;
            lossStartHealth = target.NormalizedHealth;
            lastMaxHealth = target.MaxHealth;
            directionEndsAt = 0f;
        }

        private float LossTrailAt(float health, float now)
        {
            var progress = Mathf.Clamp01((now - lossStartedAt - LossHold) / LossFade);
            return Mathf.Lerp(Mathf.Max(health, lossStartHealth), health, progress);
        }

        internal float PlayerHealthTrail(Health target, out bool frost)
        {
            TrackPlayer(target);
            var current = target.NormalizedHealth;
            if (target.MaxHealth != lastMaxHealth) lossStartHealth = current;
            lastMaxHealth = target.MaxHealth;
            frost = coldLoss;
            return LossTrailAt(current, Time.time);
        }

        internal bool TryGetPlayerHitDirection(Health target, out Vector2 side, out Color tint)
        {
            side = incomingSide;
            tint = blockedDirection ? new Color(.66f, .95f, 1f) : new Color(1f, .51f, .42f);
            tint.a = Mathf.Clamp01((directionEndsAt - Time.time) / (DirectionDuration - DirectionHold));
            return trackedPlayer == target && side != Vector2.zero && tint.a > 0f;
        }
        private void OnExperienceCollected(Vector3 position)
        {
            if (!PrototypeAccessibilitySettings.ReducedEffects) Spawn(position, new Color(.3f, 1, .6f, .5f), .12f, .12f, 1.6f);
            CombatSoundBus.Emit(CombatSoundCue.Experience, position);
        }
        private void OnFieldPickupCollected(Vector3 position, FieldPickupType type)
        {
            var color = type == FieldPickupType.Collectible ? new Color(.8f, .4f, 1, .65f) :
                type == FieldPickupType.Healing ? new Color(1, .25f, .35f, .65f) :
                type == FieldPickupType.ExperienceMagnet ? new Color(.25f, .7f, 1, .65f) : new Color(1, .8f, .1f, .65f);
            Spawn(position, color, .22f, .22f, 2); CombatSoundBus.Emit(CombatSoundCue.Pickup, position);
        }
        private void OnRewardChestCollected(Vector3 position)
        { Spawn(position, new Color(1, .8f, .3f, .65f), .38f, .35f, 2); CombatSoundBus.Emit(CombatSoundCue.Chest, position); }
        public static CombatSoundCue WeaponCue(WeaponBehaviourType behaviour) => behaviour switch
        {
            WeaponBehaviourType.SwordArc => CombatSoundCue.Sword, WeaponBehaviourType.SpearThrust => CombatSoundCue.Spear,
            WeaponBehaviourType.BowProjectile => CombatSoundCue.Bow, WeaponBehaviourType.MatchlockShot => CombatSoundCue.Matchlock,
            WeaponBehaviourType.OrbitCoins => CombatSoundCue.Wisp, WeaponBehaviourType.FireArea => CombatSoundCue.Fire,
            WeaponBehaviourType.ThrownExplosion => CombatSoundCue.Throw, WeaponBehaviourType.RoyalAura => CombatSoundCue.Aura,
            WeaponBehaviourType.RegeneratingShield => CombatSoundCue.ShieldReady, WeaponBehaviourType.NavalCannon => CombatSoundCue.Cannon,
            WeaponBehaviourType.NavalArchers => CombatSoundCue.Volley, WeaponBehaviourType.NavalScatter => CombatSoundCue.Matchlock,
            WeaponBehaviourType.SingijeonRocket => CombatSoundCue.Throw, WeaponBehaviourType.RoyalSeal => CombatSoundCue.WoodImpact,
            _ => CombatSoundCue.Fire
        };
        private void OnWeaponAttack(GameObject source, WeaponBehaviourType behaviour, Vector2 direction)
        {
            if (source == null) return;
            WeaponFeedbackCount++;
            // Body animation stays primary-only. Every weapon keeps its own sound;
            // native weapon effects need no additional colored box or second slash.
            CombatSoundBus.Emit(WeaponCue(behaviour), source.transform.position);
            if (behaviour == WeaponBehaviourType.NavalCannon)
            {
                if (cameraFollow == null && Camera.main != null) cameraFollow = Camera.main.GetComponent<CameraFollow2D>();
                cameraFollow?.HeavyImpulse(-direction,.035f);
            }
        }
        private void Spawn(Vector3 position, Color color, float size, float duration, float expansion)
        {
            if (!CanSpawn(position, false)) return;
            pool.Get().Play(position, color, size, duration, expansion, ReleaseEffect);
        }
        private bool SpawnImpact(Vector2 point, Vector2 axis, ImpactPattern pattern, bool player)
        {
            if (!CanSpawn(point, player)) return false;
            pool.Get().PlayImpact(point, axis, pattern, PrototypeAccessibilitySettings.ReducedEffects || (!player && DecorativeLoad.Constrained), ReleaseEffect);
            return true;
        }
        private bool CanSpawn(Vector2 position, bool player)
        {
            if (pool == null || pool.ActiveCount >= EffectCapacity - (player ? 0 : PlayerEffectReserve)) return false;
            if (player) return true;
            if (DecorativeLoad.Constrained && pool.ActiveCount >= 32) return false;
            return DecorativeLoad.InView(position);
        }
        private PrototypeFeedbackEffect CreateEffect()
        {
            var actor = new GameObject("Combat feedback (pooled)"); actor.transform.SetParent(transform);
            actor.AddComponent<SpriteRenderer>(); actor.AddComponent<PrototypeVisual>(); return actor.AddComponent<PrototypeFeedbackEffect>();
        }
        private static void ActivateEffect(PrototypeFeedbackEffect effect) => effect.gameObject.SetActive(true);
        private static void DeactivateEffect(PrototypeFeedbackEffect effect) => effect.gameObject.SetActive(false);
        private void ReleaseEffect(PrototypeFeedbackEffect effect) => pool.Release(effect);
    }
}
