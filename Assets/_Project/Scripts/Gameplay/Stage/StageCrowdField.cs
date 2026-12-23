using System;
using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Gameplay.Stage
{
    // One fixed-step snapshot for the entire crowd. Buckets and samples retain their
    // capacity, including when the player moves through new repeating-world cells.
    public sealed class StageCrowdField
    {
        public const float CellSize = 2f;
        public const int MaximumNeighbourChecks = 64;
        private struct Sample
        {
            public int Id, Next;
            public Vector2 Position;
            public float Radius;
        }

        private Sample[] samples = new Sample[128];
        private readonly Dictionary<Vector2Int, int> heads = new Dictionary<Vector2Int, int>(128);
        public int Count { get; private set; }
        public int Capacity => samples.Length;
        public int BucketCount => heads.Count;
        public long QueryCount { get; private set; }
        public long NeighbourChecks { get; private set; }
        public int LastQueryChecks { get; private set; }
        private static Vector2Int Cell(Vector2 p) => new Vector2Int(
            Mathf.FloorToInt(p.x / CellSize), Mathf.FloorToInt(p.y / CellSize));

        public void Clear()
        {
            Count = 0;
            heads.Clear();
        }

        public void Add(int id, Vector2 position, float radius)
        {
            if (radius <= 0f || radius > 0.8f) throw new ArgumentOutOfRangeException(nameof(radius));
            if (Count == samples.Length) Array.Resize(ref samples, samples.Length * 2);
            var cell = Cell(position);
            var next = heads.TryGetValue(cell, out var previous) ? previous : -1;
            samples[Count] = new Sample { Id = id, Position = position, Radius = radius, Next = next };
            heads[cell] = Count++;
        }

        // Soft steering, not a teleport or a guarantee of non-overlap. Keep the
        // correction bounded so dense groups cannot launch actors through walls.
        public Vector2 Separation(int id, Vector2 position, float radius)
        {
            QueryCount++;
            LastQueryChecks = 0;
            var cell = Cell(position);
            var correction = Vector2.zero;
            // All supported body radii fit into this cell + its eight neighbours.
            for (var y = -1; y <= 1; y++) for (var x = -1; x <= 1; x++)
            {
                if (!heads.TryGetValue(cell + new Vector2Int(x, y), out var index)) continue;
                while (index >= 0 && LastQueryChecks < MaximumNeighbourChecks)
                {
                    var sample = samples[index]; index = sample.Next;
                    if (sample.Id == id) continue;
                    LastQueryChecks++;
                    var delta = position - sample.Position;
                    var range = radius + sample.Radius + 0.12f;
                    var distanceSquared = delta.sqrMagnitude;
                    if (distanceSquared >= range * range) continue;
                    var distance = Mathf.Sqrt(distanceSquared);
                    var direction = distance > 0.0001f ? delta / distance : CoincidentDirection(id, sample.Id);
                    correction += direction * (1f - distance / range);
                }
                if (LastQueryChecks >= MaximumNeighbourChecks) break;
            }
            NeighbourChecks += LastQueryChecks;
            return Vector2.ClampMagnitude(correction, 1f);
        }

        private static Vector2 CoincidentDirection(int id, int other)
        {
            // Pairwise opposite, stable directions even for perfectly equal positions.
            var low = Math.Min(id, other); var high = Math.Max(id, other);
            var hash = unchecked((uint)low * 73856093u ^ (uint)high * 19349663u);
            var angle = (hash % 1024) * (2f * Mathf.PI / 1024f);
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            return id < other ? direction : -direction;
        }
    }
}
