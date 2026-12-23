using System.Collections.Generic;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Stage;
using Joseon.Gameplay.Prototype;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    // Pooled swept projectiles with a finite range, per-target deduplication and land obstruction.
    public sealed class NavalProjectile : MonoBehaviour
    {
        private readonly RaycastHit2D[] hits = new RaycastHit2D[128];
        private readonly HashSet<Health> touched = new HashSet<Health>();
        private Vector2 direction; private float damage, speed, remaining, radius, knockback;
        private int targets; private string telemetry; private System.Action<NavalProjectile> release;
        public bool Active { get; private set; }
        public Vector2 Direction => direction;
        public float ShotDamage => damage;
        private bool cannon;
        private bool arrow;
        internal void SetArrowImpact(bool value) => arrow = value;
        private GameObject cosmeticOwner;
        public void ConfigureCosmeticOwner(GameObject owner) => cosmeticOwner = owner;
        private LineRenderer trail;
        public void SetCannonVisual(bool value)
        {
            cannon = value;
            if (value && trail == null)
            {
                var g = new GameObject("Short iron-shot motion streak"); g.transform.SetParent(transform, false);
                trail = g.AddComponent<LineRenderer>(); trail.sharedMaterial = WeaponEffectVisual.LineMaterial;
                trail.useWorldSpace = false; trail.positionCount = 2; trail.sortingOrder = -1;
                trail.SetPosition(0, Vector3.left * 1.45f); trail.SetPosition(1, Vector3.zero);
                trail.startWidth = .025f; trail.endWidth = .22f;
                trail.startColor = new Color(.86f, .83f, .73f, 0); trail.endColor = new Color(.96f, .92f, .80f, .45f);
            }
            if (trail != null) trail.enabled = value;
        }
        public void Launch(Vector2 origin, Vector2 aim, float power, float velocity, float range, float width,
            int penetration, float push, string id, System.Action<NavalProjectile> onRelease)
        {
            transform.position = origin; direction = aim.normalized; transform.right = direction;
            damage = power; speed = velocity; remaining = range; radius = width; targets = penetration; knockback = push;
            telemetry = id; release = onRelease; touched.Clear(); Active = true; arrow = false;
        }
        private void Update() => Advance(Time.deltaTime);
        public void Advance(float seconds)
        {
            if (!Active || seconds <= 0f) return;
            var travel = Mathf.Min(speed * seconds, remaining);
            var map = StageWorld.Current?.Traversal;
            var fraction = map == null ? 1f : map.ProjectileTravelFraction(transform.position, direction * travel, radius);
            travel *= fraction;
            var origin = (Vector2)transform.position;
            var count = Physics2D.CircleCast(origin, radius, direction, ContactFilter2D.noFilter, hits, travel);
            transform.position += (Vector3)direction * travel; remaining -= travel;
            for (var i = 0; i < count; i++)
            {
                var h = hits[i].collider.GetComponentInParent<Health>();
                if (h == null || !h.IsAlive || h.Team != CombatTeam.Enemy || !touched.Add(h)) continue;
                var kind = cannon ? ImpactKind.Cannon : arrow ? ImpactKind.Arrow : ImpactKind.None;
                var contact = kind == ImpactKind.None ? default : DamageContact.FromCast(hits[i], direction, kind);
                if (h.TakeDamage(new DamageRequest(gameObject, CombatTeam.Player, damage, telemetry, contact)).Applied)
                {
                    if (cannon) NavalCombatEffects.Impact(hits[i].distance <= .001f ? hits[i].collider.ClosestPoint(origin) : hits[i].point, direction, cosmeticOwner, telemetry);
                    h.GetComponent<EnemyActor>()?.ApplyKnockback(direction, knockback);
                    if (--targets <= 0) { Cancel(); return; }
                }
            }
            if (fraction < 1f || remaining <= .001f) { if (cannon) NavalCombatEffects.Splash(transform.position, cosmeticOwner, telemetry); Cancel(); }
        }
        public void Cancel() { if (!Active) return; Active = false; release?.Invoke(this); }
    }
}
