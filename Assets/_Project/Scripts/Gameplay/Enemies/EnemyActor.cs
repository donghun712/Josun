using System;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Player;
using UnityEngine;

namespace Joseon.Gameplay.Enemies
{
    [RequireComponent(typeof(Rigidbody2D), typeof(Health))]
    public sealed partial class EnemyActor : MonoBehaviour
    {
        private Transform target;
        internal CombatPrototypeController FleetController { get; set; }
        private Health targetHealth;
        private CircleCollider2D contactCollider, targetContactCollider;
        private Rigidbody2D body;
        private Health health;
        private EnemyBehaviourType behaviour;
        private BossPatternStyle bossPatternStyle;
        private float speed;
        private float slowedUntil, slowMultiplier = 1f;
        public float SlowMultiplier => Time.time < slowedUntil ? slowMultiplier : 1f;
        public void ApplySlow(float multiplier, float seconds)
        {
            if (seconds <= 0) return;
            multiplier = Mathf.Clamp(multiplier, IsMiniBoss || IsMainBoss ? .85f : .35f, 1f);
            slowMultiplier = Time.time >= slowedUntil ? multiplier : Mathf.Min(slowMultiplier, multiplier);
            slowedUntil = Mathf.Max(slowedUntil, Time.time + seconds);
        }
        private float attackDamage;
        private float attackRange;
        private float attackCooldown;
        private float attackWindup;
        private float attackWidth;
        private float projectileSpeed;
        private float projectileLifetime;
        private float nextAttackTime;
        private float attackAt;
        private bool windingUp;
        private Vector2 committedDirection;
        private PrototypeAttackTelegraph telegraph;
        private Action<Vector2, Vector2, float, float, float, float> projectileSpawner;
        private Action<EnemyActor, Vector2, Vector2, float, float, float, float> navalProjectileSpawner;
        private NavalShipVisual navalShip;
        private int bossAttackSequence;
        private bool charging;
        private float chargeUntil;
        private SpriteAttackMotion motion;
        private EnemySpriteAnimation spriteAnimation;
        private float telegraphHideAt;
        private Vector2 knockbackDirection;
        private float knockbackRemaining;
        public float KnockbackRemaining => knockbackRemaining;
        public void ApplyKnockback(Vector2 direction, float distance)
        {
            if (health == null) health = GetComponent<Health>();
            if (body == null) body = GetComponent<Rigidbody2D>();
            if (!health.IsAlive || distance <= 0f) return;
            knockbackDirection = direction.sqrMagnitude < .001f ? Vector2.right : direction.normalized;
            knockbackRemaining = Mathf.Max(knockbackRemaining, distance);
            windingUp = false; charging = false; body.linearVelocity = Vector2.zero;
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + .2f);
            if (spriteAnimation != null) spriteAnimation.Cancel();
            if (telegraph != null) telegraph.Hide();
        }

        public Health Health => health;
        public Vector2 Position => body.position;
        public float CollisionRadius => collisionRadius;
        public int ExperienceValue { get; private set; }
        public EnemyData Definition { get; private set; }
        public bool IsMiniBoss { get; private set; }
        public bool IsMainBoss { get; private set; }
        public int BossPhase => !IsMainBoss || health == null
            ? 0
            : health.NormalizedHealth > 0.66f ? 1 : health.NormalizedHealth > 0.33f ? 2 : 3;
        public EnemyBehaviourType Behaviour => behaviour;
        public bool IsTelegraphVisible => ShowingVolley || telegraph != null && telegraph.IsVisible;
        public int LastBossPatternShotCount { get; private set; }
        public bool IsWindingUp => windingUp;
        internal Vector2 WarningEnd => Position + committedDirection * telegraph.WorldLength;
        public const float ContactBladeReach = .12f;
        public const float MinimumContactWindup = .16f;
        public float ContactAttackReach => Mathf.Max(IsMiniBoss ? Mathf.Max(attackRange, 1.05f) : attackRange,
            ContactRadius(contactCollider) + ContactRadius(targetContactCollider) + ContactBladeReach);
        private static float ContactRadius(CircleCollider2D collider) => collider == null ? 0f :
            collider.radius * Mathf.Max(Mathf.Abs(collider.transform.lossyScale.x), Mathf.Abs(collider.transform.lossyScale.y));

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            health = GetComponent<Health>();
            contactCollider = GetComponent<CircleCollider2D>();
            motion = GetComponent<SpriteAttackMotion>();
            if (motion == null) motion = gameObject.AddComponent<SpriteAttackMotion>();
            if (GetComponent<SpriteRenderer>() != null)
                spriteAnimation = GetComponent<EnemySpriteAnimation>() ?? gameObject.AddComponent<EnemySpriteAnimation>();
        }

        public void Initialize(
            Transform newTarget,
            EnemyData data,
            float healthMultiplier,
            float speedMultiplier,
            float damageMultiplier,
            float experienceMultiplier,
            bool isMiniBoss,
            bool isMainBoss,
            Action<Vector2, Vector2, float, float, float, float> spawnProjectile,
            Action<EnemyActor, Vector2, Vector2, float, float, float, float> spawnNavalProjectile = null)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Definition = data; // Refresh identity on every pooled spawn.
            FleetController = null;
            target = newTarget;
            targetHealth = newTarget.GetComponent<Health>();
            targetContactCollider = newTarget.GetComponent<CircleCollider2D>();
            contactCollider = GetComponent<CircleCollider2D>();
            behaviour = data.Behaviour;
            bossPatternStyle = data.BossPatternStyle;
            speed = Mathf.Max(0f, data.MoveSpeed * speedMultiplier);
            slowedUntil = 0; slowMultiplier = 1;
            attackDamage = Mathf.Max(0f, data.ContactDamage * damageMultiplier);
            attackRange = Mathf.Max(0.1f, data.AttackRange);
            attackCooldown = Mathf.Max(0.05f, data.AttackCooldown);
            attackWindup = Mathf.Max(0f, data.AttackWindup);
            attackWidth = Mathf.Max(0.05f, data.AttackWidth);
            projectileSpeed = Mathf.Max(0.1f, data.ProjectileSpeed);
            projectileLifetime = Mathf.Max(0.1f, data.ProjectileLifetime);
            ExperienceValue = Mathf.Max(1, Mathf.RoundToInt(data.ExperienceValue * experienceMultiplier));
            IsMiniBoss = isMiniBoss;
            IsMainBoss = isMainBoss;
            navalShip = GetComponent<NavalShipVisual>();
            // Pooled actors may still have the previous physics position before the first fixed step.
            if (isMainBoss || isMiniBoss) body.position=transform.position;
            if (navalShip != null) navalShip.SetFlagship(isMainBoss ? this : null);
            if (spriteAnimation != null && navalShip == null)
                spriteAnimation.Configure(behaviour, isMiniBoss || isMainBoss, ProductionArtCatalog.Enemy(behaviour, isMiniBoss || isMainBoss), data.AnimationResource);
            if (spriteAnimation != null)
            {
                spriteAnimation.enabled = navalShip == null;
                spriteAnimation.MarkOfficer(isMainBoss && navalShip==null,isMiniBoss && navalShip==null);
            }
            projectileSpawner = spawnProjectile;
            navalProjectileSpawner = spawnNavalProjectile;
            ClearVolley();
            bossAttackSequence = 0;
            LastBossPatternShotCount = 0;
            nextAttackTime = 0f;
            windingUp = false;
            charging = false;
            knockbackRemaining = 0f;
            telegraphHideAt = 0f;
            bounded = false;
            if (world != null) world.UnregisterEnemy(this);
            world = null;
            body.linearVelocity = Vector2.zero;
            health.Initialize(CombatTeam.Enemy, data.MaxHealth * healthMultiplier);
            if (navalShip == null)
            {
                var sprite = GetComponent<SpriteRenderer>();
                // A pose's canvas includes weapon clearance and transparent margins;
                // use the calibrated body, otherwise the shadow floats below the feet.
                var bodyHeight = spriteAnimation != null && spriteAnimation.HasFrames ? spriteAnimation.RenderedBodyHeight : sprite == null ? .8f : sprite.bounds.size.y;
                GroundedActorVisual.Configure(gameObject, bodyHeight);
            }
            EnsureTelegraph();
            telegraph.SetStyle(behaviour == EnemyBehaviourType.ArcherProjectile || behaviour == EnemyBehaviourType.BurstArcher || behaviour == EnemyBehaviourType.BossCommander
                ? AttackTelegraphStyle.ArrowMarker : AttackTelegraphStyle.AreaBox, true);
            if (data.Id.Value == "enemy.naval.musket") telegraph.SetStyle(AttackTelegraphStyle.ThinAimLine, true);
            if (behaviour == EnemyBehaviourType.InfantryContact)
                telegraph.SetStyle(navalShip != null ? AttackTelegraphStyle.ThinAimLine : AttackTelegraphStyle.ContactRing, true);
            telegraph.Hide();
        }

        private bool bounded;
        private Rect arenaBounds;
        private Joseon.Gameplay.Stage.StageWorld world;
        private float collisionRadius;
        public void SetArenaBounds(Rect bounds) { arenaBounds = bounds; bounded = true; }
        public void SetWorld(Joseon.Gameplay.Stage.StageWorld stageWorld)
        {
            if (world != null) world.UnregisterEnemy(this);
            world = stageWorld;
            var collider = GetComponent<CircleCollider2D>();
            collisionRadius = Mathf.Clamp(collider == null ? 0.5f : collider.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.y) + 0.03f, 0.05f, 0.8f);
            if (world != null && isActiveAndEnabled) world.RegisterEnemy(this);
        }
        private bool HasTargetLine => world == null || world.Traversal.HasProjectileLine(body.position, target.position, 0.04f);
        private void MoveTo(Vector2 destination)
        {
            if (world != null) destination = world.Traversal.Move(body.position, destination - body.position, collisionRadius);
            body.MovePosition(bounded ? Joseon.Gameplay.Stage.ArenaLayoutRules.Clamp(destination, arenaBounds) : destination);
        }

        private void FixedUpdate()
        {
            if (Time.timeScale <= 0f || Time.deltaTime <= 0f) return;
            if (knockbackRemaining > 0f && health.IsAlive)
            {
                var step = Mathf.Min(knockbackRemaining, 7.5f * Time.fixedDeltaTime);
                MoveTo(body.position + knockbackDirection * step);
                knockbackRemaining -= step;
                return;
            }
            if (!windingUp && telegraphHideAt > 0f && Time.time >= telegraphHideAt)
            { telegraph.Hide(); telegraphHideAt = 0f; }
            if (target == null || !health.IsAlive || targetHealth == null || !targetHealth.IsAlive)
            { if (spriteAnimation != null) spriteAnimation.Cancel(); return; }

            if (charging)
            {
                if (Time.time < chargeUntil)
                {
                    MoveTo(body.position + committedDirection * (attackRange * 0.7f / 0.18f * Time.fixedDeltaTime));
                    return;
                }
                charging = false;
                body.linearVelocity = Vector2.zero;
            }

            if (windingUp)
            {
                body.linearVelocity = Vector2.zero;
                if (ShowingVolley) AdvanceWarning();
                if (Time.time >= attackAt) ExecuteCommittedAttack();
                return;
            }

            var delta = (Vector2)target.position - body.position;
            if (spriteAnimation != null && spriteAnimation.enabled) spriteAnimation.Face(delta);
            navalShip?.Face(delta);
            var distance = delta.magnitude;
            // Distant infantry must approach with or without a clear line. Keep the
            // obstacle check for every contact attempt, including the committed hit.
            if (behaviour==EnemyBehaviourType.InfantryContact && distance>ContactAttackReach &&
                (spriteAnimation==null || !spriteAnimation.IsPreparing))
            { Move(delta.normalized); return; }
            if (!HasTargetLine) { Move(delta.normalized); return; }
            switch (behaviour)
            {
                case EnemyBehaviourType.SpearThrust:
                case EnemyBehaviourType.Charger:
                    UpdateSpear(delta, distance);
                    break;
                case EnemyBehaviourType.ArcherProjectile:
                case EnemyBehaviourType.BurstArcher:
                    UpdateArcher(delta, distance);
                    break;
                case EnemyBehaviourType.BossCommander:
                    UpdateBoss(delta, distance);
                    break;
                default:
                    UpdateContact(delta, distance);
                    break;
            }
        }

        private void UpdateContact(Vector2 delta, float distance)
        {
            // Bodies stop at the sum of their solid radii; the old .72 center distance
            // was unreachable with the actual .45 player and .35 infantry colliders.
            var contactRange = ContactAttackReach;
            if (distance > contactRange)
            {
                if (spriteAnimation != null && spriteAnimation.IsPreparing) spriteAnimation.Cancel();
                Move(delta.normalized);
                return;
            }

            body.linearVelocity = Vector2.zero;
            if (Time.time < nextAttackTime) return;
            BeginWindup(delta.normalized);
        }

        private void UpdateSpear(Vector2 delta, float distance)
        {
            if (distance > attackRange)
            {
                Move(delta.normalized);
                return;
            }

            body.linearVelocity = Vector2.zero;
            if (Time.time >= nextAttackTime) BeginWindup(delta.normalized);
        }

        private void UpdateArcher(Vector2 delta, float distance)
        {
            var retreatRange = attackRange * 0.55f;
            if (distance > attackRange)
            {
                Move(delta.normalized);
                return;
            }

            // Existing ships can still form ranks when there are no free spawn slots.
            // Only steer during recovery. A committed warning keeps its origin and aim.
            if (FleetController && !IsMiniBoss && !IsMainBoss && Time.time < nextAttackTime && distance > .01f)
            {
                var formation = FleetController.Encounter;
                if (formation.Active)
                {
                    var steer = formation.FleetCourse(-delta.normalized);
                    if (distance < retreatRange) steer -= delta.normalized * .45f;
                    body.linearVelocity = Vector2.zero;
                    MoveTo(body.position + Vector2.ClampMagnitude(steer,1) * (speed * SlowMultiplier * Time.fixedDeltaTime));
                    return;
                }
            }

            if (distance < retreatRange)
            {
                Move(-delta.normalized);
                if (navalShip == null) return;
                // Naval shooters must still attack a nearby pursuer instead of retreating forever.
            }

            body.linearVelocity = Vector2.zero;
            if (Time.time >= nextAttackTime) BeginWindup(delta.normalized);
        }

        private void UpdateBoss(Vector2 delta, float distance)
        {
            if (distance > attackRange)
            {
                Move(delta.normalized);
                return;
            }

            body.linearVelocity = Vector2.zero;
            if (Time.time >= nextAttackTime) BeginWindup(delta.normalized);
            else Maneuver(delta,distance);
        }

        private void BeginWindup(Vector2 direction)
        {
            committedDirection = direction.sqrMagnitude < 0.001f ? Vector2.left : direction.normalized;
            windingUp = true;
            if (navalShip != null && IsMainBoss) navalShip.RaiseStandard();
            var windup = behaviour == EnemyBehaviourType.InfantryContact ? Mathf.Max(MinimumContactWindup, attackWindup) : attackWindup;
            attackAt = Time.time + windup;
            if (behaviour==EnemyBehaviourType.BossCommander && IsMainBoss)
            {
                PreviewVolley();
                if (spriteAnimation != null && spriteAnimation.enabled)
                    spriteAnimation.Prepare(bossPatternStyle==BossPatternStyle.SweepingFan?prepared.Direction(prepared.Count/2):committedDirection,windup);
                return;
            }
            if (spriteAnimation != null && spriteAnimation.enabled) spriteAnimation.Prepare(committedDirection, windup);
            var color = telegraph.Style == AttackTelegraphStyle.ArrowMarker
                ? new Color(1f, 1f, 1f, .65f) : new Color(1f, 0.25f, 0.12f, 0.34f);
            telegraph.SetColor(color);
            telegraph.Show(committedDirection, telegraph.Style == AttackTelegraphStyle.ContactRing ? ContactAttackReach : attackRange, attackWidth);
        }

        private void ExecuteCommittedAttack()
        {
            if (spriteAnimation != null && spriteAnimation.enabled) spriteAnimation.Strike(ShowingVolley && bossPatternStyle==BossPatternStyle.SweepingFan ? prepared.Direction(prepared.Count/2) : committedDirection);
            if (navalShip == null) motion.Perform(behaviour == EnemyBehaviourType.InfantryContact ? WeaponBehaviourType.SwordArc :
                behaviour == EnemyBehaviourType.ArcherProjectile || behaviour == EnemyBehaviourType.BurstArcher || behaviour == EnemyBehaviourType.BossCommander
                    ? WeaponBehaviourType.BowProjectile : WeaponBehaviourType.SpearThrust,
                committedDirection, true, behaviour == EnemyBehaviourType.InfantryContact ? ContactAttackReach : attackRange);
            windingUp = false;
            var linearMelee = behaviour == EnemyBehaviourType.SpearThrust || behaviour == EnemyBehaviourType.Charger;
            if (linearMelee)
            {
                telegraph.SetColor(new Color(1f, .32f, .12f, .55f));
                telegraphHideAt = Time.time + .16f;
            }
            else telegraph.Hide();
            nextAttackTime = Time.time + attackCooldown;
            if (navalShip != null && (Definition.Id.Value == "enemy.naval.musket" || behaviour == EnemyBehaviourType.BossCommander))
                NavalCombatEffects.Muzzle(navalShip.BatterySocket(0), committedDirection, true);

            if (behaviour == EnemyBehaviourType.InfantryContact)
            {
                if (navalShip != null) NavalCombatEffects.Ram(navalShip.BatterySocket(0), committedDirection);
                if (HasTargetLine && Vector2.Distance(body.position, target.position) <= ContactAttackReach)
                {
                    var contact = navalShip != null ? DamageContact.OnCollider(targetHealth.GetComponent<Collider2D>(), committedDirection, ImpactKind.Ram)
                        : DamageContact.OnCollider(targetHealth.GetComponent<Collider2D>(), committedDirection, ImpactKind.Sword);
                    targetHealth.TakeDamage(new DamageRequest(gameObject, CombatTeam.Enemy, attackDamage, GetTelemetryId(), contact));
                }
                return;
            }

            if (behaviour == EnemyBehaviourType.ArcherProjectile || behaviour == EnemyBehaviourType.BurstArcher)
            {
                var count = behaviour == EnemyBehaviourType.BurstArcher ? 3 : 1;
                for (var shot = 0; shot < count; shot++)
                    EmitProjectile(
                        (Vector2)(Quaternion.Euler(0f, 0f, (shot - (count - 1) * 0.5f) * 10f) * (Vector3)committedDirection),
                        attackDamage, projectileSpeed, projectileLifetime, attackWidth * 0.5f);
                return;
            }

            if (behaviour == EnemyBehaviourType.BossCommander)
            {
                FireBossFan();
                nextAttackTime = Time.time + attackCooldown * (BossPhase == 1 ? 1f : BossPhase == 2 ? 0.82f : 0.65f);
                return;
            }

            var offset = (Vector2)target.position - body.position;
            if (!HasTargetLine) return;
            if (behaviour == EnemyBehaviourType.Charger)
            {
                charging = true;
                chargeUntil = Time.time + 0.18f;
            }
            if (!LinearAttackArea.Contains(offset, committedDirection, attackRange, attackWidth)) return;
            var thrustContact = DamageContact.OnCollider(targetHealth.GetComponent<Collider2D>(), committedDirection, ImpactKind.Spear);
            targetHealth.TakeDamage(new DamageRequest(gameObject, CombatTeam.Enemy, attackDamage, GetTelemetryId(), thrustContact));
        }

        private void FireBossFan()
        {
            var volley=prepared.Count>0?prepared:new BossVolley(bossPatternStyle,BossPhase,bossAttackSequence+1,committedDirection);
            bossAttackSequence++;
            LastBossPatternShotCount=volley.Count;
            for(int i=0;i<volley.Count;i++)
                EmitProjectile(volley.Direction(i),attackDamage,projectileSpeed,projectileLifetime,attackWidth*.5f);
            ClearVolley();
        }

        private void EmitProjectile(Vector2 direction, float damage, float velocity, float lifetime, float radius)
        {
            var origin = prepared.Count>0 ? preparedOrigin : navalShip == null ? body.position : navalShip.BatterySocket(0);
            if (navalShip != null && navalProjectileSpawner != null)
                navalProjectileSpawner(this, origin, direction, damage, velocity, lifetime, radius);
            else projectileSpawner?.Invoke(origin, direction, damage, velocity, lifetime, radius);
        }

        private void Move(Vector2 direction)
        {
            if (world != null && Vector2.Dot(direction, (Vector2)target.position - body.position) > 0f)
                direction = world.Navigation.Direction(body.position, target.position, collisionRadius);
            var velocity = direction * speed * SlowMultiplier;
            if (world != null && world.Crowd != null)
                velocity += world.Crowd.Separation(GetInstanceID(), body.position, collisionRadius) * Mathf.Min(1.15f, speed * 0.65f);
            MoveTo(body.position + velocity * Time.fixedDeltaTime);
        }

        private string GetTelemetryId()
        {
            if (IsMainBoss) return "enemy.main_boss";
            if (IsMiniBoss) return "enemy.miniboss";
            return behaviour switch
            {
                EnemyBehaviourType.SpearThrust => "enemy.spearman",
                EnemyBehaviourType.ArcherProjectile => "enemy.archer",
                EnemyBehaviourType.Charger => "enemy.charger",
                EnemyBehaviourType.BurstArcher => "enemy.burst_archer",
                EnemyBehaviourType.BossCommander => "enemy.main_boss",
                _ => "enemy.infantry"
            };
        }

        private void EnsureTelegraph()
        {
            if (telegraph != null) return;
            telegraph = PrototypeAttackTelegraph.Create(
                transform,
                "Temporary Enemy Telegraph",
                new Color(1f, 0.25f, 0.12f, 0.34f),
                4);
        }

        private void OnEnable()
        {
            if (world != null) world.RegisterEnemy(this);
        }

        private void OnDisable()
        {
            ClearVolley();
            knockbackRemaining = 0f;
            if (world != null) world.UnregisterEnemy(this);
            windingUp = false;
            charging = false;
            if (spriteAnimation != null) spriteAnimation.Cancel();
            if (telegraph != null) telegraph.Hide();
        }
    }
}
