using Joseon.Gameplay.Data;
using UnityEngine;
using System.Collections.Generic;

namespace Joseon.Gameplay.Stage
{
    public enum StageObstacleKind { House, Tent, Ruin, Wall, GatePier, Tree, Cart,
        ThatchedHouse, Warehouse, Palisade, Watchtower, CourtyardWall, Hall, Well, SupplyStack,
        CharredStorehouse, Granite, GuardHut, WaterBasin, NavalIsland, NavalReef }
    public readonly struct StageObstacle
    {
        public Rect Footprint { get; }
        public StageObstacleKind Kind { get; }
        public Sprite Landmark { get; }
        public StageObstacle(Vector2 center, Vector2 size, StageObstacleKind kind, Sprite landmark = null)
        { Footprint = new Rect(center - size * 0.5f, size); Kind = kind; Landmark = landmark; }
    }

    // One shared source for rendering, colliders, spawning, and pathfinding.
    // Buildings stay away from the spawn pad, tile seams, and connecting axial lanes.
    public static class StageObstacleLayout
    {
        public static StageObstacle[] Create(StageEnvironmentData data)
        {
            if (data != null && data.ObstaclePlacements != null && data.ObstaclePlacements.Length > 0)
            {
                var result = new StageObstacle[data.ObstaclePlacements.Length];
                for (var i = 0; i < result.Length; i++) result[i] = data.ObstaclePlacements[i].ToObstacle();
                return result;
            }
            var theme = data == null ? TemporaryEnvironmentTheme.RiversideField : data.Theme;
            var variant = data == null ? 0 : (int)data.Layout;
            var offset = (variant % 3 - 1) * 1.5f;
            var kind = theme == TemporaryEnvironmentTheme.CoastalCamp ? StageObstacleKind.Tent :
                theme == TemporaryEnvironmentTheme.CharredVillage ? StageObstacleKind.Ruin : StageObstacleKind.House;
            var width = theme == TemporaryEnvironmentTheme.PalaceCourtyard || theme == TemporaryEnvironmentTheme.NightCourtyard ? 5.5f : 4.5f;
            var obstacles = new List<StageObstacle>
            {
                new StageObstacle(new Vector2(-9f, 9f + offset), new Vector2(width, 1.8f), kind),
                new StageObstacle(new Vector2(10f, -9f - offset), new Vector2(width, 1.8f), kind),
                new StageObstacle(new Vector2(12f, 12f - offset), new Vector2(4f, 1.6f), kind),
                new StageObstacle(new Vector2(-13f, -12f + offset), new Vector2(4f, 1.6f), kind),
                new StageObstacle(new Vector2(-4f, 21f), new Vector2(2.5f, 2.5f), StageObstacleKind.GatePier),
                new StageObstacle(new Vector2(4f, 21f), new Vector2(2.5f, 2.5f), StageObstacleKind.GatePier)
            };
            if (theme == TemporaryEnvironmentTheme.RiversideField)
            {
                for (var i = 0; i < 5; i++) Tree(obstacles, new Vector2(17f + i % 2 * 3f, i == 2 ? 3f : -14f + i * 7f));
                Cart(obstacles, new Vector2(16f, -19f));
            }
            else if (theme == TemporaryEnvironmentTheme.PalaceCourtyard || theme == TemporaryEnvironmentTheme.NightCourtyard)
            { Tree(obstacles, new Vector2(-18f, -3f)); Tree(obstacles, new Vector2(18f, -3f)); }
            else if (theme == TemporaryEnvironmentTheme.CoastalCamp) Cart(obstacles, new Vector2(-16f, 19f));
            else if (theme == TemporaryEnvironmentTheme.CharredVillage) Cart(obstacles, new Vector2(-15f, -20f));
            else if (theme == TemporaryEnvironmentTheme.WinterFort)
                for (var i = 0; i < 4; i++) Tree(obstacles, new Vector2(i % 2 == 0 ? -18f : 18f, -8f + i * 5f));
            return obstacles.ToArray();
        }
        private static void Tree(List<StageObstacle> obstacles, Vector2 point) => obstacles.Add(new StageObstacle(point, new Vector2(.5f, .45f), StageObstacleKind.Tree));
        private static void Cart(List<StageObstacle> obstacles, Vector2 point) => obstacles.Add(new StageObstacle(point, new Vector2(1.8f, .85f), StageObstacleKind.Cart));
    }
}
