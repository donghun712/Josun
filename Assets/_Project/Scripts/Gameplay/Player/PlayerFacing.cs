using UnityEngine;

namespace Joseon.Gameplay.Player
{
    public sealed class PlayerFacing : MonoBehaviour
    {
        [SerializeField] private Vector2 direction = Vector2.right;

        public Vector2 Direction => direction;

        public void SetFromMovement(Vector2 movement)
        {
            if (movement.sqrMagnitude > 0.0001f)
            {
                direction = movement.normalized;
            }
        }
    }
}
