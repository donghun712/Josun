using System.Collections.Generic;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Prototype;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    [DisallowMultipleComponent, RequireComponent(typeof(Health))]
    public sealed class RegeneratingShieldWeapon : MonoBehaviour, IWeaponRuntime
    {
        private Health health;
        private float cooldown = 12f, remaining, flash;
        private GameObject visual;
        private LineRenderer ring;
        private SpriteRenderer badge;
        private Sprite badgeSprite;
        private SpriteRenderer motif;
        private readonly Collider2D[] nearby = new Collider2D[256];
        private readonly HashSet<EnemyActor> pushed = new HashSet<EnemyActor>();
        public const float BreakPushRadius = 1.25f;
        public const float BreakPushDistance = .25f;
        public const float MotifOpacity = .10f;
        public int Level { get; private set; } = 1;
        public bool IsDokkaebi { get; private set; }
        public int LastBreakKnockbackCount { get; private set; }
        public float CurrentMotifOpacity => motif == null || !motif.enabled || !motif.gameObject.activeInHierarchy ? 0f : motif.color.a;
        public string TelemetryId { get; set; } = "weapon.shield";
        public bool IsReady { get; private set; }
        public float Cooldown => cooldown;
        public float RemainingSeconds => remaining;
        public int BlockCount { get; private set; }
        public int RegenerationCount { get; private set; }
        public void Initialize(float interval)
        {
            health = GetComponent<Health>(); cooldown = Mathf.Max(.1f, interval);
            remaining = flash = 0f; IsReady = true; BlockCount = RegenerationCount = 0;
            Level = 1; IsDokkaebi = false; LastBreakKnockbackCount = 0;
            EnsureVisual(); Render();
        }
        // Strengthening and evolution never refill a charge or reset its recharge timer.
        public void SetLevel(int level) { Level = Mathf.Clamp(level, 1, 5); EnsureVisual(); Render(); }
        public void SetEvolved(bool evolved) { IsDokkaebi = evolved; EnsureVisual(); Render(); }
        public bool TryBlock()
        {
            if (!isActiveAndEnabled || !IsReady || health == null || !health.IsAlive) return false;
            IsReady = false; remaining = cooldown; flash = .22f; BlockCount++;
            CombatSoundBus.Emit(CombatSoundCue.ShieldBreak, transform.position);
            LastBreakKnockbackCount = 0;
            if (IsDokkaebi) PushNearbyEnemies();
            Render(); return true;
        }
        private void PushNearbyEnemies()
        {
            pushed.Clear();
            var count = Physics2D.OverlapCircle(transform.position, BreakPushRadius, ContactFilter2D.noFilter, nearby);
            for (var i = 0; i < count; i++)
            {
                var enemy = nearby[i].GetComponentInParent<EnemyActor>();
                var targetHealth = enemy == null ? null : enemy.GetComponent<Health>();
                if (targetHealth == null || targetHealth.Team != CombatTeam.Enemy ||
                    !targetHealth.IsAlive || !pushed.Add(enemy)) continue;
                enemy.ApplyKnockback((Vector2)enemy.transform.position - (Vector2)transform.position, BreakPushDistance);
                LastBreakKnockbackCount++;
            }
        }
        private void Update() => Advance(Time.deltaTime);
        public void Advance(float seconds)
        {
            if (!isActiveAndEnabled || seconds <= 0f || health == null || !health.IsAlive) { Render(); return; }
            flash = Mathf.Max(0f, flash - seconds);
            // A held shield has no accumulating timer or extra stored charges.
            if (!IsReady)
            {
                remaining = Mathf.Max(0f, remaining - seconds);
                if (remaining <= 0f) { IsReady = true; RegenerationCount++; CombatSoundBus.Emit(CombatSoundCue.ShieldReady, transform.position); }
            }
            Render();
        }
        public void MultiplyDamage(float multiplier) { }
        public void MultiplyRange(float multiplier) { }
        public void MultiplyCooldown(float multiplier)
        {
            var previous = cooldown; cooldown = Mathf.Max(.1f, cooldown * multiplier);
            if (!IsReady) remaining *= cooldown / previous;
        }
        private void EnsureVisual()
        {
            if (visual != null) return;
            visual = new GameObject("Single regenerating shield"); visual.transform.SetParent(transform, false);
            var group = visual.AddComponent<UnityEngine.Rendering.SortingGroup>(); group.sortAtRoot = true; group.sortingOrder = 30007;
            ring = visual.AddComponent<LineRenderer>(); ring.sharedMaterial = WeaponEffectVisual.LineMaterial;
            ring.useWorldSpace = false; ring.loop = true; ring.positionCount = 40; ring.widthMultiplier = .035f;
            for (var i = 0; i < 40; i++) { var angle = i * Mathf.PI * 2 / 40; ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * .63f, Mathf.Sin(angle) * .63f, 0)); }
            var icon = PrototypeItemIcons.Get("weapon.shield");
            badgeSprite = Sprite.Create(icon, new Rect(0, 0, icon.width, icon.height), Vector2.one * .5f, icon.width / .25f);
            badge = new GameObject("Shield charge badge").AddComponent<SpriteRenderer>(); badge.transform.SetParent(visual.transform, false);
            badge.sprite = badgeSprite; badge.sortingOrder = 1; badge.transform.localPosition = new Vector3(.42f, -.15f, 0);
            motif = new GameObject("Faint dokkaebi shield motif").AddComponent<SpriteRenderer>();
            motif.transform.SetParent(visual.transform, false); motif.sortingOrder = 0;
            motif.sprite = Resources.Load<Sprite>("PrototypeArt/Weapon_DokkaebiShield_v1");
            if (motif.sprite != null) motif.transform.localScale = Vector3.one * (1.26f / motif.sprite.bounds.size.x);
        }
        private void Render()
        {
            if (visual == null) return;
            Joseon.Gameplay.Player.PlayerCosmeticsController.BindWeapon(visual, gameObject, TelemetryId);
            visual.SetActive(isActiveAndEnabled && health != null && health.IsAlive && (IsReady || flash > 0f));
            visual.transform.localScale = Vector3.one;
            var scale = visual.transform.lossyScale;
            visual.transform.localScale = new Vector3(1f / Mathf.Max(.001f, Mathf.Abs(scale.x)), 1f / Mathf.Max(.001f, Mathf.Abs(scale.y)), 1);
            var color = IsDokkaebi ? new Color(.6f, .81f, .86f, flash > 0f ? .18f * flash / .22f : .08f)
                : flash > 0f ? new Color(1f, .9f, .45f, flash / .22f) : new Color(.35f, .85f, 1f, .35f);
            ring.startColor = ring.endColor = color; badge.color = Color.white;
            badge.enabled = !IsDokkaebi;
            motif.enabled = IsDokkaebi && motif.sprite != null;
            motif.color = new Color(1, 1, 1, flash > 0f ? .14f * flash / .22f : MotifOpacity);
        }
        private void OnDisable() { if (visual != null) visual.SetActive(false); }
        private void OnDestroy()
        {
            if (Application.isPlaying) { if (visual != null) Destroy(visual); if (badgeSprite != null) Destroy(badgeSprite); }
            else { if (visual != null) DestroyImmediate(visual); if (badgeSprite != null) DestroyImmediate(badgeSprite); }
        }
    }
}
