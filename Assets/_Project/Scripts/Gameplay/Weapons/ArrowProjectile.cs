using System;
using Joseon.Gameplay.Combat;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    public sealed class ArrowProjectile : MonoBehaviour
    {
        private readonly RaycastHit2D[] hits = new RaycastHit2D[256];
        private Vector2 direction;
        private float damage;
        private float speed;
        private float hitRadius;
        private float expiresAt;
        private Action<ArrowProjectile> release;
        private bool activeShot;
        private string telemetryId;
        private Joseon.Gameplay.Stage.StageTraversalMap traversal;
        private bool piercing;
        private float remainingDistance;
        private FireTrailField fireTrail;
        private int trailGeneration;
        private readonly System.Collections.Generic.HashSet<Health> piercedTargets = new System.Collections.Generic.HashSet<Health>();
        public bool IsActiveShot => activeShot;
        public float RemainingDistance => remainingDistance;
        public bool IsPiercing => piercing;
        public void ConfigurePiercing(float maximumDistance)
        { piercing = true; remainingDistance = Mathf.Max(.1f, maximumDistance); }
        public void ConfigureFireTrail(float maximumDistance, FireTrailField trail)
        { ConfigurePiercing(maximumDistance); fireTrail = trail; trailGeneration = trail.Generation; }

        public void Launch(
            Vector2 origin,
            Vector2 shotDirection,
            float shotDamage,
            float shotSpeed,
            float shotLifetime,
            float radius,
            string sourceTelemetryId,
            Action<ArrowProjectile> releaseAction)
        {
            transform.position = origin;
            direction = shotDirection.sqrMagnitude < 0.001f ? Vector2.right : shotDirection.normalized;
            damage = Mathf.Max(0f, shotDamage);
            speed = Mathf.Max(0f, shotSpeed);
            hitRadius = Mathf.Max(0.05f, radius);
            expiresAt = Time.time + Mathf.Max(0.1f, shotLifetime);
            release = releaseAction;
            activeShot = true;
            piercing = false; remainingDistance = float.PositiveInfinity; fireTrail = null; piercedTargets.Clear();
            telemetryId = string.IsNullOrWhiteSpace(sourceTelemetryId) ? "weapon.bow" : sourceTelemetryId;
            traversal = Joseon.Gameplay.Stage.StageWorld.Current?.Traversal;
            transform.right = direction;
            Joseon.Gameplay.Prototype.RangedProjectileArt.ApplyArrow(GetComponent<SpriteRenderer>(), false, hitRadius);
        }

        private void Update() => Advance(Time.deltaTime);
        public void Advance(float seconds)
        {
            if (!activeShot || seconds <= 0f) return;
            if (Time.time >= expiresAt)
            {
                ReturnToPool();
                return;
            }

            var travel = Mathf.Min(speed * seconds, remainingDistance);
            var fraction = traversal == null ? 1f : traversal.ProjectileTravelFraction(transform.position, direction * travel, hitRadius);
            travel *= fraction;
            var count = Physics2D.CircleCast(transform.position, hitRadius, direction, ContactFilter2D.noFilter, hits, travel);
            transform.position += (Vector3)(direction * travel);
            remainingDistance -= travel;
            if (fireTrail != null && fireTrail.IsActiveEffect && fireTrail.Generation == trailGeneration) fireTrail.ExtendTo(transform.position);
            for (var i = 0; i < count; i++)
            {
                var target = hits[i].collider.GetComponentInParent<Health>();
                if (target == null || target.Team != CombatTeam.Enemy || !target.IsAlive) continue;
                if (piercing && !piercedTargets.Add(target)) continue;
                var contact = DamageContact.FromCast(hits[i], direction, ImpactKind.Arrow);
                if (target.TakeDamage(new DamageRequest(gameObject, CombatTeam.Player, damage, telemetryId, contact)).Applied)
                {
                    if (!piercing) { ReturnToPool(); return; }
                }
            }
            if (fraction < 1f || remainingDistance <= .001f) ReturnToPool();
        }

        private void ReturnToPool()
        {
            if (!activeShot) return;
            activeShot = false;
            if (fireTrail != null && fireTrail.IsActiveEffect && fireTrail.Generation == trailGeneration) fireTrail.Finish();
            fireTrail = null; piercedTargets.Clear();
            release?.Invoke(this);
        }

        public void Cancel() => ReturnToPool();
    }
}
