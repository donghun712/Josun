using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Stage;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    // Provisional historical-fantasy weapons. Fixed-size effects; no per-shot GameObject churn.
    [RequireComponent(typeof(PlayerFacing))]
    public sealed class JoseonRelicWeapon : MonoBehaviour, IWeaponRuntime
    {
        private sealed class Shot
        {
            public GameObject Root;
            public SpriteRenderer Icon;
            public LineRenderer Ring;
            public Vector2 Position, Direction;
            public float Age, Travelled, Radius, Damage, Speed, SlowDuration;
            public bool Active, Impacted;
        }
        public const int Capacity = 24;
        private readonly Shot[] shots = new Shot[Capacity];
        private readonly Collider2D[] contacts = new Collider2D[256];
        private readonly RaycastHit2D[] castHits = new RaycastHit2D[64];
        private readonly WeaponAreaDamage areaDamage = new WeaponAreaDamage();
        private GameObject root;
        private Material material;
        private Sprite sprite;
        private WeaponData definition;
        private PlayerFacing facing;
        private float timer, radius, speed, duration;
        private bool seal, evolved;
        public float Damage { get; private set; }
        public float Cooldown { get; private set; }
        public float Range { get; private set; }
        public float ProjectileSpeed => speed;
        public int ActiveEffects { get { var n = 0; foreach (var shot in shots) if (shot != null && shot.Active) n++; return n; } }
        public int Impacts { get; private set; }
        public string TelemetryId { get; set; }
        public void Initialize(WeaponData data)
        {
            definition = data; TelemetryId = data.Id.Value; facing = GetComponent<PlayerFacing>();
            Damage = data.Damage; Cooldown = data.Cooldown; Range = data.Range;
            radius = data.SecondarySize; speed = data.ProjectileSpeed; duration = data.EffectDuration;
            seal = data.Behaviour == WeaponBehaviourType.RoyalSeal; evolved = data.MaxLevel == 1;
            root = new GameObject("Joseon relic effects");
            material = new Material(Shader.Find("Sprites/Default"));
            var texture = Resources.Load<Texture2D>("PrototypeArt/ItemIcons_v2/" + (seal ? "Eobo_v1" : "Singijeon_v1"));
            if (texture != null) sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f, texture.width);
        }
        private void Update() => Advance(Time.deltaTime);
        public void Advance(float seconds)
        {
            if (seconds <= 0 || definition == null) return;
            var health = GetComponent<Health>();
            if (health != null && !health.IsAlive) { CancelAllEffects(); return; }
            timer -= seconds;
            if (timer <= 0) { FireImmediate(); timer = Cooldown; }
            foreach (var shot in shots)
            {
                if (shot == null || !shot.Active) continue;
                shot.Age += seconds;
                if (!shot.Impacted)
                {
                    if (seal)
                    {
                        shot.Icon.transform.localPosition = Vector3.up * Mathf.Lerp(1.6f, 0, Mathf.Clamp01(shot.Age / .65f));
                        shot.Icon.color = new Color(1, 1, 1, .75f);
                        if (shot.Age >= .65f) Impact(shot);
                    }
                    else
                    {
                        var distance = Mathf.Min(Range - shot.Travelled, shot.Speed * seconds);
                        var traversal = StageWorld.Current?.Traversal;
                        var fraction = traversal == null ? 1 : traversal.ProjectileTravelFraction(shot.Position, shot.Direction * distance, .08f);
                        distance *= fraction;
                        var count = Physics2D.CircleCast(shot.Position, .08f, shot.Direction, ContactFilter2D.noFilter, castHits, distance);
                        var hitDistance = distance; var hit = false;
                        for (var i = 0; i < count; i++)
                        {
                            var target = castHits[i].collider.GetComponentInParent<Health>();
                            if (target == null || target.Team != CombatTeam.Enemy || !target.IsAlive || castHits[i].distance > hitDistance) continue;
                            hitDistance = castHits[i].distance; hit = true;
                        }
                        shot.Position += shot.Direction * hitDistance; shot.Travelled += hitDistance;
                        shot.Root.transform.position = shot.Position;
                        if (hit || fraction < 1 || shot.Travelled >= Range - .001f) Impact(shot);
                    }
                }
                if (shot.Impacted)
                {
                    var fade = Mathf.Clamp01(1 - shot.Age / .4f);
                    shot.Icon.color = new Color(1, 1, 1, seal ? fade : 0);
                    SetRing(shot, shot.Radius * Mathf.Lerp(.65f, 1, 1 - fade), fade * .65f);
                    if (fade <= 0) { shot.Active = false; shot.Root.SetActive(false); }
                }
            }
        }
        public void FireImmediate()
        {
            if (definition == null || root == null) return;
            var origin = (Vector2)transform.position;
            var direction = facing.Direction.sqrMagnitude > .001f ? facing.Direction.normalized : Vector2.right;
            var targetPoint = origin + direction * Mathf.Min(Range, 3);
            var nearest = Range * Range;
            var count = Physics2D.OverlapCircle(origin, Range, ContactFilter2D.noFilter, contacts);
            for (var i = 0; i < count; i++)
            {
                var target = contacts[i].GetComponentInParent<Health>();
                if (target == null || target.Team != CombatTeam.Enemy || !target.IsAlive) continue;
                var point = (Vector2)target.transform.position;
                var square = (point - origin).sqrMagnitude;
                if (square > nearest) continue;
                nearest = square; targetPoint = point;
            }
            if (!seal && (targetPoint - origin).sqrMagnitude > .001f) direction = (targetPoint - origin).normalized;
            var number = seal ? 1 : definition.ProjectileCount;
            for (var i = 0; i < number; i++)
            {
                var shot = Rent(); if (shot == null) break;
                shot.Active = true; shot.Impacted = false; shot.Age = 0; shot.Travelled = 0;
                shot.Position = seal ? targetPoint : origin;
                shot.Direction = Quaternion.Euler(0, 0, (i - (number - 1) * .5f) * 12) * direction;
                shot.Damage = Damage; shot.Radius = radius; shot.Speed = speed; shot.SlowDuration = duration;
                shot.Root.SetActive(true); shot.Root.transform.position = shot.Position;
                shot.Icon.transform.localPosition = Vector3.zero;
                shot.Icon.transform.localRotation = seal ? Quaternion.identity : Quaternion.Euler(0, 0, Mathf.Atan2(shot.Direction.y, shot.Direction.x) * Mathf.Rad2Deg - 45);
                shot.Icon.transform.localScale = Vector3.one * (seal ? radius * 1.3f : 1.05f);
                shot.Icon.color = Color.white;
                SetRing(shot, radius, seal ? .22f : 0);
                PlayerCosmeticsController.BindWeapon(shot.Root, gameObject, TelemetryId);
            }
        }
        private void Impact(Shot shot)
        {
            shot.Impacted = true; shot.Age = 0; Impacts++;
            areaDamage.Pulse(gameObject, shot.Position, shot.Radius, shot.Damage, TelemetryId);
            if (seal)
            {
                var count = Physics2D.OverlapCircle(shot.Position, shot.Radius, ContactFilter2D.noFilter, contacts);
                for (var i = 0; i < count; i++) contacts[i].GetComponentInParent<EnemyActor>()?.ApplySlow(evolved ? .55f : .8f, shot.SlowDuration);
            }
        }
        private Shot Rent()
        {
            for (var i = 0; i < shots.Length; i++)
            {
                if (shots[i] != null && shots[i].Active) continue;
                if (shots[i] != null) return shots[i];
                var actor = new GameObject("Relic impact / projectile"); actor.transform.SetParent(root.transform);
                var icon = new GameObject("Relic icon"); icon.transform.SetParent(actor.transform, false);
                var renderer = icon.AddComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.sortingOrder = 30001;
                var line = actor.AddComponent<LineRenderer>(); line.sharedMaterial = material; line.useWorldSpace = false;
                line.loop = true; line.positionCount = seal ? 4 : 24; line.widthMultiplier = .045f; line.sortingOrder = 30000;
                return shots[i] = new Shot { Root = actor, Icon = renderer, Ring = line };
            }
            return null;
        }
        private void SetRing(Shot shot, float r, float alpha)
        {
            var tint = seal ? new Color(.9f, .25f, .16f, alpha) : new Color(1, .55f, .1f, alpha);
            shot.Ring.startColor = tint; shot.Ring.endColor = tint;
            for (var i = 0; i < shot.Ring.positionCount; i++)
            {
                var angle = (i * 360f / shot.Ring.positionCount + (seal ? 45 : 0)) * Mathf.Deg2Rad;
                // Square telegraph is inscribed in the actual hit circle, never promises a larger hit area.
                shot.Ring.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
            }
        }
        public void MultiplyDamage(float m) => Damage = Mathf.Max(0, Damage * m);
        public void MultiplyCooldown(float m) => Cooldown = Mathf.Max(.3f, Cooldown * m);
        public void MultiplyRange(float m) { Range = Mathf.Max(.1f, Range * m); radius = Mathf.Max(.1f, radius * m); }
        public void MultiplyProjectileSpeed(float m) { if (m > 0) speed *= m; }
        public void MultiplyDuration(float m) { if (m > 0) duration *= m; }
        public void CancelAllEffects() { foreach (var shot in shots) if (shot != null) { shot.Active = false; if (shot.Root != null) shot.Root.SetActive(false); } }
        private void OnDisable() => CancelAllEffects();
        private void OnDestroy()
        {
            if (Application.isPlaying) { Destroy(root); Destroy(sprite); Destroy(material); }
            else { DestroyImmediate(root); DestroyImmediate(sprite); DestroyImmediate(material); }
        }
    }
}
