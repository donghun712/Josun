using Joseon.Gameplay.Player;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Pooling;
using Joseon.Gameplay.Prototype;
using UnityEngine;
using System.Collections.Generic;

namespace Joseon.Gameplay.Weapons
{
    [RequireComponent(typeof(PlayerFacing))]
    public sealed class BowProjectileWeapon : MonoBehaviour, IWeaponRuntime
    {
        private PlayerFacing facing;
        private ReusablePool<ArrowProjectile> projectilePool;
        private float damage;
        private float cooldown;
        private float range;
        private float projectileSpeed;
        private float projectileLifetime;
        private float nextAttackTime;
        private float attackAt;
        private bool windingUp;
        private PrototypeAttackTelegraph telegraph;
        private GameObject projectileRoot;
        private readonly HashSet<ArrowProjectile> activeShots = new HashSet<ArrowProjectile>();
        private readonly LinkedList<FireTrailField> activeTrails = new LinkedList<FireTrailField>();
        private readonly Queue<FireTrailField> idleTrails = new Queue<FireTrailField>();
        private GameObject trailRoot;
        private bool leavesFireTrail;
        private bool piercesToMaximumRange;
        private float trailRange, trailDamage, trailDuration, trailInterval;
        public const int MaximumActiveTrails = 64;
        public int ActiveFireTrails => activeTrails.Count;
        public float FireTrailRange => trailRange;
        public float FireTrailDuration => trailDuration;
        public bool PiercesToMaximumRange => piercesToMaximumRange;
        public void ConfigureFireTrail(WeaponData data)
        {
            leavesFireTrail = data.LeavesFireTrail; piercesToMaximumRange = data.PiercesToMaximumRange;
            trailRange = data.Range; trailDamage = data.FireTrailDamage;
            trailDuration = data.EffectDuration; trailInterval = data.TickInterval;
            // The old cycle included a 0.12-second windup in addition to cooldown.
            // Double both parts for Jujakung so actual firing rate, including passives, is halved.
            windupSeconds = leavesFireTrail ? .24f : .12f;
        }
        public const float FanStepDegrees = 10f;

        [SerializeField, Min(0.01f)] private float windupSeconds = 0.12f;

        public int ProjectilesCreated => projectilePool == null ? 0 : projectilePool.TotalCreated;
        public int ActiveProjectiles => activeShots.Count;
        public int ProjectileCount { get; private set; } = 1;
        public float Damage => damage;
        public float Cooldown => cooldown;
        public float AttackInterval => cooldown + windupSeconds;
        public bool IsTelegraphVisible => telegraph != null && telegraph.IsVisible;
        public string TelemetryId { get; set; } = "weapon.bow";

        private void Awake()
        {
            facing = GetComponent<PlayerFacing>();
            projectilePool = new ReusablePool<ArrowProjectile>(CreateProjectile, ActivateProjectile, DeactivateProjectile);
            EnsureTelegraph();
        }

        public void Initialize(
            float initialDamage,
            float initialCooldown,
            float hitRadius,
            float speed,
            float lifetime)
        {
            if (facing == null) facing = GetComponent<PlayerFacing>();
            EnsureTelegraph();
            if (projectilePool == null)
            {
                projectilePool = new ReusablePool<ArrowProjectile>(CreateProjectile, ActivateProjectile, DeactivateProjectile);
            }
            damage = Mathf.Max(0f, initialDamage);
            cooldown = Mathf.Max(0.05f, initialCooldown);
            range = Mathf.Max(0.05f, hitRadius);
            projectileSpeed = Mathf.Max(0.1f, speed);
            projectileLifetime = Mathf.Max(0.1f, lifetime);
            nextAttackTime = Time.time;
            CancelAllShots();
            ProjectileCount = 1;
            windingUp = false;
            telegraph.Hide();
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;
            if (windingUp)
            {
                if (Time.time < attackAt)
                {
                    telegraph.Show(facing.Direction, Mathf.Clamp(projectileSpeed * windupSeconds * 1.8f, 1.5f, 3.5f), Mathf.Max(.06f, range * .65f));
                    return;
                }
                windingUp = false;
                telegraph.Hide();
                Fire();
                return;
            }

            if (Time.time < nextAttackTime) return;
            windingUp = true;
            attackAt = Time.time + windupSeconds;
            WeaponAttackFeedback.Prepare(gameObject, WeaponBehaviourType.BowProjectile, facing.Direction, windupSeconds);
            var previewLength = Mathf.Clamp(projectileSpeed * windupSeconds * 1.8f, 1.5f, 3.5f);
            telegraph.Show(facing.Direction, previewLength, Mathf.Max(0.06f, range * 0.65f));
        }

        public ArrowProjectile Fire()
        {
            windingUp = false;
            telegraph.Hide();
            nextAttackTime = Time.time + cooldown;
            var direction = facing.Direction.sqrMagnitude < .001f ? Vector2.right : facing.Direction.normalized;
            ArrowProjectile first = null;
            for (var i = 0; i < ProjectileCount; i++)
            {
                var degrees = (i - (ProjectileCount - 1) * .5f) * FanStepDegrees;
                var shot = CreateShot(Quaternion.Euler(0f, 0f, degrees) * direction);
                if (first == null) first = shot;
            }
            // One body animation per volley, not one repeated animation for every arrow.
            WeaponAttackFeedback.Report(gameObject, WeaponBehaviourType.BowProjectile, direction);
            return first;
        }

        public void SetProjectileCount(int count) => ProjectileCount = Mathf.Clamp(count, 1, 12);

        private ArrowProjectile CreateShot(Vector2 direction)
        {
            var projectile = projectilePool.Get();
            activeShots.Add(projectile);
            projectile.Launch(
                transform.position,
                direction,
                damage,
                projectileSpeed,
                projectileLifetime,
                range,
                TelemetryId,
                ReleaseProjectile);
            if (piercesToMaximumRange) projectile.ConfigurePiercing(trailRange);
            if (leavesFireTrail)
            {
                if (activeTrails.Count >= MaximumActiveTrails) activeTrails.First.Value.Cancel();
                if (idleTrails.Count == 0)
                {
                    if (trailRoot == null) trailRoot = new GameObject("Temporary Jujakung Fire Trails");
                    var actor = new GameObject("Fire Trail (Pooled)"); actor.transform.SetParent(trailRoot.transform, false);
                    idleTrails.Enqueue(actor.AddComponent<FireTrailField>());
                }
                var trail = idleTrails.Dequeue(); trail.gameObject.SetActive(true); activeTrails.AddLast(trail);
                trail.Launch(gameObject, transform.position, trailDamage, Mathf.Max(.18f, range), trailDuration, trailInterval, TelemetryId, ReleaseTrail);
                PlayerCosmeticsController.BindWeapon(trail.gameObject, gameObject, TelemetryId);
                projectile.ConfigureFireTrail(trailRange, trail);
                var renderer = projectile.GetComponent<SpriteRenderer>(); renderer.color = new Color(1f, .35f, .03f);
                var depth = projectile.GetComponent<SpriteDepthVisual>(); if (depth != null) depth.enabled = false;
                var group = projectile.GetComponent<UnityEngine.Rendering.SortingGroup>(); if (group != null) group.sortingOrder = 30004;
            }
            PlayerCosmeticsController.BindWeapon(projectile.gameObject, gameObject, TelemetryId);
            return projectile;
        }

        private void ReleaseTrail(FireTrailField trail) { activeTrails.Remove(trail); trail.gameObject.SetActive(false); idleTrails.Enqueue(trail); }

        public void MultiplyDamage(float multiplier) { damage = Mathf.Max(0f, damage * multiplier); trailDamage *= multiplier; }
        public void MultiplyCooldown(float multiplier) => cooldown = Mathf.Max(0.12f, cooldown * multiplier);
        public void MultiplyRange(float multiplier) { range = Mathf.Max(0.05f, range * multiplier); trailRange *= multiplier; }
        public void MultiplyDuration(float multiplier) => trailDuration *= multiplier;
        // Speed changes travel time, never the total range or the collision radius.
        public void MultiplyProjectileSpeed(float multiplier)
        { if (multiplier <= 0) return; projectileSpeed *= multiplier; projectileLifetime /= multiplier; }

        private ArrowProjectile CreateProjectile()
        {
            if (projectileRoot == null) projectileRoot = new GameObject("Temporary Bow Projectiles");
            var actor = new GameObject("Arrow (Pooled)");
            actor.transform.SetParent(projectileRoot.transform, false);
            RangedProjectileArt.ApplyArrow(actor.AddComponent<SpriteRenderer>(), false, .1f);
            return actor.AddComponent<ArrowProjectile>();
        }

        private static void ActivateProjectile(ArrowProjectile projectile) => projectile.gameObject.SetActive(true);
        private static void DeactivateProjectile(ArrowProjectile projectile) => projectile.gameObject.SetActive(false);
        private void ReleaseProjectile(ArrowProjectile projectile) { activeShots.Remove(projectile); projectilePool.Release(projectile); }

        public void CancelAllShots()
        {
            foreach (var projectile in new List<ArrowProjectile>(activeShots)) if (projectile != null) projectile.Cancel();
            activeShots.Clear();
        }

        private void OnDisable()
        {
            if (windingUp) WeaponAttackFeedback.CancelPreparation(gameObject, WeaponBehaviourType.BowProjectile);
            windingUp = false;
            CancelAllShots();
            while (activeTrails.Count > 0) activeTrails.First.Value.Cancel();
            if (telegraph != null) telegraph.Hide();
        }

        private void OnDestroy()
        {
            CancelAllShots();
            if (Application.isPlaying)
            {
                if (telegraph != null) Destroy(telegraph.gameObject);
                if (projectileRoot != null) Destroy(projectileRoot);
                if (trailRoot != null) Destroy(trailRoot);
            }
            else
            {
                if (telegraph != null) DestroyImmediate(telegraph.gameObject);
                if (projectileRoot != null) DestroyImmediate(projectileRoot);
                if (trailRoot != null) DestroyImmediate(trailRoot);
            }
        }

        private void EnsureTelegraph()
        {
            if (telegraph != null) return;
            telegraph = PrototypeAttackTelegraph.Create(
                transform,
                "Temporary Bow Telegraph",
                new Color(1f, 1f, 1f, .65f));
            telegraph.SetStyle(AttackTelegraphStyle.ArrowMarker);
        }
    }
}
