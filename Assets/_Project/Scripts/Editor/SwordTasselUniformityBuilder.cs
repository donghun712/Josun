using System.IO;
using System.Linq;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Editor
{
    public static class SwordTasselUniformityBuilder
    {
        public const string StaticPath = "Assets/_Project/Resources/PrototypeArt/Player_Sword_HandleTassel_v2.png";
        public const string WalkPath = "Assets/_Project/Resources/PrototypeArt/Player_Sword_WalkSheet_HandleTassel_v3.png";

        public static void Configure()
        {
            AssetDatabase.ImportAsset(StaticPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(WalkPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(StaticPath);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.spritePixelsPerUnit = 100f;
            importer.maxTextureSize = 2048; importer.SaveAndReimport();
            CombatPrototypeSceneBuilder.ConfigureWalkSheet(WalkPath);
            ConfigureSilhouetteFrames();
        }

        private static void ConfigureSilhouetteFrames()
        {
            var imported = AssetDatabase.LoadAllAssetsAtPath(WalkPath).OfType<Sprite>().ToArray();
            var readable = new Texture2D(2, 2);
            try
            {
                readable.LoadImage(File.ReadAllBytes(WalkPath));
                var pixels = readable.GetPixels32(); var visited = new bool[pixels.Length];
                var queue = new System.Collections.Generic.Queue<int>();
                var metadata = new System.Collections.Generic.List<SpriteMetaData>();
                foreach (var direction in new[] { "back", "side", "front" })
                {
                    var band = imported.Single(s => s.name == direction + "_0").rect;
                    var bottom = (int)band.yMin; var top = (int)band.yMax;
                    var components = new System.Collections.Generic.List<(int Left, int Right, float FootX)>();
                    for (var y = bottom; y < top; y++) for (var x = 0; x < readable.width; x++)
                    {
                        var seed = y * readable.width + x;
                        if (visited[seed] || pixels[seed].a < 128) continue;
                        visited[seed] = true; queue.Enqueue(seed);
                        var left = x; var right = x; var count = 0; var footCount = 0; var footSum = 0f;
                        while (queue.Count > 0)
                        {
                            var point = queue.Dequeue(); var px = point % readable.width; var py = point / readable.width;
                            left = Mathf.Min(left, px); right = Mathf.Max(right, px); count++;
                            if (py < bottom + Mathf.Max(4, (int)band.height / 12)) { footSum += px + .5f; footCount++; }
                            for (var dy = -1; dy <= 1; dy++) for (var dx = -1; dx <= 1; dx++)
                            {
                                if (dx == 0 && dy == 0) continue;
                                var nx = px + dx; var ny = py + dy;
                                if (nx < 0 || nx >= readable.width || ny < bottom || ny >= top) continue;
                                var next = ny * readable.width + nx;
                                if (visited[next] || pixels[next].a < 128) continue;
                                visited[next] = true; queue.Enqueue(next);
                            }
                        }
                        // Ignore isolated generated speckles; keep each connected full-body silhouette.
                        if (count > 2000 && footCount > 0) components.Add((left, right, footSum / footCount));
                    }
                    if (components.Count != 4) throw new System.InvalidOperationException("Expected four connected sword silhouettes in " + direction + ", got " + components.Count);
                    var ordered = components.OrderBy(c => c.Left).ToArray();
                    for (var frame = 0; frame < 4; frame++)
                    {
                        var component = ordered[frame];
                        var left = Mathf.Max(0, component.Left - 2); var right = Mathf.Min(readable.width - 1, component.Right + 2);
                        var width = right - left + 1;
                        metadata.Add(new SpriteMetaData { name = direction + "_" + frame,
                            rect = new Rect(left, bottom, width, band.height), alignment = (int)SpriteAlignment.Custom,
                            pivot = new Vector2((component.FootX - left) / width, .08f) });
                    }
                }
                var importer = (TextureImporter)AssetImporter.GetAtPath(WalkPath);
#pragma warning disable CS0618
                importer.spritesheet = metadata.ToArray();
#pragma warning restore CS0618
                EditorUtility.SetDirty(importer);
                AssetDatabase.WriteImportSettingsIfDirty(WalkPath);
                importer.SaveAndReimport();
                var verified = AssetDatabase.LoadAllAssetsAtPath(WalkPath).OfType<Sprite>().ToArray();
                foreach (var expected in metadata)
                    if (verified.Single(s => s.name == expected.name).rect != expected.rect)
                        throw new System.InvalidOperationException("Sword silhouette import did not persist: " + expected.name);
            }
            finally { Object.DestroyImmediate(readable); }
        }

        [MenuItem("Joseon/Art Review/Render Applied Sword Tassels")]
        public static void BuildFromCommandLine()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Configure();
            ReviewedWalkPreviewBuilder.BuildFromCommandLine();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Applied Sword Review Camera"); var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = .85f; camera.transform.position = Vector3.back * 10f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f, .11f, .15f);
            var actor = new GameObject("Applied Sword Art"); var renderer = actor.AddComponent<SpriteRenderer>();
            var definition = TemporaryCharacterCatalog.Get(0);
            actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
            var referenceHeight = renderer.sprite.bounds.size.y;
            var strip = new Texture2D(1600, 1280, TextureFormat.RGB24, false);
            try
            {
                var still = Render(camera, 600, 800);
                try { File.WriteAllBytes("Reports/Sword_Static_Handle_v4.png", still.EncodeToPNG()); }
                finally { Object.DestroyImmediate(still); }
                var frames = Resources.LoadAll<Sprite>(definition.WalkSheetResourcePath);
                if (frames.Length != 12) throw new System.InvalidOperationException("Corrected gameplay sheet must contain twelve frames.");
                var rows = new[] { "front", "side", "back", "side" };
                for (var row = 0; row < 4; row++) for (var index = 0; index < 4; index++)
                {
                    var source = frames.Single(s => s.name == rows[row] + "_" + index);
                    var copy = Sprite.Create(source.texture, source.rect,
                        new Vector2(source.pivot.x / source.rect.width, .5f), source.rect.height / referenceHeight, 0, SpriteMeshType.FullRect);
                    try
                    {
                        renderer.sprite = copy; renderer.flipX = row == 3;
                        var capture = Render(camera, 400, 320);
                        try { strip.SetPixels(index * 400, (3 - row) * 320, 400, 320, capture.GetPixels()); }
                        finally { Object.DestroyImmediate(capture); }
                        renderer.sprite = null;
                    }
                    finally { Object.DestroyImmediate(copy); }
                }
                strip.Apply(); File.WriteAllBytes("Reports/Sword_Applied_Handle_Uniformity_v4.png", strip.EncodeToPNG());
                File.WriteAllText("Reports/sword-applied-art-v4.txt", "Gameplay catalog uses corrected static + front/side/back twelve-frame sheet.\n" +
                    "Contact-sheet rows: front, right side, back, mirrored left side.\n" +
                    "Eight-frame candidate remains review-only. Original PNGs and saves preserved.\n");
            }
            finally { Object.DestroyImmediate(strip); Object.DestroyImmediate(actor); Object.DestroyImmediate(cameraObject); }
            Debug.Log("Corrected sword tassel art is configured, catalog-connected and rendered in all gameplay directions.");
        }

        private static Texture2D Render(Camera camera, int width, int height)
        {
            var previous = RenderTexture.active; var render = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var target = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = render; camera.aspect = width / (float)height; camera.Render(); RenderTexture.active = render;
                target.ReadPixels(new Rect(0, 0, width, height), 0, 0); target.Apply(); return target;
            }
            catch { Object.DestroyImmediate(target); throw; }
            finally { camera.targetTexture = null; RenderTexture.active = previous; RenderTexture.ReleaseTemporary(render); }
        }
    }
}
