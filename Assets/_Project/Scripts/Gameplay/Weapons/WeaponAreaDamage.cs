using System.Collections.Generic;
using Joseon.Gameplay.Combat;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    // Reuses the query buffer; several colliders on one enemy still receive one hit per pulse.
    public sealed class WeaponAreaDamage
    {
        private readonly Collider2D[] hits = new Collider2D[256];
        private readonly HashSet<Health> targets = new HashSet<Health>();

        public int Pulse(GameObject source, Vector2 center, float radius, float damage, string telemetryId,
            System.Func<Health, bool> canHit = null)
        {
            targets.Clear();
            var count = Physics2D.OverlapCircle(center, radius, ContactFilter2D.noFilter, hits);
            return ApplyHits(source, count, damage, telemetryId, canHit);
        }

        public int PulseSegment(GameObject source, Vector2 start, Vector2 end, float radius, float damage, string telemetryId)
        {
            targets.Clear(); var delta = end - start;
            var angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            var count = Physics2D.OverlapCapsule((start + end) * .5f, new Vector2(delta.magnitude + radius * 2f, radius * 2f),
                CapsuleDirection2D.Horizontal, angle, ContactFilter2D.noFilter, hits);
            return ApplyHits(source, count, damage, telemetryId);
        }

        private int ApplyHits(GameObject source, int count, float damage, string telemetryId, System.Func<Health, bool> canHit = null)
        {
            var applied = 0;
            for (var i = 0; i < count; i++)
            {
                var target = hits[i].GetComponentInParent<Health>();
                if (target == null || target.Team != CombatTeam.Enemy || !target.IsAlive || !targets.Add(target)) continue;
                if (canHit != null && !canHit(target)) continue;
                if (target.TakeDamage(new DamageRequest(source, CombatTeam.Player, damage, telemetryId)).Applied) applied++;
            }
            return applied;
        }
    }
}
