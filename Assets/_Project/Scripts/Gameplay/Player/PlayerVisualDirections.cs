using UnityEngine;

namespace Joseon.Gameplay.Player
{
    // Shared visual hysteresis only; targeting, movement and damage cones are untouched.
    public static class PlayerVisualDirections
    {
        public static PlayerVisualDirection Resolve(Vector2 direction, PlayerVisualDirection previous)
        {
            if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y) * 1.15f) return PlayerVisualDirection.Side;
            if (Mathf.Abs(direction.y) > Mathf.Abs(direction.x) * 1.15f)
                return direction.y > 0 ? PlayerVisualDirection.Back : PlayerVisualDirection.Front;
            // Preserve the chosen axis on a diagonal, but never keep facing away after a reversal.
            if (previous != PlayerVisualDirection.Side && Mathf.Abs(direction.y) > .05f)
                return direction.y > 0 ? PlayerVisualDirection.Back : PlayerVisualDirection.Front;
            return previous;
        }
    }
}
