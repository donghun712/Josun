using System.Collections.Generic;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Pooling;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    public sealed class NavalWeapon : MonoBehaviour, IWeaponRuntime
    {
        private WeaponData data; private NavalShipVisual ship;
        private NavalWeapon[] budgetSources;
        private Health ownerHealth;
        private float damageFactor = 1f, rangeFactor = 1f, cooldownFactor = 1f, remainingCooldown;
        private ReusablePool<NavalProjectile> pool; private Transform shotRoot;
        private readonly HashSet<NavalProjectile> active = new HashSet<NavalProjectile>();
        private readonly Collider2D[] overlaps = new Collider2D[128];
        private readonly HashSet<Health> distinct = new HashSet<Health>();
        private readonly SpriteRenderer[] flames = new SpriteRenderer[12];
        private MeshRenderer flameCone;
        private Mesh flameMesh;
        private const int FlameMeshSteps = 12;
        private readonly Vector3[] flameVertices = new Vector3[1 + 3 * (FlameMeshSteps + 1)];
        private readonly Color[] flameColors = new Color[1 + 3 * (FlameMeshSteps + 1)];
        private readonly int[] flameTriangles = new int[FlameMeshSteps * 15];
        private float flameElapsed; private int flameTicks;
        public string TelemetryId { get; set; }
        public int Level { get; private set; } = 1;
        public const float InnateDpsBudget = .25f;
        public const float TurtleBatteryDamageMultiplier = .75f;
        public float BatteryDamageMultiplier => ship != null && ship.IsTurtle &&
            (data.Behaviour == WeaponBehaviourType.NavalCannon || data.Behaviour == WeaponBehaviourType.NavalArchers)
            ? TurtleBatteryDamageMultiplier : 1f;
        public int ArrowCount => Level + 2;
        public int BatteryCount => ship != null && ship.IsTurtle ? 4 : Level >= 2 ? 2 : 1;
        public int LastSalvoProjectiles { get; private set; }
        public int LastSalvoBatteries { get; private set; }
        public float UnscaledDps => data == null ? 0 : data.Damage *
            (data.Behaviour == WeaponBehaviourType.NavalArchers ? ArrowCount * BatteryCount :
             (1f + (Level - 1) * .1f) * (data.Behaviour == WeaponBehaviourType.NavalCannon ? BatteryCount : 1)) * BatteryDamageMultiplier / data.Cooldown;
        public float Damage
        {
            get
            {
                if (data.Behaviour != WeaponBehaviourType.NavalMouthFlame)
                    return data.Damage * damageFactor * (data.Behaviour == WeaponBehaviourType.NavalArchers ? 1f : 1f + (Level - 1) * .1f) * BatteryDamageMultiplier;
                // Main-weapon rank budget first; apply innate common stat layers only once.
                var mainDps = 0f;
                foreach (var weapon in budgetSources)
                    if (weapon != this && weapon.data != null && weapon.data.Behaviour != WeaponBehaviourType.NavalMouthFlame && weapon.enabled)
                        mainDps += weapon.UnscaledDps;
                return mainDps * InnateDpsBudget * data.Cooldown / 4f * damageFactor;
            }
        }
        public float Range => data.Range * rangeFactor * (data.Behaviour == WeaponBehaviourType.NavalScatter ? 1f + (Level - 1) * .1f : 1f);
        public float Cooldown => Mathf.Max(.1f, data.Cooldown * cooldownFactor);
        public bool IsFlaming { get; private set; }
        public int FlameTicks => flameTicks;
        public int ActiveProjectiles => active.Count;
        public const int MaximumActiveProjectiles = 80;
        public const float FlameOpacity = .55f;
        public const float FlameConeOpacity = .47f;
        public const float FlameTongueOpacity = .075f;
        public void Initialize(WeaponData definition)
        {
            data = definition; ship = GetComponent<NavalShipVisual>(); TelemetryId = data.Id.Value;
            ownerHealth = GetComponent<Health>(); budgetSources = GetComponents<NavalWeapon>();
            pool = new ReusablePool<NavalProjectile>(CreateShot, shot => shot.gameObject.SetActive(true), shot => shot.gameObject.SetActive(false));
            if (data.Behaviour == WeaponBehaviourType.NavalMouthFlame)
                for (var i = 0; i < flames.Length; i++)
                {
                    var g = new GameObject("Mouth flame " + i); g.transform.SetParent(transform, false);
                    var r = g.AddComponent<SpriteRenderer>(); r.sprite = WeaponEffectVisual.FlameSprite; r.sortingOrder = 30001; r.enabled = false; flames[i] = r;
                    PlayerCosmeticsController.BindWeapon(g, gameObject, TelemetryId);
                }
        }
        public void SetLevel(int level) => Level = Mathf.Clamp(level, 1, data.MaxLevel);
        public void MultiplyDamage(float multiplier) => damageFactor *= multiplier;
        public void MultiplyRange(float multiplier) => rangeFactor *= multiplier;
        public void MultiplyCooldown(float multiplier) => cooldownFactor *= multiplier;
        private void Update() { if (Time.timeScale > 0f) Advance(Time.deltaTime); }
        public void Advance(float seconds)
        {
            if (data == null || ship == null || seconds <= 0 || ownerHealth == null || !ownerHealth.IsAlive) return;
            remainingCooldown -= seconds;
            if (data.Behaviour == WeaponBehaviourType.NavalMouthFlame)
            {
                if (IsFlaming)
                {
                    flameElapsed += seconds;
                    while (flameTicks < 4 && flameElapsed >= flameTicks * .2f)
                    { HitFlameTick(); flameTicks++; }
                    DrawFlame();
                    if (flameElapsed >= .8f) { IsFlaming = false; HideFlame(); }
                }
                // Innate breath is a periodic bow attack, not a proximity-triggered
                // defense. Damage still checks the cone, range and island occlusion.
                else if (ship.IsTurtle && remainingCooldown <= 0)
                {
                    IsFlaming = true; flameElapsed = 0; flameTicks = 0; remainingCooldown = Cooldown;
                    CombatSoundBus.Emit(CombatSoundCue.Fire, ship.Mouth);
                    HitFlameTick(); flameTicks = 1; DrawFlame();
                }
                return;
            }
            if (remainingCooldown > 0) return;
            var fired = false;
            if (data.Behaviour == WeaponBehaviourType.NavalCannon)
                fired = FireBatteries(false);
            else if (data.Behaviour == WeaponBehaviourType.NavalArchers)
                fired = FireBatteries(true);
            else
            {
                var target = FindTarget(ship.Deck, Vector2.right, 360, Range);
                if (target != null)
                {
                    var direction = ((Vector2)target.transform.position - ship.Deck).normalized;
                    const int count = 7; const float step = 10f;
                    for (var i = 0; i < count; i++) Shot(ship.Deck,
                        Quaternion.Euler(0, 0, (i - (count - 1) * .5f) * step) * direction,
                        Damage / count, 1, ship.IsTurtle ? .25f : 0, false);
                    fired = true;
                }
            }
            if (fired) remainingCooldown = Cooldown;
        }
        private readonly Health[] batteryTargets = new Health[4];
        private bool FireBatteries(bool arrows)
        {
            var banks = BatteryCount; var count = arrows ? ArrowCount : 1;
            // A capped pool must not drop only the later banks of a four-way salvo.
            if (active.Count + banks * count > MaximumActiveProjectiles) return false;
            var found = false;
            for (var bank = 0; bank < banks; bank++)
            {
                batteryTargets[bank] = FindTarget(ship.BatterySocket(bank), ship.BatteryDirection(bank), 90, Range);
                found |= batteryTargets[bank] != null;
            }
            if (!found) return false;
            LastSalvoProjectiles = 0; LastSalvoBatteries = banks;
            if (arrows) CombatSoundBus.Emit(CombatSoundCue.Volley, ship.Deck);
            for (var bank = 0; bank < banks; bank++)
            {
                var origin = ship.BatterySocket(bank); var aim = ship.BatteryDirection(bank);
                if (batteryTargets[bank] != null)
                {
                    var delta = (Vector2)batteryTargets[bank].transform.position - origin;
                    if (delta.sqrMagnitude > .001f) aim = delta.normalized;
                }
                if (!arrows) NavalCombatEffects.Muzzle(origin, aim, false, gameObject, TelemetryId);
                var step = arrows ? (ship.IsTurtle ? 12f : 9f) : 0;
                for (var i = 0; i < count; i++)
                {
                    Shot(origin, Quaternion.Euler(0, 0, (i - (count - 1) * .5f) * step) * aim, Damage, arrows ? 1 : Level, 0, arrows);
                    LastSalvoProjectiles++;
                }
            }
            return true;
        }
        private Health FindTarget(Vector2 origin, Vector2 direction, float arc, float range)
        {
            var count = Physics2D.OverlapCircleNonAlloc(origin, range, overlaps); Health closest = null; var distance = float.MaxValue;
            distinct.Clear();
            for (var i = 0; i < count; i++)
            {
                var h = overlaps[i].GetComponentInParent<Health>();
                if (h == null || !h.IsAlive || h.Team != CombatTeam.Enemy || !distinct.Add(h)) continue;
                var delta = (Vector2)h.transform.position - origin;
                if (delta.magnitude > range || !InsideCone(delta, direction, arc) || !HasLine(origin, h.transform.position)) continue;
                if (delta.sqrMagnitude < distance) { closest = h; distance = delta.sqrMagnitude; }
            }
            return closest;
        }
        public static bool InsideCone(Vector2 offset, Vector2 forward, float arc) => arc >= 359 || offset.sqrMagnitude <= .00001f ||
            Vector2.Dot(offset.normalized, forward.normalized) >= Mathf.Cos(arc * .5f * Mathf.Deg2Rad);
        private static bool HasLine(Vector2 a, Vector2 b) => StageWorld.Current == null || StageWorld.Current.Traversal.HasProjectileLine(a, b, .05f);
        private void HitFlameTick()
        {
            var count = Physics2D.OverlapCircleNonAlloc(ship.Mouth, Range, overlaps); distinct.Clear();
            for (var i = 0; i < count; i++)
            {
                var h = overlaps[i].GetComponentInParent<Health>();
                if (h == null || !h.IsAlive || h.Team != CombatTeam.Enemy || !distinct.Add(h)) continue;
                var delta = (Vector2)h.transform.position - ship.Mouth;
                if (delta.magnitude <= Range && InsideCone(delta, ship.BowDirection, 60) && HasLine(ship.Mouth, h.transform.position))
                    h.TakeDamage(new DamageRequest(gameObject, CombatTeam.Player, Damage, TelemetryId));
            }
        }
        private void DrawFlame()
        {
            if (flameCone == null)
            {
                var cone = new GameObject("Translucent mouth-connected flame cone"); cone.transform.SetParent(transform, false);
                flameCone = cone.AddComponent<MeshRenderer>(); cone.AddComponent<MeshFilter>();
                flameCone.sharedMaterial = WeaponEffectVisual.LineMaterial; flameCone.sortingOrder = 30001;
                flameMesh = new Mesh { name = "Mouth flame 60-degree plume" }; cone.GetComponent<MeshFilter>().sharedMesh = flameMesh;
                flameMesh.MarkDynamic();
                PlayerCosmeticsController.BindWeapon(cone, gameObject, TelemetryId);
            }
            flameCone.enabled = true; flameCone.transform.position = ship.Mouth; flameCone.transform.right = ship.BowDirection;
            const int steps = FlameMeshSteps;
            var vertices = flameVertices; var colors = flameColors; var triangles = flameTriangles;
            colors[0] = new Color(1, .40f, .03f, FlameConeOpacity);
            for (var ring = 0; ring < 3; ring++) for (var i = 0; i <= steps; i++)
            {
                var angle = (-30f + i * 60f / steps) * Mathf.Deg2Rad;
                var radius = Range * (ring == 0 ? .13f : ring == 1 ? .58f : 1f);
                var index = 1 + ring * (steps + 1) + i;
                vertices[index] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
                colors[index] = new Color(1, .35f, .025f, (ring == 0 ? FlameConeOpacity : ring == 1 ? .28f : 0f) * Mathf.Clamp01(Mathf.Sin(i * Mathf.PI / steps)));
            }
            var cursor = 0;
            for (var i = 0; i < steps; i++) { triangles[cursor++] = 0; triangles[cursor++] = 1 + i; triangles[cursor++] = 2 + i; }
            for (var ring = 0; ring < 2; ring++) for (var i = 0; i < steps; i++)
            {
                var a = 1 + ring * (steps + 1) + i; var b = a + steps + 1;
                triangles[cursor++] = a; triangles[cursor++] = b; triangles[cursor++] = b + 1;
                triangles[cursor++] = a; triangles[cursor++] = b + 1; triangles[cursor++] = a + 1;
            }
            flameMesh.Clear(); flameMesh.vertices = vertices; flameMesh.colors = colors; flameMesh.triangles = triangles; flameMesh.RecalculateBounds();
            for (var i = 0; i < flames.Length; i++)
            {
                var r = flames[i]; var t = (i / 3 + .15f) / 4f;
                var direction = (Vector2)(Quaternion.Euler(0, 0, (i % 3 - 1) * 17f) * ship.BowDirection);
                r.enabled = i % 3 == 1; r.transform.position = ship.Mouth + direction * Range * (t * .85f);
                r.transform.up = direction; r.transform.localScale = Vector3.one * Range * .27f * (.6f + t);
                // Several sprites overlap; keep the combined plume translucent, not just each layer.
                // Single cone + up to two overlapping tongues: 1-.53*.925² ≈ .547 opacity.
                r.color = new Color(1, .70f, .40f, FlameTongueOpacity * (1 - t * .40f));
            }
        }
        private void HideFlame() { foreach (var f in flames) if (f != null) f.enabled = false; if (flameCone != null) flameCone.enabled = false; }
        private void Shot(Vector2 origin, Vector2 direction, float power, int penetration, float push, bool arrow)
        {
            if (active.Count >= MaximumActiveProjectiles) return;
            var shot = pool.Get(); active.Add(shot);
            var cannon = data.Behaviour == WeaponBehaviourType.NavalCannon;
            shot.Launch(origin, direction, power, arrow ? 14 : 11, Range, arrow ? .09f : cannon ? .23f : .08f, penetration, push, TelemetryId, Release);
            var renderer = shot.GetComponent<SpriteRenderer>();
            if (arrow) RangedProjectileArt.ApplyArrow(renderer, false, .09f);
            else NavalProjectileArt.Apply(renderer, false, data.Behaviour == WeaponBehaviourType.NavalScatter ? .16f : NavalCombatEffects.CannonBallDiameter);
            shot.SetCannonVisual(cannon);
            shot.SetArrowImpact(arrow);
            shot.ConfigureCosmeticOwner(gameObject);
            PlayerCosmeticsController.BindWeapon(shot.gameObject, gameObject, TelemetryId);
            renderer.sortingOrder = 30004;
        }
        private NavalProjectile CreateShot()
        {
            if (shotRoot == null) shotRoot = new GameObject("Pooled naval shots " + data.Id.Value).transform;
            var g = new GameObject("Naval projectile"); g.transform.SetParent(shotRoot, false); g.AddComponent<SpriteRenderer>(); return g.AddComponent<NavalProjectile>();
        }
        private void Release(NavalProjectile shot) { active.Remove(shot); pool.Release(shot); }
        private void OnDisable()
        { foreach (var s in new List<NavalProjectile>(active)) if (s != null) s.Cancel(); IsFlaming = false; HideFlame(); }
        private void OnDestroy()
        { if (shotRoot != null) { if (Application.isPlaying) Destroy(shotRoot.gameObject); else DestroyImmediate(shotRoot.gameObject); }
            if (flameMesh != null) { if (Application.isPlaying) Destroy(flameMesh); else DestroyImmediate(flameMesh); } }
    }
}
