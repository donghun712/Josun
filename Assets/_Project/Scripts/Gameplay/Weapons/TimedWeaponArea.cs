using System;
using Joseon.Gameplay.Prototype;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    public sealed class TimedWeaponArea : MonoBehaviour
    {
        private readonly WeaponAreaDamage areaDamage = new WeaponAreaDamage();
        private GameObject owner;
        private Vector2 origin;
        private Vector2 destination;
        private float elapsed;
        private float delay;
        private float duration;
        private float interval;
        private float nextTick;
        private float radius;
        private float damage;
        private bool explosive;
        private bool detonated;
        private bool activeEffect;
        private string telemetryId;
        private Action<TimedWeaponArea> release;
        private WeaponEffectVisual visual;
        private Func<Joseon.Gameplay.Combat.Health, bool> canHit;
        private float blastVisibleUntil;
        private float detonatedAt;
        public bool IsActiveEffect => activeEffect;
        public int DamagePulses { get; private set; }

        public void Launch(GameObject source, Vector2 start, Vector2 target, float effectRadius, float effectDamage,
            float activeSeconds, float tickSeconds, float delaySeconds, bool isExplosion, Color color,
            string sourceId, Action<TimedWeaponArea> releaseAction,
            Func<Joseon.Gameplay.Combat.Health, bool> hitFilter = null)
        {
            owner = source;
            origin = start;
            destination = target;
            radius = Mathf.Max(0.05f, effectRadius);
            damage = Mathf.Max(0f, effectDamage);
            duration = Mathf.Max(0.05f, activeSeconds);
            interval = Mathf.Max(0.05f, tickSeconds);
            delay = Mathf.Max(0f, delaySeconds);
            nextTick = delay;
            elapsed = 0f;
            detonated = false;
            explosive = isExplosion;
            telemetryId = sourceId;
            release = releaseAction;
            canHit = hitFilter;
            activeEffect = true;
            DamagePulses = 0;
            transform.position = explosive ? origin : destination;
            visual = GetComponent<WeaponEffectVisual>(); if (visual == null) visual = gameObject.AddComponent<WeaponEffectVisual>();
            visual.Configure(radius, explosive, !explosive && sourceId == "weapon.fire.evolved");
            if (explosive) visual.SetLandingPoint(destination);
            visual.Advance(0f, delay, duration, false);
            blastVisibleUntil = delay + duration;
        }

        private void Update() => Advance(Time.deltaTime);

        // Scaled elapsed time: pause, revival and selection stop travel, fuse, duration and damage together.
        public void Advance(float deltaSeconds)
        {
            if (!activeEffect || deltaSeconds <= 0f) return;
            if (owner == null || !owner.activeInHierarchy) { Cancel(); return; }
            elapsed += deltaSeconds;
            if (!explosive && elapsed >= delay + duration) { Cancel(); return; }
            if (explosive && elapsed < delay)
            {
                transform.position = Vector2.Lerp(origin, destination, elapsed / Mathf.Max(0.001f, delay));
                visual.Advance(elapsed, delay, duration, false);
                return;
            }
            transform.position = destination;
            if (elapsed >= nextTick && (!explosive || !detonated))
            {
                areaDamage.Pulse(owner, destination, radius, damage, telemetryId, canHit);
                DamagePulses++;
                nextTick = elapsed + interval;
                if (explosive)
                {
                    CombatSoundBus.Emit(CombatSoundCue.Explosion, destination);
                    detonated = true;
                    detonatedAt = elapsed;
                    // A skipped frame must still show the blast for a readable minimum duration.
                    blastVisibleUntil = Mathf.Max(delay + duration, elapsed + .35f);
                }
            }
            visual.Advance(explosive && detonated ? elapsed - detonatedAt + delay : elapsed, delay,
                explosive ? Mathf.Max(.35f, blastVisibleUntil - detonatedAt) : duration, detonated);
            if (elapsed >= (explosive ? blastVisibleUntil : delay + duration)) Cancel();
        }

        public void Cancel()
        {
            if (!activeEffect) return;
            activeEffect = false;
            canHit = null;
            if (visual != null) visual.Hide();
            release?.Invoke(this);
        }
    }
}
