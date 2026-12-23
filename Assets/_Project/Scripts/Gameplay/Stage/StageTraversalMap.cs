using Joseon.Gameplay.Data;
using UnityEngine;

namespace Joseon.Gameplay.Stage
{
    public sealed class StageTraversalMap
    {
        public StageEnvironmentData Environment { get; }
        public StageObstacle[] Obstacles { get; }
        public bool IsRepeating => Environment != null && Environment.IsRepeating;
        public StageTraversalMap(StageEnvironmentData environment)
        { Environment = environment; Obstacles = StageObstacleLayout.Create(environment); }
        public static Vector2Int ChunkAt(Vector2 position) => new Vector2Int(
            Mathf.FloorToInt((position.x + 24f) / StageEnvironmentData.TileSize),
            Mathf.FloorToInt((position.y + 24f) / StageEnvironmentData.TileSize));
        public static Vector2 ChunkCenter(Vector2Int chunk) => (Vector2)chunk * StageEnvironmentData.TileSize;
        public static int PositiveMod(int value, int divisor) => (value % divisor + divisor) % divisor;
        private Vector2 Local(Vector2 position) => IsRepeating ? position - ChunkCenter(ChunkAt(position)) : position;

        public bool IsWalkable(Vector2 position, float radius)
        {
            if (!IsRepeating && Environment != null)
            {
                var b = Environment.BattlefieldBounds;
                if (position.x < b.xMin + radius || position.x > b.xMax - radius || position.y < b.yMin + radius || position.y > b.yMax - radius) return false;
            }
            var local = Local(position);
            foreach (var obstacle in Obstacles)
                if (ContainsExpanded(obstacle.Footprint, local, radius)) return false;
            return true;
        }
        private static bool ContainsExpanded(Rect rect, Vector2 p, float radius) =>
            p.x > rect.xMin - radius && p.x < rect.xMax + radius && p.y > rect.yMin - radius && p.y < rect.yMax + radius;

        // Swept segments prevent fast movement and charges from tunnelling through buildings.
        public float TravelFraction(Vector2 from, Vector2 delta, float radius)
            => TravelFractionCore(from, delta, radius, false);
        public float ProjectileTravelFraction(Vector2 from, Vector2 delta, float radius)
            => TravelFractionCore(from, delta, radius, true);
        public bool HasProjectileLine(Vector2 from, Vector2 to, float radius = 0f) => ProjectileTravelFraction(from, to - from, radius) >= .999f;
        private float TravelFractionCore(Vector2 from, Vector2 delta, float radius, bool projectile)
        {
            var first = 1f;
            var low=Vector2.Min(from,from+delta);
            var high=Vector2.Max(from,from+delta);
            var min = IsRepeating ? ChunkAt(Vector2.Min(from, from + delta) - Vector2.one * radius) : Vector2Int.zero;
            var max = IsRepeating ? ChunkAt(Vector2.Max(from, from + delta) + Vector2.one * radius) : Vector2Int.zero;
            for (var x = min.x; x <= max.x; x++) for (var y = min.y; y <= max.y; y++)
            {
                var offset = IsRepeating ? ChunkCenter(new Vector2Int(x, y)) : Vector2.zero;
                foreach (var obstacle in Obstacles)
                {
                    if (projectile && obstacle.Kind == StageObstacleKind.WaterBasin) continue;
                    var rect = obstacle.Footprint;
                    // Conservative broad phase; keep the original exact slab test near an edge.
                    if (rect.xMin+offset.x-radius>high.x+.0001f || rect.xMax+offset.x+radius<low.x-.0001f ||
                        rect.yMin+offset.y-radius>high.y+.0001f || rect.yMax+offset.y+radius<low.y-.0001f) continue;
                    rect.position += offset - Vector2.one * radius; rect.size += Vector2.one * radius * 2f;
                    if (SegmentEntry(from, delta, rect, out var entry)) first = Mathf.Min(first, Mathf.Max(0f, entry - 0.001f));
                }
            }
            return first;
        }
        private static bool SegmentEntry(Vector2 from, Vector2 delta, Rect rect, out float entry)
        {
            var exit = 1f; entry = 0f;
            return Slab(from.x, delta.x, rect.xMin, rect.xMax, ref entry, ref exit) &&
                   Slab(from.y, delta.y, rect.yMin, rect.yMax, ref entry, ref exit) && exit >= 0f && entry <= 1f;
        }
        private static bool Slab(float p, float d, float min, float max, ref float entry, ref float exit)
        {
            if (Mathf.Abs(d) < 0.000001f) return p > min && p < max;
            var a = (min - p) / d; var b = (max - p) / d;
            entry = Mathf.Max(entry, Mathf.Min(a, b)); exit = Mathf.Min(exit, Mathf.Max(a, b));
            return entry <= exit;
        }
        public bool HasClearLine(Vector2 from, Vector2 to, float radius = 0f) => TravelFraction(from, to - from, radius) >= 0.999f;
        public Vector2 Move(Vector2 from, Vector2 delta, float radius)
        {
            if (!IsWalkable(from, radius)) from = RecoverMovementPosition(from, radius);
            var fraction = TravelFraction(from, delta, radius);
            var next = from + delta * fraction;
            var remaining = delta * (1f - fraction);
            var x = new Vector2(remaining.x, 0f); next += x * TravelFraction(next, x, radius);
            var y = new Vector2(0f, remaining.y); next += y * TravelFraction(next, y, radius);
            if (!IsRepeating && Environment != null)
            {
                var bounds = Environment.BattlefieldBounds;
                bounds.position += Vector2.one * radius; bounds.size -= Vector2.one * radius * 2f;
                next = ArenaLayoutRules.Clamp(next, bounds);
            }
            return next;
        }
        public Vector2 FindOpenPosition(Vector2 requested, float radius)
        {
            if (IsWalkable(requested, radius)) return requested;
            for (var step = 1; step <= 32; step++) for (var i = 0; i < 16; i++)
            {
                var angle = i * Mathf.PI / 8f;
                var p = requested + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (step * 0.5f);
                if (IsWalkable(p, radius)) return p;
            }
            return IsRepeating ? ChunkCenter(ChunkAt(requested)) : Vector2.zero;
        }
        public Vector2 RecoverMovementPosition(Vector2 position, float radius)
        {
            // Crowd/physics can nudge a body just inside the navigation skin.
            // Project to the nearest boundary instead of teleporting in .5-unit rings.
            for (var pass = 0; pass < 4; pass++)
            {
                if (!IsRepeating && Environment != null)
                {
                    var bounds = Environment.BattlefieldBounds; bounds.position += Vector2.one * radius; bounds.size -= Vector2.one * radius * 2f;
                    position = ArenaLayoutRules.Clamp(position, bounds);
                }
                var offset = IsRepeating ? ChunkCenter(ChunkAt(position)) : Vector2.zero;
                foreach (var obstacle in Obstacles)
                {
                    var rect = obstacle.Footprint; rect.position += offset - Vector2.one * radius; rect.size += Vector2.one * radius * 2f;
                    if (!ContainsExpanded(rect, position, 0f)) continue;
                    var left = position.x - rect.xMin; var right = rect.xMax - position.x;
                    var bottom = position.y - rect.yMin; var top = rect.yMax - position.y;
                    var closest = Mathf.Min(Mathf.Min(left, right), Mathf.Min(bottom, top));
                    if (closest == left) position.x = rect.xMin - .002f;
                    else if (closest == right) position.x = rect.xMax + .002f;
                    else if (closest == bottom) position.y = rect.yMin - .002f;
                    else position.y = rect.yMax + .002f;
                }
                if (IsWalkable(position, radius)) return position;
            }
            return FindOpenPosition(position, radius); // Only for exceptional overlapping/outside layouts.
        }
        public bool TryFindSpawn(Vector2 player, float angle, float distance, float radius, out Vector2 position, bool preferBearing=false)
        {
            for (var ring = 0; ring < 4; ring++) for (var i = 0; i < 32; i++)
            {
                // Search both sides of the announced lane before trying the opposite side.
                int step = preferBearing ? (i%2==0 ? -i/2 : (i+1)/2) : i;
                var a = angle + step * Mathf.PI / 16f;
                var candidate = player + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (distance + ring * 1.25f);
                if (!IsRepeating && Environment != null) candidate = ArenaLayoutRules.Clamp(candidate, Environment.PlayerBounds);
                if (!IsWalkable(candidate, radius) || Vector2.Distance(candidate, player) < distance * 0.75f) continue;
                position = candidate; return true;
            }
            position = default; return false; // Caller defers a spawn instead of placing it inside a wall.
        }
    }
}
