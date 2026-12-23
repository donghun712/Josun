using UnityEngine;

namespace Joseon.Gameplay.Stage
{
    public static class ArenaLayoutRules
    {
        public static Vector2 Clamp(Vector2 position, Rect bounds) => new Vector2(
            Mathf.Clamp(position.x, bounds.xMin, bounds.xMax), Mathf.Clamp(position.y, bounds.yMin, bounds.yMax));
        public static Vector2 SpawnPosition(Vector2 player, float angle, float distance, Rect bounds)
        {
            var candidate = Clamp(player + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance, bounds);
            var minimum = distance * 0.75f;
            if (Vector2.Distance(candidate, player) >= minimum) return candidate;
            // Rotate inward instead of clipping a spawn onto the player's edge position.
            var best = candidate;
            var bestDistance = Vector2.Distance(candidate, player);
            for (var i = 1; i <= 16; i++)
            {
                var rotated = angle + i * Mathf.PI / 8f;
                candidate = Clamp(player + new Vector2(Mathf.Cos(rotated), Mathf.Sin(rotated)) * distance, bounds);
                var separation = Vector2.Distance(candidate, player);
                if (separation >= minimum) return candidate;
                if (separation > bestDistance) { best = candidate; bestDistance = separation; }
            }
            return best;
        }
    }
}
