using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    [RequireComponent(typeof(PlayerFacing))]
    public sealed class LinearMeleeWeapon : MonoBehaviour, IWeaponRuntime
    {
        private readonly Collider2D[] hits = new Collider2D[64];
        private PlayerFacing facing;
        private float damage;
        private float cooldown;
        private float range;
        private float width;
        private float nextAttackTime;
        private float attackAt;
        private bool windingUp;
        private float knockbackDistance;
        private readonly System.Collections.Generic.HashSet<Health> damagedTargets = new System.Collections.Generic.HashSet<Health>();
        private PrototypeAttackTelegraph telegraph;
        private MeleeWeaponEffectVisual effectVisual;
        public MeleeWeaponEffectVisual EffectVisual => effectVisual;

        [SerializeField, Min(0.01f)] private float windupSeconds = 0.12f;

        public float Damage => damage;
        public float Cooldown => cooldown;
        public float Range => range;
        public float Width => width;
        public float KnockbackDistance => knockbackDistance;
        public void SetKnockback(float distance) => knockbackDistance = Mathf.Max(0f, distance);
        public bool IsTelegraphVisible => telegraph != null && telegraph.IsVisible;
        public string TelemetryId { get; set; } = "weapon.spear";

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
            cooldown = Mathf.Max(0.05f, initialCooldown);
            range = Mathf.Max(0.1f, initialRange);
            width = Mathf.Max(0.05f, initialWidth);
            nextAttackTime = Time.time;
            windingUp = false;
            telegraph.Hide();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || Time.deltaTime <= 0f) return;
            if (windingUp)
            {
                if (Time.time < attackAt) return;
                windingUp = false;
                telegraph.Hide();
                PerformAttack();
                nextAttackTime = Time.time + cooldown;
                return;
            }

            if (Time.time < nextAttackTime) return;
            windingUp = true;
            attackAt = Time.time + windupSeconds;
            WeaponAttackFeedback.Prepare(gameObject, WeaponBehaviourType.SpearThrust, facing.Direction, windupSeconds);
            // The player's authored anticipation leads into the visible steel/wood thrust.
            // Do not cover it with the old filled attack-area rectangle.
            telegraph.Hide();
        }

        public int Attack()
        {
            windingUp = false;
            telegraph.Hide();
            nextAttackTime = Time.time + cooldown;
            return PerformAttack();
        }

        private int PerformAttack()
        {
            var count = Physics2D.OverlapCircle(transform.position, range, ContactFilter2D.noFilter, hits);
            damagedTargets.Clear();
            var forward = facing.Direction;
            var damaged = 0;
            for (var i = 0; i < count; i++)
            {
                var target = hits[i].GetComponentInParent<Health>();
                if (target == null || target.Team != CombatTeam.Enemy || !target.IsAlive) continue;

                var offset = (Vector2)target.transform.position - (Vector2)transform.position;
                var forwardDistance = Vector2.Dot(offset, forward);
                var lateralDistance = Mathf.Abs(forward.x * offset.y - forward.y * offset.x);
                if (forwardDistance < 0f || forwardDistance > range || lateralDistance > width * 0.5f) continue;
                if (!damagedTargets.Add(target)) continue;

                var contact = DamageContact.OnCollider(hits[i], forward, ImpactKind.Spear);
                if (target.TakeDamage(new DamageRequest(gameObject, CombatTeam.Player, damage, TelemetryId, contact)).Applied)
                {
                    damaged++;
                    if (knockbackDistance > 0f && target.IsAlive)
                        target.GetComponent<Joseon.Gameplay.Enemies.EnemyActor>()?.ApplyKnockback(forward, knockbackDistance);
                }
            }

            if (effectVisual == null)
            {
                var actor = new GameObject("Temporary Spear Stroke"); actor.transform.SetParent(transform, false);
                effectVisual = actor.AddComponent<MeleeWeaponEffectVisual>();
            }
            effectVisual.Show(transform.position, forward, range, 0f, width, true);
            PlayerCosmeticsController.BindWeapon(effectVisual.gameObject, gameObject, TelemetryId);
            WeaponAttackFeedback.Report(gameObject, WeaponBehaviourType.SpearThrust, forward);
            return damaged;
        }

        public void MultiplyDamage(float multiplier) => damage = Mathf.Max(0f, damage * multiplier);
        public void MultiplyCooldown(float multiplier) => cooldown = Mathf.Max(0.12f, cooldown * multiplier);
        public void MultiplyRange(float multiplier) => range = Mathf.Max(0.1f, range * multiplier);

        private void OnDisable()
        {
            if (windingUp) WeaponAttackFeedback.CancelPreparation(gameObject, WeaponBehaviourType.SpearThrust);
            windingUp = false;
            if (telegraph != null) telegraph.Hide();
            if (effectVisual != null) effectVisual.Hide();
        }

        private void OnDestroy()
        {
            if (effectVisual != null)
            {
                effectVisual.Hide();
                if (Application.isPlaying) Destroy(effectVisual.gameObject); else DestroyImmediate(effectVisual.gameObject);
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
                "Temporary Spear Telegraph",
                new Color(1f, 0.55f, 0.16f, 0.28f));
        }
    }
}
