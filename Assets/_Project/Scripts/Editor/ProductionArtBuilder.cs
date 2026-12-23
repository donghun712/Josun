using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class ProductionArtBuilder
    {
        public const string Root = "Assets/_Project/Resources/ProductionArt/";
        public static void Configure()
        {
            AssetDatabase.Refresh();
            ConfigureAtlas("Environment_Architecture_v1", 3, 3, true, new[]
                { "House", "Palace", "Tent", "Ruin", "Tree", "Cart", "Boat", "GateRoof", "GatePier" });
            ConfigureAtlas("Environment_Details_v1", 3, 2, true, new[]
                { "Rock", "Lantern", "Banner", "WinterTree", "Rampart", "Rubble" });
            ConfigureAtlas("Terrain_Materials_v1", 4, 2, false, new[]
                { "Ground_Grass", "Ground_Paving", "Ground_Night", "Ground_Sand", "Ground_Ash", "Ground_Snow", "Road_Dirt", "Water" });
            ConfigureAtlas("Enemies_v1", 3, 2, true, new[]
                { "Enemy_Infantry", "Enemy_Spearman", "Enemy_Archer", "Enemy_Charger", "Enemy_BurstArcher", "Enemy_Commander" });
            ConfigureAtlas("Pickups_v1", 3, 2, true, new[]
                { "Pickup_Experience", "Pickup_Chest", "Pickup_Currency", "Pickup_Healing", "Pickup_Collectible", "Pickup_Magnet" });
            Debug.Log("Production art: 5 atlases, 35 sprites imported; supplied player/passive PNGs untouched.");
        }

        private static void ConfigureAtlas(string atlas, int columns, int rows, bool transparent, string[] names)
        {
            var path = Root + atlas + ".png";
            if (!File.Exists(path)) throw new FileNotFoundException("Missing generated art", path);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path))) throw new InvalidDataException(path);
                var pixels = transparent ? texture.GetPixels32() : null;
                var metadata = new SpriteMetaData[names.Length];
                for (var row = 0; row < rows; row++)
                {
                    var yMin = texture.height * (rows - row - 1) / rows;
                    var yMax = texture.height * (rows - row) / rows;
                    var cuts = new int[columns + 1]; cuts[columns] = texture.width;
                    for (var column = 1; column < columns; column++)
                        cuts[column] = transparent ? FindGutter(pixels, texture.width, yMin, yMax, texture.width * column / columns, texture.width / columns / 4)
                            : texture.width * column / columns;
                    for (var column = 0; column < columns; column++)
                    {
                        var rect = new Rect(cuts[column], yMin, cuts[column + 1] - cuts[column], yMax - yMin);
                        if (transparent) rect = TrimToAlpha(pixels, texture.width, rect);
                        metadata[row * columns + column] = new SpriteMetaData
                            { name = names[row * columns + column], rect = rect, alignment = (int)SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f) };
                    }
                }
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("No texture importer: " + path);
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.alphaIsTransparency = transparent; importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Point; importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.spritePixelsPerUnit = 100f;
                var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
                importer.maxTextureSize = 2048; importer.wrapMode = TextureWrapMode.Clamp;
#pragma warning disable CS0618
                importer.spritesheet = metadata;
#pragma warning restore CS0618
                importer.SaveAndReimport();
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }

        // Import rectangles only: do not erase, rescale, recolor or rewrite generated pixels.
        // Some generated weapons/eaves extend past equal cell boundaries, so choose the
        // nearest genuinely empty gutter within the row before trimming alpha padding.
        private static int FindGutter(Color32[] pixels, int width, int yMin, int yMax, int expected, int searchRadius)
        {
            for (var distance = 0; distance <= searchRadius; distance++)
                foreach (var x in new[] { expected - distance, expected + distance })
                {
                    if (x < 3 || x >= width - 3) continue;
                    var empty = true;
                    for (var y = yMin; y < yMax && empty; y++) for (var offset = -2; offset <= 2; offset++)
                        if (pixels[y * width + x + offset].a > 8) { empty = false; break; }
                    if (empty) return x;
                }
            throw new InvalidDataException("Generated atlas has no transparent gutter near column " + expected);
        }

        private static Rect TrimToAlpha(Color32[] pixels, int width, Rect cell)
        {
            var minX = (int)cell.xMax; var maxX = (int)cell.xMin;
            var minY = (int)cell.yMax; var maxY = (int)cell.yMin;
            for (var y = (int)cell.yMin; y < cell.yMax; y++) for (var x = (int)cell.xMin; x < cell.xMax; x++)
            {
                if (pixels[y * width + x].a <= 8) continue;
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
            }
            if (minX > maxX || minY > maxY) throw new InvalidDataException("Empty generated sprite cell.");
            minX = Math.Max((int)cell.xMin, minX - 2); maxX = Math.Min((int)cell.xMax - 1, maxX + 2);
            minY = Math.Max((int)cell.yMin, minY - 2); maxY = Math.Min((int)cell.yMax - 1, maxY + 2);
            return new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
        }

        public static void BuildFromCommandLine() => Configure();
    }
}
