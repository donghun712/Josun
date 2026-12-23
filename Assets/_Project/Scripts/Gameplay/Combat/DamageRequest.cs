using UnityEngine;

namespace Joseon.Gameplay.Combat
{
    public readonly struct DamageRequest
    {
        public DamageRequest(GameObject source, CombatTeam sourceTeam, float amount, string sourceId = null,
            DamageContact contact = default)
        {
            Source = source;
            SourceTeam = sourceTeam;
            Amount = amount;
            SourceId = string.IsNullOrWhiteSpace(sourceId) ? string.Empty : sourceId;
            Contact = contact;
        }

        public GameObject Source { get; }
        public CombatTeam SourceTeam { get; }
        public float Amount { get; }
        public string SourceId { get; }
        public DamageContact Contact { get; }
    }

    public enum ImpactKind { None, Sword, Spear, Arrow, Matchlock, Cannon, Ram }

    // Presentation uses the same confirmed contact as damage resolution.
    public readonly struct DamageContact
    {
        public DamageContact(ImpactKind kind, Vector2 point, Vector2 direction)
        {
            Kind = kind;
            Point = point;
            Direction = direction.sqrMagnitude > .0001f ? direction.normalized : Vector2.right;
        }

        public ImpactKind Kind { get; }
        public Vector2 Point { get; }
        public Vector2 Direction { get; }

        public static DamageContact FromCast(RaycastHit2D hit, Vector2 direction, ImpactKind kind)
            => hit.distance > .001f
                ? new DamageContact(kind, hit.point, direction)
                : OnCollider(hit.collider, direction, kind);

        public static DamageContact OnCollider(Collider2D collider, Vector2 direction, ImpactKind kind)
        {
            if (collider == null) return default;
            var bounds = collider.bounds;
            var axis = direction.sqrMagnitude > .0001f ? direction.normalized : Vector2.right;
            var outside = (Vector2)bounds.center - axis * (bounds.extents.magnitude + .05f);
            return new DamageContact(kind, collider.ClosestPoint(outside), axis);
        }
    }
}
