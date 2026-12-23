using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public static class NavalArtCatalog
    {
        public const string Root = "NavalArt/";
        public static readonly string[] IconIds = { "weapon.naval.cannon", "weapon.naval.archers", "weapon.naval.scatter", "weapon.naval.flame",
            "passive.naval.hull", "passive.naval.firepower", "passive.naval.reload", "passive.naval.oars", "passive.naval.range",
            "ship.panok", "ship.turtle", "hero.yisunsin" };
        private static readonly Dictionary<(string atlas, int index), Sprite> cache = new Dictionary<(string atlas, int index), Sprite>();
        private static readonly Dictionary<string, Sprite> baselineCache = new Dictionary<string, Sprite>();
        [System.Serializable] public sealed class CellMetrics
        {
            public Rect rect;
            public float area;
            public Vector3 center, size;
        }
        [System.Serializable] public sealed class AtlasMetrics
        {
            public string name;
            public int width, height, columns, rows;
            public CellMetrics[] cells;
        }
        [System.Serializable] public sealed class MetricsFile { public AtlasMetrics[] atlases; }
        private static MetricsFile metrics;
        private static readonly Dictionary<Sprite, ShipProjection> projections = new Dictionary<Sprite, ShipProjection>();
        public readonly struct ShipProjection
        {
            public readonly float Area;
            public readonly Bounds Bounds;
            public ShipProjection(float area, Bounds bounds) { Area = area; Bounds = bounds; }
        }
        public static void Prewarm()
        {
            for (var i = 0; i < 4; i++) { Projection(Hull(false, i)); Projection(Hull(true, i)); Projection(EnemyHull(false, i)); Projection(EnemyHull(true, i)); Terrain(i); }
            foreach (var id in IconIds) Icon(id);
#if !UNITY_EDITOR
            // Keep the small sprite descriptors and GPU copies across scene changes.
            ReleaseIconPixels(Hull(false, 0));
            ReleaseIconPixels(Icon(IconIds[0]));
            ReleaseSourcePixels(EnemyHull(false, 0));
            ReleaseSourcePixels(Terrain(0));
#endif
        }
        private static void ReleaseIconPixels(Sprite sheet)
        {
            // Panokseon and turtle icons come directly from the hull sheet.
            if (sheet != null && sheet.texture.format == TextureFormat.RGBA32 &&
                (SystemInfo.copyTextureSupport & UnityEngine.Rendering.CopyTextureSupport.Basic) != 0)
                ReleaseSourcePixels(sheet);
        }
        private static void ReleaseSourcePixels(Sprite sample)
        {
            if (sample != null && sample.texture.isReadable) sample.texture.Apply(false, true);
        }
        public static ResourceRequest[] LoadSheetsAsync() => new[] {
            Resources.LoadAsync<Texture2D>(Root + "Ships_v1"), Resources.LoadAsync<Texture2D>(Root + "EnemyShips_v3"),
            Resources.LoadAsync<Texture2D>(Root + "SeaTerrain_v2"), Resources.LoadAsync<Texture2D>(Root + "Icons_v2")
        };
        public static Sprite Hull(bool turtle, int direction) => Cell("Ships_v1", 4, 2, (turtle ? 4 : 0) + direction);
        public static Sprite EnemyHull(bool commander, int direction) => Cell("EnemyShips_v3", 4, 2, (commander ? 4 : 0) + direction);
        // Match projected hull coverage, not the longest image edge. Sparse pennants/masts
        // must not shrink the boat, and width/height are never stretched independently.
        public static ShipProjection Projection(Sprite sprite)
        {
            if (sprite == null) return new ShipProjection(1, new Bounds(Vector3.zero, Vector3.one));
            if (projections.TryGetValue(sprite, out var result)) return result;
            result = MeasureProjection(sprite, Player.CosmeticAtlasComposer.ReadPixels(sprite.texture), sprite.texture.width);
            projections[sprite] = result;
            return result;
        }
        private static ShipProjection MeasureProjection(Sprite sprite, Color32[] pixels, int stride)
        {
            var rect = sprite.rect; var w = (int)rect.width; var h = (int)rect.height;
            var rowCounts = new int[h]; var maxRow = 0;
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++) if (pixels[((int)rect.y + y) * stride + (int)rect.x + x].a >= 128) rowCounts[y]++;
                maxRow = Mathf.Max(maxRow, rowCounts[y]);
            }
            var threshold = Mathf.Max(1, Mathf.CeilToInt(maxRow * .25f));
            var minX = w; var maxX = -1; var minY = h; var maxY = -1; var count = 0;
            for (var y = 0; y < h; y++)
            {
                if (rowCounts[y] < threshold) continue;
                for (var x = 0; x < w; x++)
                {
                    if (pixels[((int)rect.y + y) * stride + (int)rect.x + x].a < 128) continue;
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); count++;
                }
            }
            if (count == 0) return new ShipProjection(1, sprite.bounds);
            var ppu = sprite.pixelsPerUnit;
            var center = new Vector3(((minX + maxX + 1) * .5f - sprite.pivot.x) / ppu, ((minY + maxY + 1) * .5f - sprite.pivot.y) / ppu);
            return new ShipProjection(count / (ppu * ppu), new Bounds(center, new Vector3((maxX - minX + 1) / ppu, (maxY - minY + 1) / ppu)));
        }
        public static float HullScale(bool enemy, bool commander, bool turtle, int direction, float length)
        {
            var sprite = enemy ? EnemyHull(commander, direction) : Hull(turtle, direction);
            var right = enemy ? EnemyHull(commander, 1) : Hull(turtle, 1);
            var left = enemy ? EnemyHull(commander, 3) : Hull(turtle, 3);
            var referenceArea = (Projection(right).Area + Projection(left).Area) * .5f;
            return Mathf.Max(.1f, length) * Mathf.Sqrt(referenceArea / Projection(sprite).Area);
        }
        public static Sprite Icon(string id)
        { if (id == "ship.panok") return Hull(false, 1); if (id == "ship.turtle") return Hull(true, 1);
            var index = System.Array.IndexOf(IconIds, id); return index < 0 ? null : Cell("Icons_v2", 4, 3, index); }
        public static Sprite Terrain(int index) => Cell("SeaTerrain_v2", 2, 2, index);
        public static Sprite Cell(string atlas, int columns, int rows, int index)
        {
            var key = (atlas, index); string legacyKey = null; Sprite result;
            if (QualityPresentationStyle.Baseline)
            { legacyKey = atlas + "/" + index; if (baselineCache.TryGetValue(legacyKey, out result)) return result; }
            else if (cache.TryGetValue(key, out result)) return result;
            var texture = Resources.Load<Texture2D>(Root + atlas);
            if (texture == null) return null;
            if (metrics == null)
            {
                var file = Resources.Load<TextAsset>(Root + "CellMetrics");
                metrics = file == null ? new MetricsFile() : JsonUtility.FromJson<MetricsFile>(file.text);
            }
            CellMetrics baked = null;
            if (metrics.atlases != null)
                foreach (var sheet in metrics.atlases)
                    if (sheet.name == atlas && sheet.width == texture.width && sheet.height == texture.height &&
                        sheet.columns == columns && sheet.rows == rows && index >= 0 && index < sheet.cells.Length)
                    { baked = sheet.cells[index]; break; }
            var rect = baked != null ? baked.rect : MeasureCell(atlas, columns, rows, index, texture, Player.CosmeticAtlasComposer.ReadPixels(texture));
            if (rect.width <= 0 || rect.height <= 0) return null;
            result = MakeSprite(texture, rect);
            result.name = atlas + "/" + index;
            if (baked != null && baked.area > 0)
                projections[result] = new ShipProjection(baked.area, new Bounds(baked.center, baked.size));
            if (QualityPresentationStyle.Baseline) baselineCache[legacyKey] = result; else cache[key] = result;
            return result;
        }
        private static Sprite MakeSprite(Texture2D texture, Rect rect) =>
            Sprite.Create(texture, rect, Vector2.one * .5f, Mathf.Max(rect.width, rect.height), 0, SpriteMeshType.FullRect);

#if UNITY_EDITOR
        public static AtlasMetrics BakeAtlas(string atlas, int columns, int rows, bool hulls)
        {
            var texture = Resources.Load<Texture2D>(Root + atlas);
            var pixels = texture.GetPixels32();
            var sheet = new AtlasMetrics { name = atlas, width = texture.width, height = texture.height,
                columns = columns, rows = rows, cells = new CellMetrics[columns * rows] };
            for (var i = 0; i < sheet.cells.Length; i++)
            {
                var cell = new CellMetrics { rect = MeasureCell(atlas, columns, rows, i, texture, pixels) };
                if (hulls && cell.rect.width > 0)
                {
                    var sprite = MakeSprite(texture, cell.rect);
                    try
                    {
                        var projection = MeasureProjection(sprite, pixels, texture.width);
                        cell.area = projection.Area; cell.center = projection.Bounds.center; cell.size = projection.Bounds.size;
                    }
                    finally { Object.DestroyImmediate(sprite); }
                }
                sheet.cells[i] = cell;
            }
            return sheet;
        }
#endif
        private static Rect MeasureCell(string atlas, int columns, int rows, int index, Texture2D texture, Color32[] pixels)
        {
            var stride = texture.width;
            var w = texture.width / columns; var h = texture.height / rows;
            var rect = new Rect(index % columns * w, texture.height - (index / columns + 1) * h, w, h);
            if (atlas == "Icons_v2")
            {
                // The supplied sheet is not an exact grid: cannonballs cross row 1 and
                // Yi Sun-sin's helmet starts above row 3. Slice the authored objects, not
                // the equal grid cells, to retain the helmet and exclude adjacent debris.
                var authored = new[] {
                    new Rect(0, 0, 355, 380), new Rect(380, 0, 340, 380),
                    new Rect(740, 0, 340, 390), new Rect(1090, 0, 358, 385),
                    new Rect(0, 395, 355, 310), new Rect(380, 400, 350, 305),
                    new Rect(750, 400, 330, 295), new Rect(1110, 395, 338, 300),
                    new Rect(0, 790, 380, 195), new Rect(365, 810, 365, 276),
                    new Rect(745, 695, 365, 391), new Rect(1115, 685, 333, 401)
                }[index];
                rect = new Rect(Mathf.RoundToInt(authored.x / 1448f * texture.width),
                    Mathf.RoundToInt((1086f - authored.yMax) / 1086f * texture.height),
                    Mathf.RoundToInt(authored.width / 1448f * texture.width), Mathf.RoundToInt(authored.height / 1086f * texture.height));
                w = (int)rect.width; h = (int)rect.height;
            }
            // Importers keep these small atlases readable. Trim each cell independently, preserving alpha.
            var minX = w; var minY = h; var maxX = -1; var maxY = -1;
            // Reject narrow cross-cell spill from generated atlas edges. This is sprite slicing,
            // not rewriting the reference art. Fore/aft hulls have very generous central margins.
            var edge = atlas == "Ships_v1" || atlas.StartsWith("EnemyShips_") ? 12 : 0;
            for (var y = edge; y < h - edge; y++) for (var x = edge; x < w - edge; x++)
                if (pixels[((int)rect.y + y) * stride + (int)rect.x + x].a > 16)
                { minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y); maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y); }
            if (maxX < minX) return Rect.zero;
            if (atlas == "Ships_v1" || atlas.StartsWith("EnemyShips_") || atlas == "Icons_v2" && index == 11)
                MainShipBounds(pixels, texture.width, (int)rect.x, (int)rect.y, w, h, edge, ref minX, ref minY, ref maxX, ref maxY);
            return new Rect(rect.x + minX, rect.y + minY, maxX - minX + 1, maxY - minY + 1);
        }
        // Slicing only: ignore a detached neighboring-cell fragment instead of including it
        // in the crop/scale. Keep the largest connected hull plus its attached fittings.
        private static void MainShipBounds(Color32[] pixels, int stride, int originX, int originY, int w, int h, int edge,
            ref int minX, ref int minY, ref int maxX, ref int maxY)
        {
            var visited = new bool[w * h]; var queue = new int[w * h]; var largest = 0;
            for (var y = edge; y < h - edge; y++) for (var x = edge; x < w - edge; x++)
            {
                var start = y * w + x;
                if (visited[start] || pixels[(originY + y) * stride + originX + x].a <= 16) continue;
                var read = 0; var write = 1; queue[0] = start; visited[start] = true;
                var loX = x; var hiX = x; var loY = y; var hiY = y;
                while (read < write)
                {
                    var p = queue[read++]; var px = p % w; var py = p / w;
                    loX = Mathf.Min(loX, px); hiX = Mathf.Max(hiX, px); loY = Mathf.Min(loY, py); hiY = Mathf.Max(hiY, py);
                    for (var dy = -1; dy <= 1; dy++) for (var dx = -1; dx <= 1; dx++)
                    {
                        var nx = px + dx; var ny = py + dy;
                        if (nx < edge || ny < edge || nx >= w - edge || ny >= h - edge) continue;
                        var n = ny * w + nx;
                        if (visited[n] || pixels[(originY + ny) * stride + originX + nx].a <= 16) continue;
                        visited[n] = true; queue[write++] = n;
                    }
                }
                if (write <= largest) continue;
                largest = write; minX = loX; minY = loY; maxX = hiX; maxY = hiY;
            }
        }
        public static void DrawIcon(Rect rect, string id)
        {
            var sprite = Icon(id); if (sprite == null) return;
            var r = sprite.rect; var texture = sprite.texture;
            var scale = Mathf.Min(rect.width / r.width, rect.height / r.height);
            var fit = new Rect(rect.center.x - r.width * scale * .5f, rect.center.y - r.height * scale * .5f, r.width * scale, r.height * scale);
            GUI.DrawTextureWithTexCoords(fit, texture, new Rect(r.x / texture.width, r.y / texture.height, r.width / texture.width, r.height / texture.height), true);
        }
    }
}
