using UnityEngine;

namespace Joseon.Gameplay.Player
{
    [RequireComponent(typeof(Rigidbody2D), typeof(PlayerInputReader), typeof(PlayerFacing))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float moveSpeed = 5f;

        private Rigidbody2D body;
        private PlayerInputReader input;
        private PlayerFacing facing;
        private bool bounded;
        private Rect bounds;
        private Joseon.Gameplay.Stage.StageTraversalMap traversal;
        private float collisionRadius;
        private float environmentSpeedMultiplier = 1f;

        public float MoveSpeed => moveSpeed;
        public float EnvironmentSpeedMultiplier => environmentSpeedMultiplier;
        public float EffectiveMoveSpeed => moveSpeed * environmentSpeedMultiplier;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            input = GetComponent<PlayerInputReader>();
            facing = GetComponent<PlayerFacing>();
        }

        private void FixedUpdate()
        {
            if (Time.timeScale <= 0f || Time.fixedDeltaTime <= 0f) return;
            var movement = input.Move;
            facing.SetFromMovement(movement);
            var destination = body.position + movement * (EffectiveMoveSpeed * Time.fixedDeltaTime);
            if (traversal != null) destination = traversal.Move(body.position, destination - body.position, collisionRadius);
            body.MovePosition(bounded ? Joseon.Gameplay.Stage.ArenaLayoutRules.Clamp(destination, bounds) : destination);
        }

        public void Initialize(float initialMoveSpeed)
        {
            moveSpeed = Mathf.Max(0f, initialMoveSpeed);
        }
        public void SetArenaBounds(Rect movementBounds) { bounds = movementBounds; bounded = true; }
        public void SetWorld(Joseon.Gameplay.Stage.StageTraversalMap map)
        {
            traversal = map; bounded = !map.IsRepeating && map.Environment != null;
            if (bounded) bounds = map.Environment.PlayerBounds;
            var collider = GetComponent<CircleCollider2D>();
            collisionRadius = collider == null ? 0.5f : collider.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.y) + 0.03f;
        }

        public void MultiplyMoveSpeed(float multiplier)
        {
            moveSpeed = Mathf.Max(0f, moveSpeed * multiplier);
        }
        public void SetEnvironmentSpeedMultiplier(float multiplier)
        { environmentSpeedMultiplier = Mathf.Clamp(multiplier, .1f, 1f); }
    }
}
