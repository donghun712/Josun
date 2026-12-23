using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    // The visible rectangle and damage test share world-space length/width.
    public static class LinearAttackArea
    {
        public static bool Contains(Vector2 offset, Vector2 direction, float length, float width)
        {
            var forward = direction.sqrMagnitude < .001f ? Vector2.right : direction.normalized;
            var along = Vector2.Dot(offset, forward);
            var across = Mathf.Abs(forward.x * offset.y - forward.y * offset.x);
            return along >= 0f && along <= length && across <= width * .5f;
        }
    }
}
