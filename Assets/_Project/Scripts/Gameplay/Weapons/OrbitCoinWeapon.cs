using System.Collections.Generic;
using Joseon.Gameplay.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace Joseon.Gameplay.Weapons
{
    // Legacy class/enum/content IDs preserve serialized references; visuals are exclusively spirit flames.
    public sealed class OrbitCoinWeapon : MonoBehaviour, IWeaponRuntime
    {
        private static readonly HashSet<OrbitCoinWeapon> shields = new HashSet<OrbitCoinWeapon>();
        private readonly WeaponAreaDamage areaDamage = new WeaponAreaDamage();
        private readonly List<Transform> wisps = new List<Transform>();
        private GameObject visualRoot;
        private Sprite sprite;
        private float angle, elapsed, nextPulse, duration, tickInterval, speed, hitRadius;
        private int rings;
        private bool cancelsEnemyProjectiles;
        public const int MaximumWispCount = 5;
        public float Damage { get; private set; }
        public float Cooldown { get; private set; }
        public float Range { get; private set; }
        public int WispCount => wisps.Count;
        public Transform VisualRoot => visualRoot == null ? null : visualRoot.transform;
        public int CoinCount => WispCount; // Legacy client compatibility.
        public bool IsActiveEffect { get; private set; }
        public bool CanCancelProjectiles => cancelsEnemyProjectiles;
        public string TelemetryId { get; set; } = "weapon.coins";

        public void Initialize(WeaponData data)
        {
            Damage = data.Damage; Cooldown = Mathf.Max(.1f, data.Cooldown);
            Range = Mathf.Max(.1f, data.Range); hitRadius = Mathf.Max(.05f, data.SecondarySize);
            speed = data.OrbitSpeed; rings = Mathf.Clamp(data.OrbitRings, 1, 2);
            duration = Mathf.Max(.05f, data.EffectDuration); tickInterval = Mathf.Max(.05f, data.TickInterval);
            cancelsEnemyProjectiles = data.CancelsEnemyProjectiles;
            sprite = Resources.Load<Sprite>("PrototypeArt/Weapon_SpiritFlame_v1");
            if (visualRoot == null)
            {
                // Independent world space avoids inherited player art scaling and depth sorting.
                visualRoot = new GameObject("Temporary Spirit Flames");
                visualRoot.AddComponent<SortingGroup>().sortingOrder = 30010;
            }
            SetWispCount(data.ProjectileCount);
            elapsed = 0f; nextPulse = 0f; SetVisible(isActiveAndEnabled);
            if (isActiveAndEnabled) shields.Add(this);
        }

        public void SetWispCount(int count)
        {
            count = Mathf.Clamp(count, 1, MaximumWispCount);
            while (wisps.Count > count)
            {
                var last = wisps[wisps.Count - 1]; wisps.RemoveAt(wisps.Count - 1);
                last.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(last.gameObject); else DestroyImmediate(last.gameObject);
            }
            while (wisps.Count < count)
            {
                var wisp = new GameObject("Temporary Spirit Flame " + (wisps.Count + 1));
                wisp.transform.SetParent(visualRoot.transform, false);
                var renderer = wisp.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite; renderer.sortingOrder = 1;
                var glow = new GameObject("Spirit Flame Glow"); glow.transform.SetParent(wisp.transform, false);
                var halo = glow.AddComponent<SpriteRenderer>(); halo.sprite = sprite;
                halo.color = new Color(.35f, 1f, .9f, .28f); halo.sortingOrder = 0;
                glow.transform.localScale = Vector3.one * 1.35f;
                wisps.Add(wisp.transform);
            }
            RefreshPositions();
        }

        private void Update() => Advance(Time.deltaTime);
        public void Advance(float delta)
        {
            if (delta <= 0f || visualRoot == null || !isActiveAndEnabled) return;
            angle = Mathf.Repeat(angle + speed * delta, Mathf.PI * 2f);
            var period = Mathf.Max(Cooldown, duration + .15f);
            var wrapped = elapsed + delta >= period;
            elapsed = Mathf.Repeat(elapsed + delta, period);
            if (wrapped) nextPulse = 0f;
            SetVisible(elapsed < duration);
            RefreshPositions();
            if (!IsActiveEffect || elapsed < nextPulse) return;
            if (nextPulse == 0f) ReportActivation();
            DamagePulse();
            // Avoid accumulated damage bursts after a stalled frame.
            nextPulse = elapsed + tickInterval;
        }

        public int PulseImmediate()
        {
            elapsed = 0f; nextPulse = tickInterval;
            SetVisible(isActiveAndEnabled); RefreshPositions(); ReportActivation();
            return IsActiveEffect ? DamagePulse() : 0;
        }
        private int DamagePulse()
        {
            var count = 0;
            foreach (var wisp in wisps)
                count += areaDamage.Pulse(gameObject, wisp.position, hitRadius, Damage, TelemetryId);
            return count;
        }
        private void ReportActivation()
        {
            var facing = GetComponent<Joseon.Gameplay.Player.PlayerFacing>();
            WeaponAttackFeedback.Report(gameObject, WeaponBehaviourType.OrbitCoins, facing != null ? facing.Direction : Vector2.right);
        }
        private void SetVisible(bool visible)
        {
            IsActiveEffect = visible;
            if (visualRoot != null && visualRoot.activeSelf != visible) visualRoot.SetActive(visible);
        }
        private void RefreshPositions()
        {
            if (visualRoot == null) return;
            Joseon.Gameplay.Player.PlayerCosmeticsController.BindWeapon(visualRoot, gameObject, TelemetryId);
            visualRoot.transform.position = transform.position;
            for (var i = 0; i < wisps.Count; i++)
            {
                var phase = angle + i * Mathf.PI * 2f / wisps.Count;
                var radius = Range * (rings == 2 && i % 2 == 1 ? 1.45f : 1f);
                wisps[i].localPosition = new Vector3(Mathf.Cos(phase), Mathf.Sin(phase), 0f) * radius;
                var height = hitRadius * 2.2f * (1f + .04f * Mathf.Sin(elapsed * 15f + i));
                wisps[i].localScale = Vector3.one * (height / (sprite == null ? 1f : sprite.bounds.size.y));
            }
        }

        // Swept circle intersection before player damage; actual flames, not the whole orbit.
        // Called only by EnemyProjectile, so friendly arrows are never consumed.
        public static bool TryIntercept(Vector2 origin, Vector2 direction, float travel, float projectileRadius, out float distance)
        {
            distance = float.PositiveInfinity;
            foreach (var shield in shields)
            {
                if (shield == null || !shield.isActiveAndEnabled || !shield.IsActiveEffect || !shield.CanCancelProjectiles) continue;
                shield.RefreshPositions();
                foreach (var wisp in shield.wisps)
                {
                    var offset = origin - (Vector2)wisp.position;
                    var radius = shield.hitRadius + projectileRadius;
                    var c = offset.sqrMagnitude - radius * radius;
                    var projection = Vector2.Dot(offset, direction);
                    var discriminant = projection * projection - c;
                    if (c > 0f && (projection > 0f || discriminant < 0f)) continue;
                    var entry = c <= 0f ? 0f : -projection - Mathf.Sqrt(discriminant);
                    if (entry >= 0f && entry <= travel) distance = Mathf.Min(distance, entry);
                }
            }
            return !float.IsPositiveInfinity(distance);
        }
        public void MultiplyDamage(float multiplier) => Damage = Mathf.Max(0f, Damage * multiplier);
        public float Duration => duration;
        public void MultiplyDuration(float multiplier) => duration = Mathf.Max(.05f, duration * multiplier);
        public void MultiplyCooldown(float multiplier) => Cooldown = Mathf.Max(.1f, Cooldown * multiplier);
        public void MultiplyRange(float multiplier)
        {
            Range = Mathf.Max(.1f, Range * multiplier); hitRadius = Mathf.Max(.05f, hitRadius * multiplier); RefreshPositions();
        }
        private void OnEnable() { shields.Add(this); if (visualRoot != null) SetVisible(elapsed < duration); }
        private void OnDisable() { shields.Remove(this); SetVisible(false); }
        private void OnDestroy()
        {
            shields.Remove(this);
            if (visualRoot != null) { if (Application.isPlaying) Destroy(visualRoot); else DestroyImmediate(visualRoot); }
        }
    }
}
