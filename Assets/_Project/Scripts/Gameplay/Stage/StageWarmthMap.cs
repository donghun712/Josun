using System.Collections.Generic;
using Joseon.Gameplay.Data;
using UnityEngine;

namespace Joseon.Gameplay.Stage
{
    public readonly struct WarmthQuery
    {
        public readonly bool HasSource, IsWarming;
        public readonly Vector2 NearestPosition;
        public readonly float Distance;
        public WarmthQuery(bool hasSource, bool warming, Vector2 nearestPosition, float distance)
        { HasSource = hasSource; IsWarming = warming; NearestPosition = nearestPosition; Distance = distance; }
    }

    public sealed class StageWarmthMap
    {
        private readonly StageEnvironmentData environment;
        private readonly StageTraversalMap traversal;
        public StageWarmthMap(StageEnvironmentData environment, StageTraversalMap traversal)
        { this.environment = environment; this.traversal = traversal; }
        public WarmthQuery Query(Vector2 player)
        {
            var sources = environment == null ? null : environment.WarmthSources;
            var nearest = Vector2.zero; var distanceSquared = float.PositiveInfinity; var warming = false;
            if (sources == null || !environment.HasColdExposure) return new WarmthQuery(false, false, nearest, float.PositiveInfinity);
            foreach (var source in sources)
            {
                var position = NearestCopy(source.Center, player); var squared = (position - player).sqrMagnitude;
                if (squared < distanceSquared) { nearest = position; distanceSquared = squared; }
                if (source.Radius > 0f && squared <= source.Radius * source.Radius &&
                    (traversal == null || traversal.HasClearLine(player, position, .08f))) warming = true;
            }
            // Multiple torches never multiply the warming rate.
            return new WarmthQuery(sources.Length > 0, warming, nearest, Mathf.Sqrt(distanceSquared));
        }
        private Vector2 NearestCopy(Vector2 center, Vector2 player) => !environment.IsRepeating ? center :
            center + StageTraversalMap.ChunkCenter(StageTraversalMap.ChunkAt(player - center));
        public void CopyNearbySources(Vector2 player, List<Vector2> destination, float distance = 24f)
        {
            destination.Clear();
            if (environment == null || !environment.HasColdExposure || environment.WarmthSources == null) return;
            var origin = environment.IsRepeating ? StageTraversalMap.ChunkAt(player) : Vector2Int.zero;
            var extent = environment.IsRepeating ? 1 : 0;
            for (var x = -extent; x <= extent; x++) for (var y = -extent; y <= extent; y++)
            {
                var offset = environment.IsRepeating ? StageTraversalMap.ChunkCenter(origin + new Vector2Int(x, y)) : Vector2.zero;
                foreach (var source in environment.WarmthSources)
                {
                    var position = source.Center + offset;
                    if ((player - position).sqrMagnitude <= distance * distance) destination.Add(position);
                }
            }
        }
    }
}
