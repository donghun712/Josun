using System.Collections.Generic;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Stage;
using UnityEngine;
using UnityEngine.Rendering;

namespace Joseon.Gameplay.Weapons
{
    public enum SaingeomStrikeKind { BladeWave, Lightning }

    // Pooled world-anchored attacks. Each enemy can take one bonus hit per activation.
    public sealed class SaingeomSpecialStrike : MonoBehaviour
    {
        public const float ReachMultiplier = 1.5f;
        public const float WaveSpeed = 12f;
        public const float WaveArcDegrees = 90f;
        public const int WavePointCount = 25;
        public const int LightningCount = 4;
        public const float LightningDelay = .12f;
        public const float LightningInterval = .18f;
        public const float LightningFallTime = .08f;
        public const float LightningAfterglow = .32f;
        public const float LightningLifetime = LightningDelay + (LightningCount - 1) * LightningInterval + LightningFallTime + LightningAfterglow;
        private readonly Collider2D[] areaHits = new Collider2D[256];
        private readonly HashSet<Health> damaged = new HashSet<Health>();
        private readonly Vector2[] strikePoints = new Vector2[LightningCount];
        private readonly LineRenderer[] bolts = new LineRenderer[LightningCount], cores = new LineRenderer[LightningCount], rings = new LineRenderer[LightningCount];
        private readonly LineRenderer[] branches = new LineRenderer[LightningCount], impacts = new LineRenderer[LightningCount];
        private readonly bool[] impacted = new bool[LightningCount];
        private readonly Vector2[] waveDirections = new Vector2[WavePointCount];
        private readonly float[] waveLimits = new float[WavePointCount];
        private LineRenderer wave, waveCore;
        private GameObject source;
        private Vector2 origin, forward, position;
        private float age, travel, radius, damage;
        private StageTraversalMap traversal;
        public bool IsActive { get; private set; }
        public SaingeomStrikeKind Kind { get; private set; }
        public float Reach { get; private set; }
        public float Travelled => travel;
        public Vector2 Position => position;
        public int DamagedTargetCount => damaged.Count;
        public Vector2 LightningPoint(int index) => strikePoints[index];
        public float HitRadius => radius;
        public int LightningImpacts { get; private set; }
        public static float LightningImpactTime(int index) => LightningDelay + index * LightningInterval + LightningFallTime;
        public bool IsLightningVisible(int index) => bolts[index] != null && bolts[index].enabled;
        public Vector2 WavePoint(int index) => origin + waveDirections[index] * Mathf.Min(Mathf.Max(.35f, travel), waveLimits[index]);

        public void Launch(GameObject owner, SaingeomStrikeKind kind, Vector2 start, Vector2 direction, float attackDamage, float meleeRange)
        {
            Cancel(); EnsureRenderers(kind);
            source = owner; Kind = kind; origin = position = start;
            forward = direction.sqrMagnitude < .001f ? Vector2.right : direction.normalized;
            damage = Mathf.Max(0, attackDamage); Reach = Mathf.Max(.1f, meleeRange) * ReachMultiplier;
            radius = kind == SaingeomStrikeKind.Lightning ? Mathf.Clamp(Reach * .15f, .3f, .8f) : .14f;
            traversal = StageWorld.Current?.Traversal;
            age = travel = 0; LightningImpacts = 0; System.Array.Clear(impacted, 0, impacted.Length); damaged.Clear(); IsActive = true;
            if (kind == SaingeomStrikeKind.Lightning)
            {
                var clearReach = Reach * (traversal?.TravelFraction(origin, forward * Reach, radius) ?? 1f);
                if (clearReach < .05f) { Cancel(); return; }
                for (var i = 0; i < LightningCount; i++) strikePoints[i] = origin + forward * clearReach * ((i + 1) / (float)LightningCount);
            }
            else
            {
                for (var i = 0; i < WavePointCount; i++)
                {
                    var degrees = Mathf.Lerp(-WaveArcDegrees * .5f, WaveArcDegrees * .5f, i / (float)(WavePointCount - 1));
                    waveDirections[i] = Quaternion.Euler(0, 0, degrees) * forward;
                    waveLimits[i] = Reach * (traversal?.TravelFraction(origin, waveDirections[i] * Reach, radius) ?? 1f);
                }
            }
            Render();
        }

        private void Update()
        {
            // deltaTime may still belong to the unpaused frame when a menu pauses now.
            if (Time.timeScale <= 0f) return;
            Advance(Time.deltaTime);
        }
        public void Advance(float seconds)
        {
            if (!IsActive || seconds <= 0) return;
            age += seconds;
            if (Kind == SaingeomStrikeKind.BladeWave)
            {
                var nextTravel = Mathf.Min(travel + WaveSpeed * seconds, Reach);
                SweepWave(travel, nextTravel);
                travel = nextTravel; position = origin + forward * travel;
                if (travel >= Reach - .001f) { Cancel(); return; }
            }
            else
            {
                for (var i = 0; i < LightningCount; i++)
                {
                    var impactAt = LightningImpactTime(i);
                    if (impacted[i] || age < impactAt) continue;
                    impacted[i] = true; LightningImpacts++;
                    var count = Physics2D.OverlapCircle(strikePoints[i], radius, ContactFilter2D.noFilter, areaHits);
                    for (var j = 0; j < count; j++) Damage(areaHits[j]);
                    // A slow frame still shows each landing in order instead of skipping the chain.
                    if (age > impactAt + LightningInterval * .5f) age = impactAt;
                }
                if (age >= LightningLifetime) { Cancel(); return; }
            }
            Render();
        }

        private void SweepWave(float previousRadius, float nextRadius)
        {
            // Sweep the whole expanding 90-degree arc, including the area between frames.
            // A narrow central CircleCast cannot match a wide visible wave.
            var count = Physics2D.OverlapCircle(origin, nextRadius + radius, ContactFilter2D.noFilter, areaHits);
            for (var i = 0; i < count; i++)
            {
                var collider = areaHits[i]; var health = collider.GetComponentInParent<Health>();
                if (health == null || health.Team != CombatTeam.Enemy || !health.IsAlive || damaged.Contains(health)) continue;
                var offset = (Vector2)health.transform.position - origin;
                if (offset.sqrMagnitude < .001f || Vector2.Angle(forward, offset) > WaveArcDegrees * .5f + .001f) continue;
                var point = origin + offset.normalized * Mathf.Clamp(offset.magnitude, previousRadius, nextRadius);
                if (((Vector2)collider.ClosestPoint(point) - point).sqrMagnitude <= radius * radius) Damage(collider);
            }
        }

        private void Damage(Collider2D collider)
        {
            var health = collider.GetComponentInParent<Health>();
            if (health == null || health.Team != CombatTeam.Enemy || !health.IsAlive || damaged.Contains(health)) return;
            var offset = (Vector2)health.transform.position - origin;
            var along = Vector2.Dot(offset, forward);
            if (along < 0 || along > Reach || (traversal != null && !traversal.HasClearLine(origin, health.transform.position))) return;
            if (Kind == SaingeomStrikeKind.BladeWave && (offset.magnitude > Reach || Vector2.Angle(forward, offset) > WaveArcDegrees * .5f + .001f)) return;
            if (health.TakeDamage(new DamageRequest(source, CombatTeam.Player, damage, "weapon.sword.evolved")).Applied) damaged.Add(health);
        }

        private LineRenderer Line(string label, int order)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>(); line.transform.SetParent(transform, false);
            line.useWorldSpace = true; line.sharedMaterial = WeaponEffectVisual.LineMaterial;
            line.sortingOrder = order; line.numCapVertices = 2; line.numCornerVertices = 2;
            line.enabled = false; return line;
        }

        private void EnsureRenderers(SaingeomStrikeKind kind)
        {
            if (GetComponent<SortingGroup>() == null)
            { var group = gameObject.AddComponent<SortingGroup>(); group.sortAtRoot = true; group.sortingOrder = 30007; }
            if (kind == SaingeomStrikeKind.BladeWave && wave == null)
            { wave = Line("Blue blade wave", 0); waveCore = Line("Icy blade core", 1); }
            if (kind == SaingeomStrikeKind.Lightning && bolts[0] == null)
                for (var i = 0; i < LightningCount; i++)
                {
                    bolts[i] = Line("Blue falling lightning", 1); cores[i] = Line("Lightning white-blue core", 2);
                    rings[i] = Line("Lightning ground boundary", 0); branches[i] = Line("Lightning fork", 1); impacts[i] = Line("Lightning landing flash", 3);
                }
        }

        private static void Style(LineRenderer line, Color color, float width, int count)
        { line.enabled = true; line.startColor = line.endColor = color; line.widthMultiplier = width; line.positionCount = count; }

        private void Render()
        {
            var intensity = Joseon.Gameplay.Persistence.PrototypeAccessibilitySettings.ReducedEffects ? .65f : 1f;
            if (Kind == SaingeomStrikeKind.BladeWave)
            {
                var alpha = Mathf.Lerp(.85f, .3f, travel / Reach) * intensity;
                Style(wave, new Color(.12f, .5f, 1f, alpha), .18f, WavePointCount);
                Style(waveCore, new Color(.65f, .92f, 1f, alpha), .055f, WavePointCount);
                for (var i = 0; i < WavePointCount; i++)
                {
                    var point = WavePoint(i);
                    wave.SetPosition(i, point); waveCore.SetPosition(i, point);
                }
                return;
            }
            for (var i = 0; i < LightningCount; i++)
            {
                var localAge = age - (LightningDelay + i * LightningInterval);
                var fade = Mathf.Clamp01(1 - Mathf.Max(0, localAge - LightningFallTime) / LightningAfterglow) * intensity;
                var falling = localAge >= 0 && localAge < LightningFallTime + LightningAfterglow;
                Style(rings[i], new Color(.15f, .65f, 1f, (localAge < 0 ? .12f : .38f * fade)), .025f, 33);
                for (var j = 0; j < 33; j++)
                {
                    var angle = j * Mathf.PI * 2 / 32;
                    rings[i].SetPosition(j, strikePoints[i] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                }
                bolts[i].enabled = cores[i].enabled = falling;
                branches[i].enabled = impacts[i].enabled = false;
                if (!falling) continue;
                Style(bolts[i], new Color(.12f, .55f, 1f, .9f * fade), .17f, 11);
                Style(cores[i], new Color(.82f, .97f, 1f, fade), .055f, 11);
                var fall = Mathf.SmoothStep(0, 1, Mathf.Clamp01(localAge / LightningFallTime));
                const float height = 3.2f;
                for (var j = 0; j < 11; j++)
                {
                    var t = j / 10f;
                    var zig = j == 0 || j == 10 ? 0 : ((j + i) % 2 == 0 ? .19f : -.19f) * fall;
                    var point = strikePoints[i] + Vector2.up * (1 - t * fall) * height + Vector2.right * zig;
                    bolts[i].SetPosition(j, point); cores[i].SetPosition(j, point);
                }
                if (!impacted[i]) continue;
                Style(branches[i], new Color(.3f, .8f, 1f, .7f * fade), .038f, 7);
                var fork = strikePoints[i] + Vector2.up * 1.6f;
                branches[i].SetPosition(0, fork + new Vector2(-.55f, -.8f)); branches[i].SetPosition(1, fork + new Vector2(-.2f, -.35f));
                branches[i].SetPosition(2, fork); branches[i].SetPosition(3, fork + new Vector2(.25f, -.25f));
                branches[i].SetPosition(4, fork + new Vector2(.45f, -.65f)); branches[i].SetPosition(5, fork + new Vector2(.25f, -.25f)); branches[i].SetPosition(6, fork);
                Style(impacts[i], new Color(.7f, .95f, 1f, .85f * fade), .045f, 17);
                for (var j = 0; j < 17; j++)
                {
                    var angle = j / 2 * Mathf.PI / 4;
                    var point = strikePoints[i];
                    if (j % 2 != 0) point += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * .55f) * (.12f + .3f * fade);
                    impacts[i].SetPosition(j, point);
                }
            }
        }

        public void Cancel()
        {
            IsActive = false;
            if (wave != null) wave.enabled = waveCore.enabled = false;
            for (var i = 0; i < LightningCount; i++) if (bolts[i] != null) bolts[i].enabled = cores[i].enabled = rings[i].enabled = branches[i].enabled = impacts[i].enabled = false;
        }
        private void OnDisable() => Cancel();
    }
}
