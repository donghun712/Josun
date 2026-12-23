using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    [RequireComponent(typeof(PlayerFacing))]
    public sealed class MatchlockWeapon : MonoBehaviour, IWeaponRuntime
    {
        private readonly Collider2D[] hits = new Collider2D[64];
        private readonly Health[] orderedTargets = new Health[64];
        private readonly Collider2D[] orderedColliders = new Collider2D[64];
        private readonly float[] targetDistances = new float[64];
        private PlayerFacing facing;
        private float damage;
        private float cooldown;
        private float range;
        private float width;
        private float nextAttackTime;
        private float attackAt;
        private bool windingUp;
        private PrototypeAttackTelegraph telegraph;
        private MatchlockShotVisual shotVisual;

        [SerializeField, Min(0.01f)] private float windupSeconds = 0.32f;

        public float Damage => damage;
        public float Cooldown => cooldown;
        public float Range => range;
        public int TargetCount { get; private set; } = 1;
        public bool IsTelegraphVisible => telegraph != null && telegraph.IsVisible;
        public MatchlockShotVisual ShotVisual => shotVisual;
        public string TelemetryId { get; set; } = "weapon.matchlock";

        private void Awake()
        {
            facing = GetComponent<PlayerFacing>();
            EnsureTelegraph();
        }

        public void Initialize(float initialDamage, float initialCooldown, float initialRange, float initialWidth)
        {
            if (facing == null) facing = GetComponent<PlayerFacing>();
            EnsureTelegraph();
            damage = Mathf.Max(0f, initialDamage);
            cooldown = Mathf.Max(0.1f, initialCooldown);
            range = Mathf.Max(0.1f, initialRange);
            width = Mathf.Max(0.05f, initialWidth);
            TargetCount = 1;
            nextAttackTime = Time.time;
            windingUp = false;
            telegraph.Hide();
            if (shotVisual != null) shotVisual.Hide();
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;
            if (windingUp)
            {
                if (Time.time < attackAt) { telegraph.Show(facing.Direction, range, width); return; }
                windingUp = false;
                telegraph.Hide();
                FireImmediate();
                nextAttackTime = Time.time + cooldown;
                return;
            }

            if (Time.time < nextAttackTime) return;
            windingUp = true;
            attackAt = Time.time + windupSeconds;
            WeaponAttackFeedback.Prepare(gameObject, WeaponBehaviourType.MatchlockShot, facing.Direction, windupSeconds);
            telegraph.Show(facing.Direction, range, width);
        }

        public Health FireImmediate()
        {
            windingUp = false; telegraph.Hide();
            var forward = facing.Direction.sqrMagnitude < 0.001f ? Vector2.right : facing.Direction.normalized;
            var count = Physics2D.OverlapCircle(transform.position, range, ContactFilter2D.noFilter, hits);
            var targetCount = 0;
            for (var i = 0; i < count; i++)
            {
                var target = hits[i].GetComponentInParent<Health>();
                if (target == null || target.Team != CombatTeam.Enemy || !target.IsAlive) continue;
                var offset = (Vector2)target.transform.position - (Vector2)transform.position;
                var forwardDistance = Vector2.Dot(offset, forward);
                var lateralDistance = Mathf.Abs(forward.x * offset.y - forward.y * offset.x);
                if (forwardDistance < 0f || forwardDistance > range || lateralDistance > width * 0.5f) continue;
                var duplicate = false;
                for (var j = 0; j < targetCount; j++)
                    if (orderedTargets[j] == target) { duplicate = true; break; }
                if (duplicate) continue;
                var slot = targetCount;
                while (slot > 0 && targetDistances[slot - 1] > forwardDistance)
                {
                    orderedTargets[slot] = orderedTargets[slot - 1];
                    orderedColliders[slot] = orderedColliders[slot - 1];
                    targetDistances[slot] = targetDistances[slot - 1];
                    slot--;
                }
                orderedTargets[slot] = target;
                orderedColliders[slot] = hits[i];
                targetDistances[slot] = forwardDistance;
                targetCount++;
            }

            var nearest = targetCount > 0 ? orderedTargets[0] : null;
            var hitCount = Mathf.Min(TargetCount, targetCount);
            var visibleDistance = hitCount > 0 ? Mathf.Max(.05f, targetDistances[hitCount - 1]) : range;
            for (var i = 0; i < hitCount; i++)
            {
                var target = orderedTargets[i];
                var contact = DamageContact.OnCollider(orderedColliders[i], forward, ImpactKind.Matchlock);
                target.TakeDamage(new DamageRequest(gameObject, CombatTeam.Player, damage, TelemetryId, contact));
            }
            System.Array.Clear(orderedTargets, 0, targetCount);
            System.Array.Clear(orderedColliders, 0, targetCount);
            if (shotVisual == null)
            {
                var visual = new GameObject("Temporary Matchlock Shot Visual"); visual.transform.SetParent(transform, false);
                shotVisual = visual.AddComponent<MatchlockShotVisual>();
            }
            shotVisual.Show(transform.position, forward, visibleDistance);
            PlayerCosmeticsController.BindWeapon(shotVisual.gameObject, gameObject, TelemetryId);
            WeaponAttackFeedback.Report(gameObject, WeaponBehaviourType.MatchlockShot, forward);
            return nearest;
        }

        public void MultiplyDamage(float multiplier) => damage = Mathf.Max(0f, damage * multiplier);
        public void SetTargetCount(int count) => TargetCount = Mathf.Clamp(count, 1, hits.Length);
        public void MultiplyCooldown(float multiplier) => cooldown = Mathf.Max(0.18f, cooldown * multiplier);
        public void MultiplyRange(float multiplier) => range = Mathf.Max(0.1f, range * multiplier);

        private void OnDisable()
        {
            if (windingUp) WeaponAttackFeedback.CancelPreparation(gameObject, WeaponBehaviourType.MatchlockShot);
            windingUp = false;
            if (telegraph != null) telegraph.Hide();
            if (shotVisual != null) shotVisual.Hide();
        }

        private void OnDestroy()
        {
            if (shotVisual != null)
            {
                shotVisual.Hide();
                if (Application.isPlaying) Destroy(shotVisual.gameObject);
                else DestroyImmediate(shotVisual.gameObject);
            }
            if (telegraph == null) return;
            if (Application.isPlaying) Destroy(telegraph.gameObject);
            else DestroyImmediate(telegraph.gameObject);
        }

        private void EnsureTelegraph()
        {
            if (telegraph != null) return;
            telegraph = PrototypeAttackTelegraph.Create(
                transform,
                "Temporary Matchlock Telegraph",
                new Color(1f, 0.25f, 0.12f, 0.3f));
            telegraph.SetStyle(AttackTelegraphStyle.ThinAimLine);
        }
    }
}
