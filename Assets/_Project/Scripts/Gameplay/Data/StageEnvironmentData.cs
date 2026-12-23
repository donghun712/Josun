using Joseon.Core.Content;
using Joseon.Gameplay.Stage;
using System;
using UnityEngine;

namespace Joseon.Gameplay.Data
{
    public enum TemporaryEnvironmentTheme { RiversideField, PalaceCourtyard, NightCourtyard, CoastalCamp, CharredVillage, WinterFort, NavalSea }
    public enum TemporaryPathLayout { Crossroads, DiagonalRoad, SquareCourt, TwinLanes, GateApproach }
    public enum StageWorldMode { BoundedArena, RepeatingTerrain }
    public enum StageWeatherKind { None, Rain, Snow }
    public enum StageSurfaceKind { Road, Dirt, Grass, Paving, Sand, Ash, Snow, Water }
    public enum StageSceneryKind { Banner, Lantern, Boat, Jetty, Rubble, Rock }
    [Serializable]
    public struct StageWarmthSourcePlacement
    {
        [SerializeField] private Vector2 center;
        [SerializeField, Min(.1f)] private float radius;
        public Vector2 Center => center;
        public float Radius => radius;
        public StageWarmthSourcePlacement(Vector2 center, float radius)
        { this.center = center; this.radius = radius; }
    }
    [Serializable]
    public struct StageSurfacePlacement
    {
        [SerializeField] private Vector2 center, size;
        [SerializeField] private StageSurfaceKind kind;
        [SerializeField] private float rotation;
        [SerializeField] private Color tint;
        public Vector2 Center => center;
        public Vector2 Size => size;
        public StageSurfaceKind Kind => kind;
        public float Rotation => rotation;
        public Color Tint => tint;
        public StageSurfacePlacement(Vector2 center, Vector2 size, StageSurfaceKind kind, float rotation, Color tint)
        { this.center = center; this.size = size; this.kind = kind; this.rotation = rotation; this.tint = tint; }
    }
    [Serializable]
    public struct StageSceneryPlacement
    {
        [SerializeField] private Vector2 center, size;
        [SerializeField] private StageSceneryKind kind;
        [SerializeField] private float rotation;
        public Vector2 Center => center;
        public Vector2 Size => size;
        public StageSceneryKind Kind => kind;
        public float Rotation => rotation;
        public StageSceneryPlacement(Vector2 center, Vector2 size, StageSceneryKind kind, float rotation = 0f)
        { this.center = center; this.size = size; this.kind = kind; this.rotation = rotation; }
    }
    [Serializable]
    public struct StageObstaclePlacement
    {
        [SerializeField] private Vector2 center;
        [SerializeField] private Vector2 size;
        [SerializeField] private StageObstacleKind kind;
        [SerializeField, Tooltip("Optional painted landmark fitted to this footprint.")] private Sprite landmark;
        public StageObstaclePlacement(Vector2 center, Vector2 size, StageObstacleKind kind)
        { this.center = center; this.size = size; this.kind = kind; landmark = null; }
        public StageObstacle ToObstacle() => new StageObstacle(center, size, kind, landmark);
    }
    [CreateAssetMenu(menuName = "Joseon/Temporary Stage Environment", fileName = "Environment_")]
    public sealed class StageEnvironmentData : ContentDefinition
    {
        [SerializeField] private TemporaryEnvironmentTheme theme;
        [SerializeField] private TemporaryPathLayout layout;
        [SerializeField] private int decorationSeed = 1;
        [SerializeField] private StageWorldMode worldMode;
        [SerializeField] private StageObstaclePlacement[] obstaclePlacements;
        [SerializeField] private string mapIdentity;
        [SerializeField, Tooltip("Resources path for a single painted battlefield. Surface placements can add local details.")] private string groundPainting;
        [SerializeField] private StageSurfacePlacement[] surfacePlacements;
        [SerializeField] private StageSceneryPlacement[] sceneryPlacements;
        [SerializeField] private StageWeatherKind weather;
        [SerializeField] private ColdExposureSettings coldExposure;
        [SerializeField] private StageWarmthSourcePlacement[] warmthSources;
        [SerializeField] private Color groundColor = new Color(0.18f, 0.23f, 0.17f);
        [SerializeField] private Color pathColor = new Color(0.32f, 0.29f, 0.21f);
        [SerializeField] private Color architectureColor = new Color(0.2f, 0.25f, 0.27f);
        [SerializeField] private Color accentColor = new Color(0.55f, 0.18f, 0.14f);
        public TemporaryEnvironmentTheme Theme => theme;
        public TemporaryPathLayout Layout => layout;
        public int DecorationSeed => decorationSeed;
        public StageWorldMode WorldMode => worldMode;
        public bool IsRepeating => worldMode == StageWorldMode.RepeatingTerrain;
        public StageObstaclePlacement[] ObstaclePlacements => obstaclePlacements;
        public string MapIdentity => mapIdentity;
        public string GroundPainting => groundPainting;
        public StageSurfacePlacement[] SurfacePlacements => surfacePlacements;
        public StageSceneryPlacement[] SceneryPlacements => sceneryPlacements;
        public StageWeatherKind Weather => weather;
        public ColdExposureSettings ColdExposure => coldExposure;
        public StageWarmthSourcePlacement[] WarmthSources => warmthSources;
        public bool HasColdExposure => (weather == StageWeatherKind.Rain || weather == StageWeatherKind.Snow) && coldExposure.IsValid;
        // Tutorial and sandbox maps may still use the procedural terrain layout.
        public bool HasAuthoredScenery => !string.IsNullOrEmpty(groundPainting) || surfacePlacements != null && surfacePlacements.Length > 0;
        public const float TileSize = 48f;
        public Color GroundColor => groundColor;
        public Color PathColor => pathColor;
        public Color ArchitectureColor => architectureColor;
        public Color AccentColor => accentColor;
        public bool IsConfigured => !Id.IsEmpty && groundColor.a > 0f && pathColor.a > 0f &&
            (weather == StageWeatherKind.None || HasColdExposure && warmthSources != null && warmthSources.Length > 0);
        public Rect BattlefieldBounds => new Rect(-20f, -20f, 40f, 40f);
        public Rect PlayerBounds => new Rect(-19.4f, -19.4f, 38.8f, 38.8f);
        public Rect BackgroundBounds => new Rect(-24f, -24f, 48f, 48f);
    }
}
