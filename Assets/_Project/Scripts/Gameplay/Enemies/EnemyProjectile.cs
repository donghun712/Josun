using System;
using Joseon.Gameplay.Combat;
using UnityEngine;

namespace Joseon.Gameplay.Enemies
{
    public sealed class EnemyProjectile : MonoBehaviour
    {
        private readonly RaycastHit2D[] hits = new RaycastHit2D[32];
        private Vector2 direction;
        private float damage;
        private float speed;
        private float hitRadius;
        private float expiresAt;
        private Action<EnemyProjectile> release;
        private bool activeShot;
        public ImpactKind ShotKind { get; private set; }
        private Joseon.Gameplay.Stage.StageTraversalMap traversal;

        public bool IsActiveShot => activeShot;
#if JOSEON_RELEASE_DIAGNOSTICS
        internal Vector2 TrialVelocity => direction * speed;
        internal float TrialRadius => hitRadius;
        internal float TrialLife => Mathf.Max(0, expiresAt - Time.time);
#endif

        public void Launch(
            Vector2 origin,
            Vector2 shotDirection,
            float shotDamage,
            float shotSpeed,
            float shotLifetime,
            float radius,
            Action<EnemyProjectile> releaseAction, ImpactKind shotKind = ImpactKind.Arrow)
        {
            transform.position = origin;
            direction = shotDirection.sqrMagnitude < 0.001f ? Vector2.left : shotDirection.normalized;
            damage = Mathf.Max(0f, shotDamage);
            speed = Mathf.Max(0.1f, shotSpeed);
            hitRadius = Mathf.Max(0.05f, radius);
            expiresAt = Time.time + Mathf.Max(0.1f, shotLifetime);
            release = releaseAction;
            ShotKind = shotKind;
            activeShot = true;
            traversal = Joseon.Gameplay.Stage.StageWorld.Current?.Traversal;
            transform.right = direction;
            Joseon.Gameplay.Prototype.RangedProjectileArt.ApplyArrow(GetComponent<SpriteRenderer>(), true, hitRadius, .88f,
                Joseon.Gameplay.Prototype.PrototypeAttackTelegraph.HostileWarningOrder - 1);
        }

        private void Update() => Advance(Time.deltaTime);

        public void Advance(float delta)
        {
            if (!activeShot || delta <= 0f) return;
            if (Time.time >= expiresAt)
            {
                ReturnToPool();
                return;
            }

            var travel = speed * delta;
            var fraction = traversal == null ? 1f : traversal.ProjectileTravelFraction(transform.position, direction * travel, hitRadius);
            travel *= fraction;
            var count = Physics2D.CircleCast(transform.position, hitRadius, direction, ContactFilter2D.noFilter, hits, travel);
            var intercepted = Joseon.Gameplay.Weapons.OrbitCoinWeapon.TryIntercept(transform.position, direction, travel, hitRadius, out var interceptDistance);
            transform.position += (Vector3)(direction * travel);
            for (var i = 0; i < count; i++)
            {
                var target = hits[i].collider.GetComponent<Health>();
                if (target == null || target.Team != CombatTeam.Player || !target.IsAlive) continue;
                if (intercepted && interceptDistance <= hits[i].distance) { ReturnToPool(); return; }
                var contact = DamageContact.FromCast(hits[i], direction, ShotKind);
                var result = target.TakeDamage(new DamageRequest(gameObject, CombatTeam.Enemy, damage, "enemy.projectile", contact));
                // A shield consumes one projectile; rejected friendly/invalid/invulnerable hits do not.
                if (!result.Applied && !result.Blocked) continue;
                ReturnToPool();
                return;
            }
            if (intercepted) { ReturnToPool(); return; }
            if (fraction < 1f) ReturnToPool();
        }

        private void ReturnToPool()
        {
            if (!activeShot) return;
            activeShot = false;
            release?.Invoke(this);
        }

        public void Cancel()
        {
            ReturnToPool();
        }
    }
}
