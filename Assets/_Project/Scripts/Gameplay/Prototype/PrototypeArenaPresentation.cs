using UnityEngine;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Stage;

namespace Joseon.Gameplay.Prototype
{
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(CombatPrototypeController))]
    public sealed partial class PrototypeArenaPresentation : MonoBehaviour
    {
        public const float HalfSize = 24f;
        public int GridLineCount { get; private set; }
        public int BoundaryMarkerCount { get; private set; }

        public int SceneryCount { get; private set; }
        public StageEnvironmentData Environment { get; private set; }
        public Transform EnvironmentRoot { get; private set; }
        public int ChunkCount => chunks == null ? 0 : chunks.Length;
        public int PerChunkSceneryCount { get; private set; }
        public int PerChunkWarmthSourceCount { get; private set; }
        public int ChunkRelocations { get; private set; }
        public double BuildMilliseconds { get; private set; }
        private Transform tileRoot;
        private Transform[] chunks;
        private Vector2Int lastCenter;
        private bool positioned;
        private Transform target;
        private Color ground, path, roof, accent;
        private System.Collections.IEnumerator Start()
        {
            var controller = GetComponent<CombatPrototypeController>();
            while (controller.IsPreparingCombat) yield return null;
            Build(controller.Environment);
            if (controller.PlayerProgression != null) target = controller.PlayerProgression.transform;
        }
        private void LateUpdate() { if (target != null) UpdateVisibleChunks(target.position); }

        public void Build(StageEnvironmentData data)
        {
            var setup = PrepareTerrain(data);
            while (setup.MoveNext()) { }
        }

        internal System.Collections.IEnumerator PrepareTerrain(StageEnvironmentData data)
        {
            if (EnvironmentRoot != null) yield break;
            var buildTimer = System.Diagnostics.Stopwatch.StartNew();
            Environment = data;
            ground = data == null ? new Color(0.18f, 0.23f, 0.17f) : data.GroundColor;
            path = data == null ? new Color(0.32f, 0.29f, 0.21f) : data.PathColor;
            roof = data == null ? new Color(0.2f, 0.25f, 0.27f) : data.ArchitectureColor;
            accent = data == null ? new Color(0.55f, 0.18f, 0.14f) : data.AccentColor;
            var root = new GameObject("Temporary Stage Environment"); root.transform.SetParent(transform, false); EnvironmentRoot = root.transform;
            var tile = new GameObject("Reusable Terrain Chunk"); tile.transform.SetParent(root.transform, false); tileRoot = tile.transform;
            tile.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            var theme = data == null ? TemporaryEnvironmentTheme.RiversideField : data.Theme;
            var authored = data != null && data.HasAuthoredScenery;
            var groundTint = authored ? (theme == TemporaryEnvironmentTheme.WinterFort ? new Color(.87f, .9f, .94f) : new Color(.87f, .88f, .81f)) :
                theme == TemporaryEnvironmentTheme.WinterFort ? new Color(0.65f, 0.73f, 0.8f) : new Color(0.7f, 0.72f, 0.67f);
            var painting = data != null && !string.IsNullOrEmpty(data.GroundPainting) ? Resources.Load<Sprite>(data.GroundPainting) : null;
            if (painting != null)
            {
                var floor = new GameObject("Painted Battlefield"); floor.transform.SetParent(tileRoot, false);
                var renderer = floor.AddComponent<SpriteRenderer>();
                renderer.sprite = painting; renderer.sortingOrder = -40;
                paintedMaterial ??= new Material(Resources.Load<Shader>("Presentation/PaintedField")) { hideFlags = HideFlags.DontSave };
                renderer.sharedMaterial = paintedMaterial;
                renderer.color = theme == TemporaryEnvironmentTheme.NightCourtyard ? new Color(.76f, .81f, .88f) : Color.white;
                var extent = data.BackgroundBounds.size;
                floor.transform.localScale = new Vector3(extent.x / painting.bounds.size.x, extent.y / painting.bounds.size.y, 1);
                SceneryCount++;
            }
            else
            {
                var baseSprite = authored && (theme == TemporaryEnvironmentTheme.PalaceCourtyard || theme == TemporaryEnvironmentTheme.NightCourtyard)
                    ? ProductionArtCatalog.Material("Ground_Grass") : ProductionArtCatalog.Ground(theme);
                if (authored && theme == TemporaryEnvironmentTheme.NightCourtyard) groundTint = new Color(.45f, .58f, .66f);
                Textured("Generated Ground Material", baseSprite, Vector2.zero, Vector2.one * 48f, -40, groundTint);
            }
            if (theme == TemporaryEnvironmentTheme.NavalSea)
            {
                var water = tileRoot.Find("Generated Ground Material").GetComponent<SpriteRenderer>();
                water.GetComponent<TerrainPolishVisual>().enabled = false;
                water.sharedMaterial = NavalOceanMaterial(); water.SetPropertyBlock(null); water.color = Color.white;
            }
            else if (authored) BuildAuthoredScenery();
            else
            {
                BuildPaths(data == null ? TemporaryPathLayout.Crossroads : data.Layout);
                BuildTheme(data == null ? TemporaryEnvironmentTheme.RiversideField : data.Theme);
            }
            EntryTiming.Mark("terrain.floor");
            yield return null;
            var obstacles = StageObstacleLayout.Create(data);
            if (data != null) BuildGroundDetails(theme, data.DecorationSeed, obstacles);
            EntryTiming.Mark("terrain.details");
            yield return null;
            BuildObstacles(obstacles);
            EntryTiming.Mark("terrain.solids");
            yield return null;
            BuildWarmthSources();
            if (painting == null && (data == null || !data.IsRepeating))
            {
            var edge = Color.Lerp(path, accent, 0.25f);
            Rect("North Battlefield Edge", edge, new Vector2(0f, 20f), new Vector2(40f, 0.12f), -23);
            Rect("South Battlefield Edge", edge, new Vector2(0f, -20f), new Vector2(40f, 0.12f), -23);
            Rect("West Battlefield Edge", edge, new Vector2(-20f, 0f), new Vector2(0.12f, 40f), -23);
            Rect("East Battlefield Edge", edge, new Vector2(20f, 0f), new Vector2(0.12f, 40f), -23);
            BoundaryMarkerCount = 4;
            }
            if (!authored) foreach (var p in new[] { new Vector2(-18f, -17f), new Vector2(18f, -17f), new Vector2(-18f, 17f), new Vector2(18f, 17f) }) Flag(p);
            PerChunkSceneryCount = SceneryCount;
            var prepared = new Transform[data != null && data.IsRepeating ? 9 : 1];
            prepared[0] = tileRoot;
            for (var i = 1; i < prepared.Length; i++)
            {
                prepared[i] = Instantiate(tileRoot, EnvironmentRoot);
                // Explicit restore also supports editor previews/tests, where MonoBehaviour
                // OnEnable is not invoked for non-ExecuteAlways components.
                foreach (var polish in prepared[i].GetComponentsInChildren<TerrainPolishVisual>()) if (polish.enabled) polish.RestoreSettings();
                yield return null;
            }
            chunks = prepared;
            SceneryCount *= chunks.Length;
            UpdateVisibleChunks(Vector2.zero);
            buildTimer.Stop(); BuildMilliseconds = buildTimer.Elapsed.TotalMilliseconds;
        }

        public void UpdateVisibleChunks(Vector2 position)
        {
            if (chunks == null || chunks.Length == 1) return;
            var center = StageTraversalMap.ChunkAt(position);
            if (positioned && center == lastCenter) return;
            positioned = true; lastCenter = center;
            var moved = false;
            for (var x = center.x - 1; x <= center.x + 1; x++) for (var y = center.y - 1; y <= center.y + 1; y++)
            {
                var slot = StageTraversalMap.PositiveMod(x, 3) * 3 + StageTraversalMap.PositiveMod(y, 3);
                var destination = (Vector3)StageTraversalMap.ChunkCenter(new Vector2Int(x, y));
                if (chunks[slot].localPosition != destination) { chunks[slot].localPosition = destination; ChunkRelocations++; moved = true; }
            }
            if (moved) Physics2D.SyncTransforms();
        }

        private void BuildObstacles(StageObstacle[] obstacles)
        {
            int prominent=-1; float best=0;
            for(int k=0;k<obstacles.Length;k++){
                var b=obstacles[k];
                if(b.Kind is StageObstacleKind.Tree or StageObstacleKind.WaterBasin or StageObstacleKind.Granite or StageObstacleKind.NavalReef or StageObstacleKind.NavalIsland)continue;
                float score=b.Footprint.width*b.Footprint.height/(1+.025f*b.Footprint.center.sqrMagnitude);
                if(b.Landmark!=null)score+=100;
                if(score>best){prominent=k;best=score;}
            }
            for(int k=0;k<obstacles.Length;k++)
            {
                var obstacle=obstacles[k];
                var p = obstacle.Footprint.center; var size = obstacle.Footprint.size;
                if(k==prominent && Environment!=null && Environment.HasAuthoredScenery)
                {
                    var chapter=Environment.Theme;
                    bool lit=chapter is TemporaryEnvironmentTheme.NightCourtyard or TemporaryEnvironmentTheme.PalaceCourtyard;
                    for(int wing=-1;wing<=1;wing+=2)
                    {
                        var anchor=new Vector2(p.x+wing*size.x*.41f,obstacle.Footprint.yMin+.04f);
                        var detail=lit?"Lantern":chapter==TemporaryEnvironmentTheme.CharredVillage?"Rubble":"Banner";
                        var h=lit?1.75f:detail=="Rubble"?.45f:2.15f;
                        Art("District landmark "+detail,ProductionArtCatalog.Detail(detail),anchor+Vector2.up*(h*.5f),
                            new Vector2(Mathf.Min(size.x*.27f,.95f),h),-19,0,-h*.5f-.07f);
                        if(lit)Textured("Threshold glow",ProductionArtCatalog.Material("Road_Dirt"),anchor,
                            Vector2.one*2.2f,-28,new Color(1f,.72f,.32f,.24f),0,true,1);
                    }
                }
                if (obstacle.Landmark != null)
                {
                    var rect = obstacle.Landmark.rect;
                    var height = size.x * rect.height / rect.width;
                    var anchor = new Vector2(p.x, obstacle.Footprint.yMin + height * .5f);
                    Art("Solid " + obstacle.Kind, obstacle.Landmark, anchor, new Vector2(size.x, height), -22, 0, -height * .5f);
                }
                else if (obstacle.Kind == StageObstacleKind.NavalIsland || obstacle.Kind == StageObstacleKind.NavalReef)
                {
                    // Footprint covers the shore, not the tree canopy or rock height above it.
                    var extraHeight = obstacle.Kind == StageObstacleKind.NavalIsland ? 1.7f : .5f;
                    Art("Solid " + obstacle.Kind, NavalArtCatalog.Terrain(obstacle.Kind == StageObstacleKind.NavalIsland ? (p.x < 0 ? 0 : 1) : (p.y < 0 ? 2 : 3)),
                        p + Vector2.up * extraHeight * .5f, new Vector2(size.x, size.y + extraHeight), -22);
                }
                else if (obstacle.Kind == StageObstacleKind.WaterBasin)
                    Textured("Solid Coastal Inlet", ProductionArtCatalog.Material("Water"), p, size, -29, new Color(.66f, .8f, .87f), 0, true, .55f);
                else if ((int)obstacle.Kind >= (int)StageObstacleKind.ThatchedHouse) CampaignStructure(obstacle.Kind, p, size);
                else if (obstacle.Kind == StageObstacleKind.GatePier)
                    Art("Solid Gate Pier", ProductionArtCatalog.Environment("GatePier"), p, size, -23);
                else if (obstacle.Kind == StageObstacleKind.Tree) Tree(p);
                else if (obstacle.Kind == StageObstacleKind.Cart)
                {
                    if (Environment != null && Environment.HasAuthoredScenery)
                        Art("Supply Cart", ProductionArtCatalog.Environment("Cart"), p + Vector2.up * .375f,
                            new Vector2(size.x, size.y + .75f), -22, 0f, -(size.y + .75f) * .5f);
                    else Cart(p);
                }
                else if (obstacle.Kind == StageObstacleKind.Tent) Tent(p, size);
                else if (obstacle.Kind == StageObstacleKind.Wall)
                    Art("Solid Rampart", ProductionArtCatalog.Detail("Rampart"), p + Vector2.up * .35f,
                        new Vector2(size.y + .7f, size.x), -23, 90f, -(size.y + .7f) * .5f);
                else House(p, size, obstacle.Kind == StageObstacleKind.Ruin);
                if (obstacle.Kind != StageObstacleKind.NavalIsland && obstacle.Kind != StageObstacleKind.NavalReef &&
                    obstacle.Kind != StageObstacleKind.WaterBasin)
                {
                    var contact = new GameObject("Structure contact").AddComponent<SpriteRenderer>();
                    contact.transform.SetParent(tileRoot, false);
                    contact.transform.localPosition = new Vector2(p.x + .12f, obstacle.Footprint.yMin + .12f);
                    contact.sprite = Joseon.Gameplay.Weapons.WeaponEffectVisual.DiscSprite;
                    contact.transform.localScale = new Vector3(size.x * 1.12f / contact.sprite.bounds.size.x,
                        Mathf.Clamp(size.y * .55f, .38f, 1.35f) / contact.sprite.bounds.size.y, 1);
                    contact.color = Environment?.Theme==TemporaryEnvironmentTheme.WinterFort?
                        new Color(.12f,.22f,.35f,.27f):new Color(.095f,.064f,.042f,.34f);
                    contact.sortingOrder = -26;
                }
                var actor = new GameObject("Solid Building Footprint"); actor.transform.SetParent(tileRoot, false);
                actor.transform.localPosition = p;
                var collider = actor.AddComponent<BoxCollider2D>(); collider.size = size;
            }
        }

        private void BuildAuthoredScenery()
        {
            foreach (var surface in Environment.SurfacePlacements ?? System.Array.Empty<StageSurfacePlacement>())
            {
                if (surface.Kind == StageSurfaceKind.Road) Road(surface.Center, surface.Size, surface.Rotation);
                else
                {
                    var material = surface.Kind switch {
                        StageSurfaceKind.Dirt => "Road_Dirt", StageSurfaceKind.Grass => "Ground_Grass",
                        StageSurfaceKind.Paving => "Ground_Paving", StageSurfaceKind.Sand => "Ground_Sand",
                        StageSurfaceKind.Ash => "Ground_Ash", StageSurfaceKind.Snow => "Ground_Snow", _ => "Water" };
                    Textured("Authored Surface " + surface.Kind, ProductionArtCatalog.Material(material), surface.Center,
                        surface.Size, surface.Kind == StageSurfaceKind.Water ? -37 : -35, surface.Tint, surface.Rotation, true, 1f);
                }
            }
            if (Environment.SceneryPlacements == null) return;
            foreach (var scenery in Environment.SceneryPlacements)
            {
                var sprite = scenery.Kind switch {
                    StageSceneryKind.Banner => ProductionArtCatalog.Detail("Banner"),
                    StageSceneryKind.Lantern => ProductionArtCatalog.Detail("Lantern"),
                    StageSceneryKind.Boat => ProductionArtCatalog.Environment("Boat"),
                    StageSceneryKind.Jetty => ProductionArtCatalog.CampaignStructure("Jetty"),
                    StageSceneryKind.Rubble => ProductionArtCatalog.Detail("Rubble"),
                    _ => ProductionArtCatalog.Detail("Rock") };
                // Water patches are shallow/tidal ground, not invisible impassable terrain.
                // Jetty decks are walkable scenery; their posts are outside the movement lane.
                Art("Authored Scenery " + scenery.Kind, sprite, scenery.Center, scenery.Size, -22, scenery.Rotation);
                if (scenery.Kind == StageSceneryKind.Lantern && Environment.Theme == TemporaryEnvironmentTheme.NightCourtyard)
                    Textured("Lantern Light Pool", ProductionArtCatalog.Material("Road_Dirt"), scenery.Center + Vector2.down * .5f,
                        Vector2.one * 2.7f, -28, new Color(1f, .75f, .34f, .28f), 0f, true, 1f);
            }
        }
        private static Material navalOceanMaterial, paintedMaterial;
        private static Material NavalOceanMaterial()
        {
            if (navalOceanMaterial == null) navalOceanMaterial = new Material(Resources.Load<Shader>("NavalArt/NavalOcean"))
                { name = "Continuous world-space naval water", hideFlags = HideFlags.DontSave };
            return navalOceanMaterial;
        }

        private void BuildWarmthSources()
        {
            if (Environment == null || !Environment.HasColdExposure || Environment.WarmthSources == null) return;
            foreach (var source in Environment.WarmthSources)
            {
                var torch = new GameObject("Warming Torch"); torch.transform.SetParent(tileRoot, false);
                torch.transform.localPosition = source.Center;
                torch.AddComponent<WarmingTorchVisual>().Initialize(); SceneryCount += 3;
                var halo = new GameObject("Warmth radius glow"); halo.transform.SetParent(tileRoot, false);
                halo.transform.localPosition = source.Center;
                var renderer = halo.AddComponent<SpriteRenderer>(); renderer.sprite = Joseon.Gameplay.Weapons.WeaponEffectVisual.DiscSprite;
                renderer.sortingOrder = -28; renderer.color = new Color(1f, .64f, .25f, .055f);
                halo.transform.localScale = Vector3.one * (source.Radius * 2f); SceneryCount++;
                var ring = new GameObject("Warmth radius rim").AddComponent<LineRenderer>();
                ring.transform.SetParent(halo.transform, false); ring.useWorldSpace = false; ring.loop = true;
                ring.sharedMaterial = Joseon.Gameplay.Weapons.WeaponEffectVisual.LineMaterial;
                ring.sortingOrder = -27; ring.widthMultiplier = .025f; ring.positionCount = 40;
                ring.startColor = ring.endColor = new Color(1f, .68f, .3f, .16f);
                for (var i = 0; i < 40; i++)
                {
                    var angle = i * Mathf.PI * 2f / 40;
                    ring.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * .5f);
                }
                PerChunkWarmthSourceCount++;
            }
        }

        private void CampaignStructure(StageObstacleKind kind, Vector2 p, Vector2 size)
        {
            var height = kind switch {
                StageObstacleKind.Watchtower => size.y + 4.2f,
                StageObstacleKind.Hall => size.y + 2.9f,
                StageObstacleKind.ThatchedHouse or StageObstacleKind.Warehouse or StageObstacleKind.GuardHut => size.y + 2.1f,
                StageObstacleKind.CharredStorehouse => size.y + 1.5f,
                StageObstacleKind.Palisade or StageObstacleKind.CourtyardWall => size.y + 1.1f,
                _ => size.y + .6f };
            if ((kind == StageObstacleKind.Palisade || kind == StageObstacleKind.CourtyardWall) && size.y > size.x)
            {
                Art("Solid " + kind, ProductionArtCatalog.CampaignStructure(kind.ToString()), p,
                    new Vector2(size.y, size.x + 1.1f), -22, 90f, -size.y * .5f);
                return;
            }
            Art("Solid " + kind, ProductionArtCatalog.CampaignStructure(kind.ToString()),
                p + Vector2.up * ((height - size.y) * .5f), new Vector2(size.x, height), -22, 0f, -height * .5f);
        }

        private void BuildPaths(TemporaryPathLayout layout)
        {
            switch (layout)
            {
                case TemporaryPathLayout.Crossroads: Road(Vector2.zero, new Vector2(48f, 3.4f)); Road(Vector2.zero, new Vector2(3.4f, 48f)); break;
                case TemporaryPathLayout.DiagonalRoad: Road(Vector2.zero, new Vector2(48f, 4f), 32f); Road(new Vector2(0f, 8f), new Vector2(24f, 2.5f), -28f); break;
                case TemporaryPathLayout.SquareCourt:
                    Road(Vector2.zero, Vector2.one * 12f);
                    foreach (var y in new[] { -9f, 9f }) Road(new Vector2(0f, y), new Vector2(28f, 2.2f));
                    foreach (var x in new[] { -13f, 13f }) Road(new Vector2(x, 0f), new Vector2(2.2f, 20f)); break;
                case TemporaryPathLayout.TwinLanes: foreach (var x in new[] { -6f, 6f }) Road(new Vector2(x, 0f), new Vector2(3f, 48f)); Road(Vector2.zero, new Vector2(48f, 3f)); break;
                case TemporaryPathLayout.GateApproach: Road(Vector2.zero, new Vector2(5f, 48f)); Road(new Vector2(0f, 8f), new Vector2(28f, 4f)); Road(new Vector2(0f, -9f), new Vector2(18f, 7f)); break;
            }
            // Subtle continuous links at tile seams even for non-crossroad layouts.
            Road(new Vector2(0f, 23f), new Vector2(3.4f, 2f)); Road(new Vector2(0f, -23f), new Vector2(3.4f, 2f));
            Road(new Vector2(-23f, 0f), new Vector2(2f, 3.4f)); Road(new Vector2(23f, 0f), new Vector2(2f, 3.4f));
        }

        private void BuildTheme(TemporaryEnvironmentTheme theme)
        {
            switch (theme)
            {
                case TemporaryEnvironmentTheme.RiversideField:
                    Water(new Vector2(-22f, 0f), new Vector2(4f, 48f));
                    for (var i = 0; i < 5; i++) Rock(new Vector2(-17f, -14f + i * 7f));
                    Gate(new Vector2(0f, 21f), false); break;
                case TemporaryEnvironmentTheme.PalaceCourtyard:
                case TemporaryEnvironmentTheme.NightCourtyard:
                    Gate(new Vector2(0f, 21f), true);
                    for (var i = -1; i <= 1; i += 2) Lantern(new Vector2(i * 16f, 14f), theme == TemporaryEnvironmentTheme.NightCourtyard); break;
                case TemporaryEnvironmentTheme.CoastalCamp:
                    Water(new Vector2(22f, 0f), new Vector2(4f, 48f));
                    for (var i = 0; i < 3; i++) Boat(new Vector2(22f, -13f + i * 13f));
                    Gate(new Vector2(0f, 21f), false); break;
                case TemporaryEnvironmentTheme.CharredVillage:
                    for (var i = 0; i < 6; i++) Art("Charred Rubble (Scenery Only)", ProductionArtCatalog.Detail("Rubble"), new Vector2(-14f + i * 5.5f, 21f), new Vector2(1.8f, 1.1f), -22);
                    Gate(new Vector2(0f, 21f), false); break;
                case TemporaryEnvironmentTheme.WinterFort:
                    if (Environment == null || !Environment.IsRepeating)
                    {
                    for (var x = -20; x <= 20; x += 4)
                    {
                        Art("Outer Frost Wall", ProductionArtCatalog.Detail("Rampart"), new Vector2(x, 22f), new Vector2(1.8f, 4f), -25, 90f);
                        Art("West Frost Wall", ProductionArtCatalog.Detail("Rampart"), new Vector2(-22f, x), new Vector2(1.8f, 4f), -25);
                        Art("East Frost Wall", ProductionArtCatalog.Detail("Rampart"), new Vector2(22f, x), new Vector2(1.8f, 4f), -25);
                    }
                    }
                    else
                    {
                        foreach (var x in new[] { -21f, 21f }) foreach (var y in new[] { -13f, 13f })
                            Art("Open Ruined Rampart", ProductionArtCatalog.Detail("Rampart"), new Vector2(x, y), new Vector2(1f, 7f), -25);
                    }
                    Gate(new Vector2(0f, 21f), false);
                    break;
            }
        }
        private void Road(Vector2 p, Vector2 size, float rotation = 0f)
        {
            var theme = Environment == null ? TemporaryEnvironmentTheme.RiversideField : Environment.Theme;
            var material = theme == TemporaryEnvironmentTheme.PalaceCourtyard || theme == TemporaryEnvironmentTheme.NightCourtyard
                ? Environment != null && Environment.HasAuthoredScenery ? ProductionArtCatalog.Material("Ground_Paving") : ProductionArtCatalog.Ground(theme)
                : ProductionArtCatalog.Material("Road_Dirt");
            var tint = theme == TemporaryEnvironmentTheme.WinterFort ? new Color(0.55f, 0.64f, 0.72f) : theme == TemporaryEnvironmentTheme.NightCourtyard
                ? new Color(0.75f, 0.78f, 0.76f) : theme == TemporaryEnvironmentTheme.CharredVillage ? new Color(0.48f, 0.45f, 0.41f) : new Color(0.7f, 0.68f, 0.6f);
            if (Environment != null && Environment.HasAuthoredScenery && theme == TemporaryEnvironmentTheme.NightCourtyard) tint = new Color(.6f, .68f, .73f);
            Textured("Generated Road Material", material, p, size, -30, tint, rotation, true);
        }
        private void Water(Vector2 p, Vector2 size)
        {
            Textured("Outer Water (Scenery Only)", ProductionArtCatalog.Material("Water"), p, size, -29, new Color(0.65f, 0.72f, 0.78f), 0f, true);
        }
        private void Flag(Vector2 p) => Art("Muster Banner", ProductionArtCatalog.Detail("Banner"), p + Vector2.up * 0.5f, new Vector2(0.85f, 1.9f), -16);
        private void House(Vector2 p, Vector2 size, bool ruined)
        {
            var palace = Environment != null && !Environment.HasAuthoredScenery && (Environment.Theme == TemporaryEnvironmentTheme.PalaceCourtyard || Environment.Theme == TemporaryEnvironmentTheme.NightCourtyard);
            var height = size.y + 1.7f;
            Art("Generated Building", ProductionArtCatalog.Environment(ruined ? "Ruin" : palace ? "Palace" : "House"), p + Vector2.up * .85f, new Vector2(size.x, height), -20, 0f, -height * .5f);
        }
        private void Gate(Vector2 p, bool tiled)
        {
            Road(p + Vector2.down, new Vector2(7f, 1.2f));
            Art("Passable Gate Roof", ProductionArtCatalog.Environment("GateRoof"), p + Vector2.up * 1.2f, new Vector2(11f, 2.6f), -22, 0f, -2.45f);
            Flag(p + new Vector2(-6f, -1f)); Flag(p + new Vector2(6f, -1f));
        }
        private void Tree(Vector2 p)
        {
            var sprite = Environment != null && Environment.Theme == TemporaryEnvironmentTheme.WinterFort ? ProductionArtCatalog.Detail("WinterTree") : ProductionArtCatalog.Environment("Tree");
            Art("Generated Tree", sprite, p + Vector2.up * 1.375f, new Vector2(2.5f, 3.2f), -21, 0f, -1.6f);
        }
        private void Rock(Vector2 p) => Art("Generated Stone", ProductionArtCatalog.Detail("Rock"), p, new Vector2(1.6f, 0.9f), -22);
        private void Tent(Vector2 p, Vector2 size) => Art("Generated Camp Tent", ProductionArtCatalog.Environment("Tent"), p + Vector2.up * .65f, new Vector2(size.x, size.y + 1.3f), -22, 0f, -(size.y + 1.3f) * .5f);
        private void Boat(Vector2 p) => Art("Moored Boat", ProductionArtCatalog.Environment("Boat"), p, new Vector2(1.7f, 5f), -22);
        private void Cart(Vector2 p) => Art("Supply Cart", ProductionArtCatalog.Environment("Cart"), p + Vector2.up * .375f, new Vector2(2.2f, 1.6f), -22, 0f, -.8f);
        private void Lantern(Vector2 p, bool glow) => Art("Generated Lantern", ProductionArtCatalog.Detail("Lantern"), p + Vector2.up * 0.4f, new Vector2(0.75f, 1.7f), -19);
        private void Art(string name, Sprite sprite, Vector2 p, Vector2 size, int order, float rotation = 0f, float? footOffset = null)
        {
            if (sprite == null) { Rect(name, roof, p, size, order, rotation); return; }
            var actor = new GameObject(name); actor.transform.SetParent(tileRoot, false); actor.transform.localPosition = p;
            actor.transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
            var renderer = actor.AddComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.sortingOrder = order;
            WorldInkMaterial.Apply(renderer);
            renderer.color = Environment != null && Environment.Theme == TemporaryEnvironmentTheme.NightCourtyard ? new Color(0.58f, 0.66f, 0.78f) : Color.white;
            actor.transform.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1f); SceneryCount++;
            SpriteDepthVisual.Configure(actor, footOffset ?? -size.y * .5f, true);
        }
        private void Textured(string name, Sprite sprite, Vector2 p, Vector2 size, int order, Color tint, float rotation = 0f, bool feather = false, float organic = 0f)
        {
            if (sprite == null) { Rect(name, ground, p, size, order, rotation); return; }
            var actor = new GameObject(name); actor.transform.SetParent(tileRoot, false); actor.transform.localPosition = p;
            actor.transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
            // One full rectangle; the shader repeats the atlas cell every four world units.
            var scaleX = size.x / sprite.bounds.size.x; var scaleY = size.y / sprite.bounds.size.y;
            actor.transform.localScale = new Vector3(scaleX, scaleY, 1f);
            var renderer = actor.AddComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.sortingOrder = order;
            renderer.color = tint; renderer.drawMode = SpriteDrawMode.Simple;
            renderer.size = new Vector2(size.x / scaleX, size.y / scaleY); TerrainPolishVisual.Apply(renderer, size, feather, organic); SceneryCount++;
        }
        private GameObject Rect(string name, Color color, Vector2 p, Vector2 size, int order, float rotation = 0f)
        {
            var actor = new GameObject(name); actor.transform.SetParent(tileRoot, false); actor.transform.localPosition = p; actor.transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
            actor.AddComponent<SpriteRenderer>(); actor.AddComponent<PrototypeVisual>().Initialize(color, size, order); SceneryCount++; return actor;
        }
    }
}
