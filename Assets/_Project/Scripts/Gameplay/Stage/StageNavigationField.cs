using UnityEngine;

namespace Joseon.Gameplay.Stage
{
    // A single reusable local flow field shared by the crowd, not an A* allocation per enemy.
    public sealed class StageNavigationField
    {
        public const int Width = 81;
        public const float CellSize = 1.25f;
        private readonly StageTraversalMap map;
        private readonly int[] costs = new int[Width * Width];
        private readonly int[] queue = new int[Width * Width];
        private bool[] blocked = new bool[Width * Width];
        private bool[] nextBlocked = new bool[Width * Width];
        private Vector2Int origin, lastGoal;
        private bool ready;
        public int RebuildCount { get; private set; }
        public int ObstacleSamplesLastBuild { get; private set; }
        public int BlockedCacheHitsLastBuild { get; private set; }
        public StageNavigationField(StageTraversalMap traversal) => map = traversal;
        private static Vector2Int Cell(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x / CellSize), Mathf.RoundToInt(p.y / CellSize));
        private Vector2 Point(int x, int y) => (Vector2)(origin + new Vector2Int(x, y)) * CellSize;
        public void UpdateGoal(Vector2 target)
        {
            var goal = Cell(target);
            if (ready && goal == lastGoal) return;
            var nextOrigin = goal - Vector2Int.one * (Width / 2);
            var shift = nextOrigin - origin;
            var reuse = ready && Mathf.Abs(shift.x) < Width && Mathf.Abs(shift.y) < Width;
            ready = true; lastGoal = goal; RebuildCount++;
            origin = nextOrigin; ObstacleSamplesLastBuild = 0; BlockedCacheHitsLastBuild = 0;
            for (var y = 0; y < Width; y++) for (var x = 0; x < Width; x++)
            {
                var index = y * Width + x; costs[index] = int.MaxValue;
                var oldX = x + shift.x; var oldY = y + shift.y;
                if (reuse && oldX >= 0 && oldY >= 0 && oldX < Width && oldY < Width)
                { nextBlocked[index] = blocked[oldY * Width + oldX]; BlockedCacheHitsLastBuild++; }
                else { nextBlocked[index] = !map.IsWalkable(Point(x, y), 0.85f); ObstacleSamplesLastBuild++; }
            }
            var previous = blocked; blocked = nextBlocked; nextBlocked = previous;
            var start = Width / 2 * Width + Width / 2;
            if (blocked[start])
            {
                var best = float.MaxValue;
                for (var y = Width / 2 - 4; y <= Width / 2 + 4; y++) for (var x = Width / 2 - 4; x <= Width / 2 + 4; x++)
                {
                    var index = y * Width + x;
                    var distance = (Point(x, y) - target).sqrMagnitude;
                    if (!blocked[index] && distance < best) { start = index; best = distance; }
                }
            }
            if (blocked[start]) return;
            var head = 0; var tail = 0; queue[tail++] = start; costs[start] = 0;
            while (head < tail)
            {
                var index = queue[head++]; var x = index % Width; var y = index / Width;
                if (x > 0) Visit(index - 1, index, ref tail);
                if (x < Width - 1) Visit(index + 1, index, ref tail);
                if (y > 0) Visit(index - Width, index, ref tail);
                if (y < Width - 1) Visit(index + Width, index, ref tail);
            }
        }
        private void Visit(int index, int previous, ref int tail)
        {
            if (blocked[index] || costs[index] != int.MaxValue) return;
            costs[index] = costs[previous] + 1; queue[tail++] = index;
        }
        public Vector2 Direction(Vector2 position, Vector2 target, float radius)
        {
            if (map.HasClearLine(position, target, radius)) return (target - position).normalized;
            UpdateGoal(target);
            var cell = Cell(position) - origin;
            var bestCost = int.MaxValue; var bestDistance = float.MaxValue; var waypoint = position;
            for (var y = cell.y - 1; y <= cell.y + 1; y++) for (var x = cell.x - 1; x <= cell.x + 1; x++)
            {
                if (x < 0 || y < 0 || x >= Width || y >= Width || (x == cell.x && y == cell.y)) continue;
                var point = Point(x, y); var index = y * Width + x;
                if (blocked[index] || costs[index] == int.MaxValue || !map.HasClearLine(position, point, radius)) continue;
                var distance = (point - target).sqrMagnitude;
                if (costs[index] < bestCost || costs[index] == bestCost && distance < bestDistance)
                { bestCost = costs[index]; bestDistance = distance; waypoint = point; }
            }
            return (waypoint - position).normalized;
        }
    }
}
