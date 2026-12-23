using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Pooling;
using Joseon.Gameplay.Prototype;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    [RequireComponent(typeof(PlayerFacing))]
    public sealed class AreaWeapon : MonoBehaviour, IWeaponRuntime
    {
        public const int MaximumActiveAreas = 16;
        private ReusablePool<TimedWeaponArea> pool;
        private GameObject effectRoot;
        private PlayerFacing facing;
        private WeaponBehaviourType behaviour;
        private float remaining;
        private bool preparing;
        private float radius;
        private float duration;
        private float interval;
        private float delay;
        private Color color;
        private readonly SharedAreaHitCadence sharedHits = new SharedAreaHitCadence();
        private System.Func<Joseon.Gameplay.Combat.Health, bool> hitFilter;
        public float Damage { get; private set; }
        public float Cooldown { get; private set; }
        public float Range { get; private set; }
        public float Radius => radius;
        public float Duration => duration;
        public int EffectsCreated => pool == null ? 0 : pool.TotalCreated;
        public int ActiveEffects => pool == null ? 0 : pool.ActiveCount;
        public string TelemetryId { get; set; } = "weapon.fire";

        public void Initialize(WeaponData data)
        {
            facing = GetComponent<PlayerFacing>();
            behaviour = data.Behaviour;
            TelemetryId = data.Id.Value;
            Damage = data.Damage;
            Cooldown = Mathf.Max(0.1f, data.Cooldown);
            Range = data.Range;
            radius = data.SecondarySize;
            duration = data.EffectDuration;
            interval = data.TickInterval;
            sharedHits.Clear();
            hitFilter = data.Id.Value == "weapon.fire" ? (System.Func<Joseon.Gameplay.Combat.Health, bool>)
                (target => sharedHits.TryHit(target, Time.time, interval)) : null;
            delay = behaviour == WeaponBehaviourType.ThrownExplosion ? data.ActivationDelay : 0f;
            color = data.Id.Value == "weapon.fire.evolved" ? new Color(.68f, .42f, .85f, .12f) : new Color(1f, .32f, .1f, .5f);
            effectRoot = new GameObject("Temporary Weapon Areas");
            pool = new ReusablePool<TimedWeaponArea>(CreateEffect, item => item.gameObject.SetActive(true), item => item.gameObject.SetActive(false));
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f || pool == null) return;
            remaining -= Time.deltaTime;
            if (!preparing && remaining > 0f && remaining <= Mathf.Min(.15f, Cooldown * .3f))
            {
                preparing = true; WeaponAttackFeedback.Prepare(gameObject, behaviour, facing.Direction, remaining);
            }
            if (remaining > 0f) return;
            FireImmediate();
            remaining = Cooldown;
        }

        public TimedWeaponArea FireImmediate()
        {
            preparing = false;
            if (pool.ActiveCount >= MaximumActiveAreas) return null;
            var effect = pool.Get();
            var origin = (Vector2)transform.position;
            var target = origin + facing.Direction.normalized * Range;
            effect.Launch(gameObject, origin, target, radius, Damage, duration, interval, delay,
                behaviour == WeaponBehaviourType.ThrownExplosion, color, TelemetryId, item => pool.Release(item), hitFilter);
            WeaponAttackFeedback.Report(gameObject, behaviour, facing.Direction);
            PlayerCosmeticsController.BindWeapon(effect.gameObject, gameObject, TelemetryId);
            return effect;
        }

        private TimedWeaponArea CreateEffect()
        {
            var actor = new GameObject("Temporary Area (Pooled)");
            actor.transform.SetParent(effectRoot.transform, false);
            actor.AddComponent<SpriteRenderer>();
            actor.AddComponent<PrototypeVisual>();
            return actor.AddComponent<TimedWeaponArea>();
        }

        public void MultiplyDamage(float multiplier) => Damage = Mathf.Max(0f, Damage * multiplier);
        public void MultiplyCooldown(float multiplier) => Cooldown = Mathf.Max(0.1f, Cooldown * multiplier);
        internal void MultiplyRadius(float multiplier) => radius = Mathf.Max(.05f,radius*multiplier);
        public void MultiplyRange(float multiplier) { Range = Mathf.Max(0.1f, Range * multiplier); MultiplyRadius(multiplier); }
        public void MultiplyDuration(float multiplier) => duration = Mathf.Max(0.05f, duration * multiplier);
        private void OnDisable()
        {
            if (preparing) WeaponAttackFeedback.CancelPreparation(gameObject, behaviour);
            preparing = false;
            CancelAllEffects();
        }
        public void CancelAllEffects()
        {
            sharedHits.Clear();
            if (effectRoot == null) return;
            foreach (var area in effectRoot.GetComponentsInChildren<TimedWeaponArea>()) area.Cancel();
        }
        private void OnDestroy()
        {
            CancelAllEffects();
            if (effectRoot == null) return;
            if (Application.isPlaying) Destroy(effectRoot); else DestroyImmediate(effectRoot);
        }
    }
}
