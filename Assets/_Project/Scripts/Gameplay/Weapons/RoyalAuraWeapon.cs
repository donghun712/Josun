using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Enemies;
using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    // A continuously following aura; no body animation, projectile or persistent ground patch.
    public sealed class RoyalAuraWeapon : MonoBehaviour, IWeaponRuntime
    {
        private readonly WeaponAreaDamage query = new WeaponAreaDamage();
        private readonly Collider2D[] nearby = new Collider2D[256];
        private readonly HashSet<EnemyActor> pushed = new HashSet<EnemyActor>();
        private Health ownerHealth;
        private GameObject visual;
        private LineRenderer boundary;
        private SpriteRenderer fill, roundel;
        private Sprite iconSprite;
        private static Texture2D cachedEmblemTexture;
        private static Rect cachedEmblemRect;
        private float remaining, pulse, pushRemaining, pushFlash;
        private bool evolved;
        public const float RepulsionInterval = 4f;
        public const float RepulsionDistance = .35f;
        public const float BaseMotifOpacity = .035f;
        public const float EvolvedMotifOpacity = .10f;
        public string TelemetryId { get; set; } = "weapon.gonryongpo";
        public float Damage { get; private set; }
        public float Range { get; private set; }
        public float Cooldown { get; private set; }
        public int DamagePulses { get; private set; }
        public int RepulsionPulses { get; private set; }
        public int LastRepelledEnemyCount { get; private set; }
        public float SecondsToRepulsion => evolved ? pushRemaining : 0;
        public SpriteRenderer Emblem => roundel;
        public GameObject VisualRoot => visual;

        public void Initialize(WeaponData data)
        {
            ownerHealth = GetComponent<Health>(); TelemetryId = data.Id.Value;
            Damage = data.Damage; Range = data.Range; Cooldown = data.Cooldown;
            evolved = TelemetryId == "weapon.gonryongpo.evolved";
            remaining = pulse = 0; DamagePulses = 0;
            pushRemaining = RepulsionInterval; pushFlash = 0; RepulsionPulses = LastRepelledEnemyCount = 0;
            EnsureVisual(); Render();
        }
        private void Update() { if (Time.timeScale > 0) Advance(Time.deltaTime); }
        public void Advance(float seconds)
        {
            if (seconds <= 0 || !isActiveAndEnabled || ownerHealth == null || !ownerHealth.IsAlive) { Render(); return; }
            pulse = Mathf.Max(0, pulse - seconds); remaining -= seconds;
            pushFlash = Mathf.Max(0, pushFlash - seconds);
            if (remaining <= 0)
            {
                query.Pulse(gameObject, transform.position, Range, Damage, TelemetryId);
                DamagePulses++; remaining = Cooldown; pulse = .18f;
                Joseon.Gameplay.Prototype.CombatSoundBus.Emit(Joseon.Gameplay.Prototype.CombatSoundCue.Aura, transform.position);
            }
            if (evolved)
            {
                pushRemaining -= seconds;
                if (pushRemaining <= .00001f)
                {
                    RepelNearby(); pushRemaining = RepulsionInterval; pushFlash = .3f;
                }
            }
            Render();
        }
        private void RepelNearby()
        {
            pushed.Clear(); LastRepelledEnemyCount = 0; RepulsionPulses++;
            var count = Physics2D.OverlapCircle(transform.position, Range, ContactFilter2D.noFilter, nearby);
            for (var i = 0; i < count; i++)
            {
                var enemy = nearby[i].GetComponentInParent<EnemyActor>();
                if (enemy == null || !enemy.isActiveAndEnabled || enemy.Health == null ||
                    enemy.Health.Team != CombatTeam.Enemy || !enemy.Health.IsAlive || !pushed.Add(enemy)) continue;
                enemy.ApplyKnockback((Vector2)enemy.transform.position - (Vector2)transform.position, RepulsionDistance);
                LastRepelledEnemyCount++;
            }
        }
        public void MultiplyDamage(float multiplier) => Damage = Mathf.Max(0, Damage * multiplier);
        public void MultiplyRange(float multiplier) => Range = Mathf.Max(.1f, Range * multiplier);
        public void MultiplyCooldown(float multiplier) => Cooldown = Mathf.Max(.2f, Cooldown * multiplier);
        private void EnsureVisual()
        {
            if (visual != null) return;
            visual = new GameObject("Royal Aura visual"); visual.transform.SetParent(transform, false);
            var group = visual.AddComponent<UnityEngine.Rendering.SortingGroup>(); group.sortAtRoot = true; group.sortingOrder = 30000;
            boundary = new GameObject("Royal Aura boundary").AddComponent<LineRenderer>(); boundary.transform.SetParent(visual.transform, false);
            boundary.sharedMaterial = WeaponEffectVisual.LineMaterial; boundary.useWorldSpace = true;
            boundary.loop = true; boundary.positionCount = 65; boundary.widthMultiplier = .025f;
            fill = new GameObject("Royal Aura field").AddComponent<SpriteRenderer>(); fill.transform.SetParent(visual.transform, false);
            fill.sprite = WeaponEffectVisual.DiscSprite; fill.sortingOrder = -1;
            // Both ranks show the reviewed dragon badge, never a ghost robe.
            var texture = Resources.Load<Texture2D>("PrototypeArt/ItemIcons_v2/KingsAura_v1");
            if (texture != null)
            {
                iconSprite = Sprite.Create(texture, EmblemTextureRect(texture), Vector2.one * .5f, texture.width);
                roundel = new GameObject("Royal Aura emblem").AddComponent<SpriteRenderer>(); roundel.transform.SetParent(visual.transform, false);
                roundel.sprite = iconSprite;
            }
            PlayerCosmeticsController.BindWeapon(visual, gameObject, TelemetryId);
        }
        // Trim only transparent canvas padding, retaining the original reviewed
        // artwork. No texture pixels or historical design are modified.
        public static Rect EmblemTextureRect(Texture2D texture)
        {
            if (cachedEmblemTexture == texture) return cachedEmblemRect;
            if (!texture.isReadable) return new Rect(0, 0, texture.width, texture.height);
            var pixels = texture.GetPixels32(); var minX = texture.width; var minY = texture.height; var maxX = -1; var maxY = -1;
            for (var y = 0; y < texture.height; y++) for (var x = 0; x < texture.width; x++)
                if (pixels[y * texture.width + x].a >= 32)
                { minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y); maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y); }
            cachedEmblemTexture = texture;
            cachedEmblemRect = maxX < minX ? new Rect(0, 0, texture.width, texture.height) : new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
            return cachedEmblemRect;
        }
        private void LateUpdate() => Render();
        private void Render()
        {
            if (visual == null) return;
            var active = isActiveAndEnabled && ownerHealth != null && ownerHealth.IsAlive;
            if (visual.activeSelf != active) visual.SetActive(active);
            if (!active) return;
            // World dimensions remain equal to the damage radius, including mounted actors.
            visual.transform.localScale = Vector3.one;
            var scale = visual.transform.lossyScale;
            visual.transform.localScale = new Vector3(1 / Mathf.Max(.001f, Mathf.Abs(scale.x)), 1 / Mathf.Max(.001f, Mathf.Abs(scale.y)), 1);
            var color = evolved ? new Color(1, .77f, .29f) : new Color(.82f, .27f, .20f);
            var intensity = PrototypeIntensity() * Joseon.Gameplay.Persistence.PrototypeAccessibilitySettings.FieldOpacity;
            var alpha = (.19f + .08f * pulse / .18f + .12f * pushFlash / .3f) * intensity;
            boundary.startColor = boundary.endColor = new Color(color.r, color.g, color.b, alpha);
            for (var i = 0; i < 65; i++)
            {
                var angle = i * Mathf.PI * 2 / 65;
                boundary.SetPosition(i, transform.position + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * Range);
            }
            fill.transform.localScale = Vector3.one * (Range * 2 / fill.sprite.bounds.size.x);
            fill.color = new Color(color.r, color.g, color.b, .035f * intensity);
            if (roundel != null)
            {
                var diameter = evolved ? Range * 2 : Mathf.Min(Range, 1.2f);
                roundel.transform.localScale = Vector3.one * (diameter / Mathf.Max(roundel.sprite.bounds.size.x, roundel.sprite.bounds.size.y));
                roundel.color = new Color(1, 1, 1, (evolved ? EvolvedMotifOpacity + .025f * pushFlash / .3f : BaseMotifOpacity) * intensity);
            }
            PlayerCosmeticsController.BindWeapon(visual, gameObject, TelemetryId);
        }
        private static float PrototypeIntensity() => Joseon.Gameplay.Persistence.PrototypeAccessibilitySettings.ReducedEffects ? .65f : 1;
        private void OnDisable() { if (visual != null) visual.SetActive(false); }
        private void OnDestroy()
        {
            if (Application.isPlaying) { if (visual != null) Destroy(visual); if (iconSprite != null) Destroy(iconSprite); }
            else { if (visual != null) DestroyImmediate(visual); if (iconSprite != null) DestroyImmediate(iconSprite); }
        }
    }
}
