// Retired source backup. Outside Assets; not compiled or shipped.
using JoseonSurvivor.Gameplay.Data;
using JoseonSurvivor.Gameplay.Player;
using JoseonSurvivor.Gameplay.Pooling;
using JoseonSurvivor.Gameplay.Prototype;
using UnityEngine;

namespace JoseonSurvivor.Gameplay.Weapons
{
    [RequireComponent(typeof(PlayerFacing))]
    public sealed class HwachaWeapon : MonoBehaviour, IWeaponRuntime
    {
        public const int MaximumActiveProjectiles = 64;
        private ReusablePool<ArrowProjectile> pool;
        private GameObject projectileRoot;
        private PlayerFacing facing;
        private int count;
        private float spread;
        private float speed;
        private float lifetime;
        private float radius;
        private float remaining;
        private bool preparing;
        public float Damage { get; private set; }
        public float Cooldown { get; private set; }
        public int ProjectilesCreated => pool == null ? 0 : pool.TotalCreated;
        public int ActiveProjectiles => pool == null ? 0 : pool.ActiveCount;
        public string TelemetryId { get; set; } = "weapon.hwacha";

        public void Initialize(WeaponData data)
        {
            facing = GetComponent<PlayerFacing>();
            Damage = data.Damage;
            Cooldown = Mathf.Max(0.1f, data.Cooldown);
            count = Mathf.Clamp(data.ProjectileCount, 1, 12);
            spread = data.ArcDegrees;
            speed = data.ProjectileSpeed;
            lifetime = data.ProjectileLifetime;
            radius = data.SecondarySize;
            projectileRoot = new GameObject("Temporary Hwacha Projectiles");
            pool = new ReusablePool<ArrowProjectile>(CreateProjectile, item => item.gameObject.SetActive(true), item => item.gameObject.SetActive(false));
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f || pool == null) return;
            remaining -= Time.deltaTime;
            if (!preparing && remaining > 0f && remaining <= Mathf.Min(.15f, Cooldown * .3f))
            {
                preparing = true; WeaponAttackFeedback.Prepare(gameObject, WeaponBehaviourType.HwachaVolley, facing.Direction, remaining);
            }
            if (remaining > 0f) return;
            FireImmediate();
            remaining = Cooldown;
        }

        public int FireImmediate()
        {
            preparing = false;
            var available = Mathf.Min(count, MaximumActiveProjectiles - pool.ActiveCount);
            for (var i = 0; i < available; i++)
            {
                var angle = count == 1 ? 0f : -spread * 0.5f + spread * i / (count - 1);
                var direction = (Vector2)(Quaternion.Euler(0f, 0f, angle) * facing.Direction);
                pool.Get().Launch(transform.position, direction, Damage, speed, lifetime, radius, TelemetryId, item => pool.Release(item));
            }
            if (available > 0) WeaponAttackFeedback.Report(gameObject, WeaponBehaviourType.HwachaVolley, facing.Direction);
            return available;
        }

        private ArrowProjectile CreateProjectile()
        {
            var actor = new GameObject("Temporary Hwacha Arrow (Pooled)");
            actor.transform.SetParent(projectileRoot.transform, false);
            actor.AddComponent<SpriteRenderer>();
            actor.AddComponent<PrototypeVisual>().Initialize(new Color(0.95f, 0.8f, 0.3f), new Vector2(0.65f, 0.1f), 8);
            return actor.AddComponent<ArrowProjectile>();
        }

        public void MultiplyDamage(float multiplier) => Damage = Mathf.Max(0f, Damage * multiplier);
        public void MultiplyCooldown(float multiplier) => Cooldown = Mathf.Max(0.1f, Cooldown * multiplier);
        public void MultiplyRange(float multiplier) => radius = Mathf.Max(0.05f, radius * multiplier);
        private void OnDisable()
        {
            if (preparing) WeaponAttackFeedback.CancelPreparation(gameObject, WeaponBehaviourType.HwachaVolley);
            preparing = false; CancelAllShots();
        }
        public void CancelAllShots()
        {
            if (projectileRoot == null) return;
            foreach (var projectile in projectileRoot.GetComponentsInChildren<ArrowProjectile>()) projectile.Cancel();
        }
        private void OnDestroy()
        {
            if (projectileRoot == null) return;
            if (Application.isPlaying) Destroy(projectileRoot); else DestroyImmediate(projectileRoot);
        }
    }
}
