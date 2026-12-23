using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Editor
{
    public static class PlayerMotionAssetBuilder
    {
        private const string DirectoryPath = "Assets/_Project/Resources/PlayerMotion/";
        private struct Silhouette { public int Id, Left, Right, Bottom, Top, Count; public float MidY => (Bottom + Top) * .5f; }
        [Serializable] private sealed class BodyMetrics { public string[] names; public float[] heights; public int[] runOffsets; public int[] runs; public int[] detailRunOffsets; public int[] detailRuns; }

        [MenuItem("Joseon/Animation/Import Full Player Motion")]
        public static void Configure()
        {
            for (var i = 0; i < 4; i++)
                Import(DirectoryPath + "Player_" + PlayerAnimationCatalog.CharacterNames[i] + "_Walk_v5.png", i == 0 ? 3 : 2, true, i == 0);
            foreach (var name in PlayerAnimationCatalog.AttackNames) Import(DirectoryPath + "Attack_" + name + "_v5.png", 3, false, false);
            PlayerAnimationCatalog.ClearCache();
        }

        public static void Import(string path, int rows, bool walk, bool skipMiddle, bool enemy = false, int columns = 6, bool sideWalk = false, bool neutralBodyAnchors = false, bool walkThreeViews = false)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing motion atlas: " + path);
            var readable = new Texture2D(2, 2);
            try
            {
                readable.LoadImage(File.ReadAllBytes(path)); var pixels = readable.GetPixels32();
                var bodies = FindSilhouettes(pixels, readable.width, readable.height, rows, out var owners);
                if (bodies.Count != rows * columns) throw new InvalidOperationException(path + ": expected " + rows * columns + " full silhouettes, got " + bodies.Count);
                var sorted = bodies.OrderByDescending(b => b.MidY).ToArray();
                var metadata = new List<SpriteMetaData>(); var heights = new List<float>(); var spriteHeights = new List<float>();
                var offsets = new List<int>(); var runs = new List<int>();
                var detailOffsets = new List<int>(); var detailRuns = new List<int>();
                for (var row = 0; row < rows; row++)
                {
                    var poses = sorted.Skip(row * columns).Take(columns).OrderBy(b => b.Left).ToArray();
                    var bottom = Mathf.Max(0, poses.Min(b => b.Bottom) - 3);
                    var top = Mathf.Min(readable.height - 1, poses.Max(b => b.Top) + 3);
                    var anchors = poses.Select((b, column) => neutralBodyAnchors
                        ? NeutralBodyAnchor(pixels, readable.width, b, readable.width * (column + .5f) / columns, readable.width / (float)columns)
                        : BodyAnchor(pixels, readable.width, b, enemy ? readable.width * (column + .5f) / columns : float.NaN)).ToArray();
                    var bodyHeight = anchors[0].z;
                    heights.Add(bodyHeight);
                    if (skipMiddle && row == 1) continue; // Preserve the user's existing eight-frame side test.
                    var prefix = walk ? (walkThreeViews ? new[] { "walkfront_", "walkside_", "walkback_" }[row] : row == 0 ? "walkfront_" : "walkback_")
                        : new[] { "attackfront_", "attackside_", "attackback_" }[row];
                    var ground = anchors.Select(a => a.y).OrderBy(y => y).ElementAt(columns / 2);
                    for (var frame = 0; frame < columns; frame++)
                    {
                        var left = Mathf.Max(0, poses[frame].Left - 3); var right = Mathf.Min(readable.width - 1, poses[frame].Right + 3);
                        var rect = new Rect(left, bottom, right - left + 1, top - bottom + 1);
                        metadata.Add(new SpriteMetaData { name = sideWalk ? "walkside_" + (row * columns + frame) : prefix + frame, rect = rect, alignment = (int)SpriteAlignment.Custom,
                            pivot = new Vector2((anchors[frame].x - left) / rect.width, (ground + bodyHeight * .5f - bottom) / rect.height) });
                        spriteHeights.Add(bodyHeight);
                        offsets.Add(runs.Count);
                        detailOffsets.Add(detailRuns.Count);
                        // A long weapon's rectangle may overlap another pose's loose pixels.
                        // Store mesh spans belonging only to this connected silhouette; source PNG stays intact.
                        for (var y = bottom; y <= top; y++)
                        {
                            var x = left;
                            while (x <= right)
                            {
                                if (owners[y * readable.width + x] != poses[frame].Id) { x++; continue; }
                                var start = x;
                                while (x <= right && owners[y * readable.width + x] == poses[frame].Id) x++;
                                runs.Add(y - bottom); runs.Add(start - left); runs.Add(x - left);
                            }
                            x = left;
                            while (x <= right)
                            {
                                if (!PreservedDetail(pixels, owners, readable.width, readable.height, x, y, poses[frame].Id, anchors[frame].x, bodyHeight)) { x++; continue; }
                                var start = x++;
                                while (x <= right && PreservedDetail(pixels, owners, readable.width, readable.height, x, y, poses[frame].Id, anchors[frame].x, bodyHeight)) x++;
                                detailRuns.Add(y - bottom); detailRuns.Add(start - left); detailRuns.Add(x - left);
                            }
                        }
                    }
                }
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.isReadable = false; // Geometry spans are precomputed; no runtime pixel reads needed.
                importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.maxTextureSize = 2048;
                importer.spritePixelsPerUnit = heights.OrderBy(h => h).ElementAt(heights.Count / 2) / 1.15f;
#pragma warning disable CS0618
                importer.spritesheet = metadata.ToArray();
#pragma warning restore CS0618
                EditorUtility.SetDirty(importer); AssetDatabase.WriteImportSettingsIfDirty(path); importer.SaveAndReimport();
                var imported = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                foreach (var expected in metadata)
                    if (imported.Single(s => s.name == expected.name).rect != expected.rect)
                        throw new InvalidOperationException("Motion rectangle failed to persist: " + path + "/" + expected.name);
                var metricsPath = Path.ChangeExtension(path, null) + "_Metrics.json";
                offsets.Add(runs.Count);
                detailOffsets.Add(detailRuns.Count);
                File.WriteAllText(metricsPath, JsonUtility.ToJson(new BodyMetrics { names = metadata.Select(s => s.name).ToArray(), heights = spriteHeights.ToArray(), runOffsets = offsets.ToArray(), runs = runs.ToArray(), detailRunOffsets = detailOffsets.ToArray(), detailRuns = detailRuns.ToArray() }, true));
                AssetDatabase.ImportAsset(metricsPath, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("Motion imported: " + path + " (" + imported.Length + " sprites, body PPU " + importer.spritePixelsPerUnit + ")");
            }
            finally { Object.DestroyImmediate(readable); }
        }

        // Preserve coat hems, red tassels and metal when replacing boots. Include
        // one neighbouring outline pixel; no source image pixels are changed.
        private static bool PreservedDetail(Color32[] pixels, int[] owners, int width, int height, int x, int y, int owner, float center, float bodyHeight)
        {
            if (owners[y * width + x] != owner) return false;
            for (var dy = -1; dy <= 1; dy++) for (var dx = -1; dx <= 1; dx++)
            {
                var nx = x + dx; var ny = y + dy;
                if (nx < 0 || nx >= width || ny < 0 || ny >= height || owners[ny * width + nx] != owner) continue;
                var p = pixels[ny * width + nx];
                if ((p.b > 22 && p.b > p.r * 1.15f && p.b > p.g * 1.04f)
                    || (p.r > 70 && p.r > p.g * 2.4f && p.r > p.b * 1.45f && p.b > p.r * .28f)
                    || (Mathf.Abs(nx - center) > bodyHeight * .30f && p.r > 100 && p.g > 100 && p.b > 100 && p.b >= p.r * .95f && p.b >= p.g * .95f)) return true;
            }
            return false;
        }

        private static List<Silhouette> FindSilhouettes(Color32[] pixels, int width, int height, int rows, out int[] owners)
        {
            var visited = new bool[pixels.Length]; var queue = new Queue<int>(); var result = new List<Silhouette>();
            owners = new int[pixels.Length]; var id = 0;
            for (var seed = 0; seed < pixels.Length; seed++)
            {
                if (visited[seed] || pixels[seed].a < 128) continue;
                visited[seed] = true; queue.Enqueue(seed);
                var b = new Silhouette { Id = ++id, Left = seed % width, Right = seed % width, Bottom = seed / width, Top = seed / width };
                while (queue.Count > 0)
                {
                    var point = queue.Dequeue(); var x = point % width; var y = point / width;
                    owners[point] = b.Id;
                    b.Left = Math.Min(b.Left, x); b.Right = Math.Max(b.Right, x); b.Bottom = Math.Min(b.Bottom, y); b.Top = Math.Max(b.Top, y); b.Count++;
                    for (var dy = -1; dy <= 1; dy++) for (var dx = -1; dx <= 1; dx++)
                    {
                        var nx = x + dx; var ny = y + dy;
                        if (nx < 0 || nx >= width || ny < 0 || ny >= height) continue;
                        var next = ny * width + nx;
                        if (visited[next] || pixels[next].a < 128) continue;
                        visited[next] = true; queue.Enqueue(next);
                    }
                }
                if (b.Count > 3000 && b.Top - b.Bottom > height / rows / 2) result.Add(b);
            }
            return result;
        }

        private static Vector3 BodyAnchor(Color32[] pixels, int width, Silhouette b, float centerOverride = float.NaN)
        {
            var total = 0f; var count = 0; var h = b.Top - b.Bottom + 1;
            // The navy torso/coat, not long weapon extents, locates the actor's center.
            for (var y = b.Bottom + h / 4; y < b.Bottom + h * 3 / 4; y++) for (var x = b.Left; x <= b.Right; x++)
            {
                var p = pixels[y * width + x];
                if (p.a >= 128 && p.b > 40 && p.b > p.r * 1.2f && p.b > p.g * 1.05f) { total += x + .5f; count++; }
            }
            var center = count > 0 ? total / count : (b.Left + b.Right) * .5f;
            if (!float.IsNaN(centerOverride)) center = centerOverride;
            var hatY = b.Top; var hatX = center;
            for (var y = b.Top; y > b.Bottom + h / 2; y--)
            {
                var sum = 0f; var gold = 0;
                for (var x = Mathf.Max(b.Left, (int)(center - h * .075f)); x <= Mathf.Min(b.Right, (int)(center + h * .075f)); x++)
                {
                    var p = pixels[y * width + x];
                    if (p.a >= 128 && p.r > 90 && p.g > 45 && p.r > p.g * 1.1f && p.b < p.g * .85f) { sum += x + .5f; gold++; }
                }
                if (gold < 2) continue;
                hatY = y; hatX = sum / gold; break;
            }
            var ground = b.Bottom;
            for (var y = b.Bottom; y < b.Bottom + h / 3; y++)
            {
                var opaque = 0;
                for (var x = Mathf.Max(b.Left, (int)(hatX - h * .22f)); x <= Mathf.Min(b.Right, (int)(hatX + h * .22f)); x++)
                    if (pixels[y * width + x].a >= 128) opaque++;
                if (opaque < 3) continue;
                ground = y; break;
            }
            return new Vector3(hatX, ground, Mathf.Max(32, hatY - ground + 1));
        }

        // Faction sheets have no shared gold finial/navy-cloth guarantee. Their first
        // column is a neutral guard: measure helmet-to-sole geometry, never a skin color.
        private static Vector3 NeutralBodyAnchor(Color32[] pixels, int width, Silhouette b, float center, float cellWidth)
        {
            var top = b.Top; var bottom = b.Bottom; var height = b.Top - b.Bottom + 1;
            for (var y = b.Top; y > b.Bottom + height / 2; y--)
            {
                var count = 0;
                for (var x = Mathf.Max(b.Left, (int)(center - cellWidth * .14f)); x <= Mathf.Min(b.Right, (int)(center + cellWidth * .14f)); x++)
                    if (pixels[y * width + x].a >= 128) count++;
                if (count < 2) continue;
                top = y; break;
            }
            for (var y = b.Bottom; y < b.Bottom + height / 3; y++)
            {
                var count = 0;
                for (var x = Mathf.Max(b.Left, (int)(center - cellWidth * .33f)); x <= Mathf.Min(b.Right, (int)(center + cellWidth * .33f)); x++)
                    if (pixels[y * width + x].a >= 128) count++;
                if (count < 3) continue;
                bottom = y; break;
            }
            return new Vector3(center, bottom, Mathf.Max(32, top - bottom + 1));
        }

        [MenuItem("Joseon/Animation/Render Applied Player Motion")]
        public static void BuildFromCommandLine()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Configure(); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Directory.CreateDirectory("Reports/PlayerMotion_v5");
            var cameraObject = new GameObject("Motion QA Camera"); var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 1.05f; camera.transform.position = Vector3.back * 10;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f, .11f, .15f);
            for (var index = 0; index < 4; index++) RenderWalk(camera, index);
            foreach (WeaponBehaviourType style in Enum.GetValues(typeof(WeaponBehaviourType))) RenderAttack(camera, style);
            Object.DestroyImmediate(cameraObject);
            File.WriteAllText("Reports/PlayerMotion_v5/import-validation.txt", "Four front/back walking clips, seven directional attack types imported for library QA. Gameplay displays only the starting weapon's body attack.\nOriginal art and saved progress preserved; weapon balance revisions are documented separately.\n");
        }

        private static GameObject Actor(int index)
        {
            var actor = new GameObject("Applied Animation QA"); actor.AddComponent<SpriteRenderer>();
            var definition = TemporaryCharacterCatalog.Get(index);
            actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
            actor.AddComponent<PlayerFacing>(); actor.AddComponent<PlayerSpriteFacingVisual>().InitializeForCharacter(definition);
            return actor;
        }

        private static void RenderWalk(Camera camera, int index)
        {
            camera.orthographicSize = 1.05f;
            var sheet = new Texture2D(1200, 600, TextureFormat.RGB24, false);
            try
            {
                for (var row = 0; row < 2; row++)
                {
                    var actor = Actor(index); var visual = actor.GetComponent<PlayerSpriteFacingVisual>();
                    try
                    {
                        actor.GetComponent<PlayerFacing>().SetFromMovement(row == 0 ? Vector2.down : Vector2.up);
                        visual.AdvanceGait(.001f, .1f);
                        for (var frame = 0; frame < 6; frame++)
                        {
                            visual.ApplyFacing(); Capture(camera, sheet, frame * 200, (1 - row) * 300, 200, 300);
                            visual.AdvanceGait(PlayerSpriteFacingVisual.StrideDistance / 6f, .1f);
                        }
                    }
                    finally { Object.DestroyImmediate(actor); }
                }
                sheet.Apply(); File.WriteAllBytes("Reports/PlayerMotion_v5/Walk_" + PlayerAnimationCatalog.CharacterNames[index] + ".png", sheet.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(sheet); }
        }

        private static void RenderAttack(Camera camera, WeaponBehaviourType style)
        {
            camera.orthographicSize = 1.8f; // Show an entire extended spear, not just its owner.
            var sheet = new Texture2D(1800, 1200, TextureFormat.RGB24, false);
            try
            {
                for (var row = 0; row < 4; row++)
                {
                    var actor = Actor(0); var visual = actor.GetComponent<PlayerSpriteFacingVisual>();
                    try
                    {
                        var direction = new[] { Vector2.down, Vector2.right, Vector2.up, Vector2.left }[row];
                        visual.ConfigurePrimaryAttack(style);
                        visual.InitializeSpriteAttack(style, PlayerAnimationCatalog.Attack(style));
                        visual.PrepareSpriteAttack(style, direction, .3f);
                        for (var frame = 0; frame < 6; frame++)
                        {
                            if (frame == 3) visual.CommitSpriteAttack(style, direction);
                            visual.ApplyFacing(); Capture(camera, sheet, frame * 300, (3 - row) * 300, 300, 300);
                            visual.AdvanceSpriteAttack(frame < 3 ? .1f : .08f);
                        }
                    }
                    finally { Object.DestroyImmediate(actor); }
                }
                sheet.Apply(); File.WriteAllBytes("Reports/PlayerMotion_v5/Attack_" + PlayerAnimationCatalog.AttackNames[(int)style] + ".png", sheet.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(sheet); }
        }

        public static void Capture(Camera camera, Texture2D sheet, int x, int y, int width, int height)
        {
            var previous = RenderTexture.active; var rt = RenderTexture.GetTemporary(width, height, 24);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = rt; camera.aspect = (float)width / height; camera.Render(); RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply(); sheet.SetPixels(x, y, width, height, image.GetPixels());
            }
            finally { camera.targetTexture = null; RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt); Object.DestroyImmediate(image); }
        }
    }
}
