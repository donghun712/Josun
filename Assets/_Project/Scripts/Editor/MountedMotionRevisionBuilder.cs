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
    public static class MountedMotionRevisionBuilder
    {
        private struct Body { public int Id, Left, Right, Bottom, Top, Count; public float Mid => (Top + Bottom) * .5f; }
        public static void ImportOtherClassesFromCommandLine()
        {
            for (var i = 0; i < 4; i++)
            {
                try { Import("Assets/_Project/Resources/" + MountedAnimationCatalog.Path(i) + ".png"); }
                catch (InvalidOperationException exception) { Debug.LogWarning(exception.Message); }
            }
            AssetDatabase.SaveAssets();
        }
        public static void ApplyFromCommandLine()
        {
            for (var i = 0; i < 4; i++) Import("Assets/_Project/Resources/" + MountedAnimationCatalog.Path(i) + ".png");
            SaingeomSkinBuilder.BakeMounted(); MountedAnimationCatalog.ClearCache();
            ApplyEvolutionChoiceFromCommandLine(); RenderPreview();
            Debug.Log("Mounted revision applied: 4 classes x 48 poses, distance-driven gait and independent attack; explicit horse evolution after maximum movement passive.");
        }
        public static void ApplyEvolutionChoiceFromCommandLine()
        {
            var data = AssetDatabase.LoadAssetAtPath<PassiveData>("Assets/_Project/Data/Prototype/Passive_MoveSpeed.asset");
            var so = new SerializedObject(data); so.FindProperty("debugDescription").stringValue = "이동 속도 +10% (합산) · 최대 강화 후 말 진화 선택 가능";
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(data);
            PrototypeLocalizationBuilder.Build(); AssetDatabase.SaveAssets();
        }
        public static void Import(string path, bool separatedGrid = false)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing mounted atlas: " + path);
            var image = new Texture2D(2, 2);
            try
            {
                image.LoadImage(File.ReadAllBytes(path)); var pixels = image.GetPixels32();
                if (pixels.Count(p => p.a < 8) < pixels.Length * .15f) throw new InvalidOperationException("Mounted atlas must have real alpha transparency.");
                var bodies = Components(pixels, image.width, image.height, out var owners);
                // AI atlases sometimes have adjacent weapon tips touching. Multi-source
                // silhouette ownership separates those contacts without cropping/editing PNG pixels.
                if (separatedGrid) bodies = GridOwners(pixels, image.width, image.height, out owners);
                if (bodies.Count != 48) throw new InvalidOperationException(path + ": expected 48 full horse/rider silhouettes; found " + bodies.Count);
                var sorted = bodies.OrderByDescending(b => b.Mid).ToArray();
                var normalHeights = sorted.Take(24).Select(b => (float)(b.Top - b.Bottom + 1)).OrderBy(h => h).ToArray();
                var bodyHeight = normalHeights[normalHeights.Length / 2];
                var metadata = new List<SpriteMetaData>(); var names = new List<string>();
                var ground = new List<float>(); var centers = new List<float>(); var saddles = new List<float>();
                var offsets = new List<int>(); var runs = new List<int>();
                var leftHooves = new List<Vector2>(); var rightHooves = new List<Vector2>();
                for (var row = 0; row < 6; row++)
                {
                    var sequence = sorted.Skip(row * 8).Take(8).OrderBy(b => (b.Left + b.Right) * .5f).ToArray();
                    var bottom = Mathf.Max(0, sequence.Min(b => b.Bottom) - 2); var top = Mathf.Min(image.height - 1, sequence.Max(b => b.Top) + 2);
                    var hoofLine = sequence.Select(b => b.Bottom).OrderBy(y => y).ElementAt(4);
                    var prefix = new[] { "walkfront_", "walkside_", "walkback_", "attackfront_", "attackside_", "attackback_" }[row];
                    for (var frame = 0; frame < 8; frame++)
                    {
                        var body = sequence[frame]; var left = Mathf.Max(0, body.Left - 2); var right = Mathf.Min(image.width - 1, body.Right + 2);
                        var center = Center(pixels, owners, image.width, body, hoofLine, bodyHeight, separatedGrid);
                        var rect = new Rect(left, bottom, right - left + 1, top - bottom + 1); var name = prefix + frame;
                        metadata.Add(new SpriteMetaData { name = name, rect = rect, alignment = (int)SpriteAlignment.Custom,
                            pivot = new Vector2((center - left) / rect.width, (hoofLine + bodyHeight * .3f - bottom) / rect.height) });
                        names.Add(name); ground.Add(hoofLine - bottom); centers.Add(center - left); saddles.Add(hoofLine + bodyHeight * .51f - bottom);
                        leftHooves.Add(HoofAnchor(owners, image.width, body, center, hoofLine, bodyHeight, false) - rect.position);
                        rightHooves.Add(HoofAnchor(owners, image.width, body, center, hoofLine, bodyHeight, true) - rect.position);
                        offsets.Add(runs.Count);
                        for (var y = bottom; y <= top; y++) for (var x = left; x <= right; x++)
                        {
                            if (owners[y * image.width + x] != body.Id) continue;
                            var first = x; while (x <= right && owners[y * image.width + x] == body.Id) x++;
                            runs.Add(y - bottom); runs.Add(first - left); runs.Add(x - left);
                        }
                    }
                }
                offsets.Add(runs.Count);
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.spritePixelsPerUnit = bodyHeight / 1.61f; importer.isReadable = false;
                importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.maxTextureSize = 2048;
#pragma warning disable CS0618
                importer.spritesheet = metadata.ToArray();
#pragma warning restore CS0618
                EditorUtility.SetDirty(importer); AssetDatabase.WriteImportSettingsIfDirty(path); importer.SaveAndReimport();
                if (AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Count() != 48) throw new InvalidOperationException("Mounted sprite import failed.");
                var metricPath = System.IO.Path.ChangeExtension(path, null) + "_Metrics.json";
                File.WriteAllText(metricPath, JsonUtility.ToJson(new MountedAnimationCatalog.Metrics { bodyHeight = bodyHeight, names = names.ToArray(),
                    ground = ground.ToArray(), center = centers.ToArray(), saddle = saddles.ToArray(), runOffsets = offsets.ToArray(), runs = runs.ToArray(),
                    leftHooves = leftHooves.ToArray(), rightHooves = rightHooves.ToArray() }));
                AssetDatabase.ImportAsset(metricPath, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("MOUNTED IMPORT " + path + ": 48 silhouettes, body height " + bodyHeight + "px; alpha-only geometry, shared hoof anchors.");
            }
            finally { Object.DestroyImmediate(image); }
        }
        private static float Center(Color32[] pixels, int[] owners, int width, Body body, float ground, float height, bool redArmor = false)
        {
            var sum = 0f; var count = 0;
            for (var y = Mathf.Max(body.Bottom, (int)(ground + height * .40f)); y <= Mathf.Min(body.Top, ground + height * .65f); y++)
                for (var x = body.Left; x <= body.Right; x++)
                {
                    var p = pixels[y * width + x];
                    if (owners[y * width + x] == body.Id && (redArmor ? p.r > 65 && p.r > p.g * 1.6f && p.r > p.b * 1.3f
                        : p.b > 25 && p.b > p.r * 1.15f && p.b > p.g * 1.05f)) { sum += x; count++; }
                }
            return count > 10 ? sum / count : (body.Left + body.Right) * .5f;
        }
        private static List<Body> GridOwners(Color32[] pixels, int width, int height, out int[] owners)
        {
            owners = new int[pixels.Length]; var queue = new Queue<int>();
            for (var row = 0; row < 6; row++) for (var column = 0; column < 8; column++)
            {
                var cx = (column + .5f) * width / 8f;
                var cy = height * (1f - (.10f + row * .175f));
                var seed = -1; var distance = float.PositiveInfinity;
                for (var y = Mathf.Max(0, (int)cy - 50); y < Mathf.Min(height, (int)cy + 50); y++)
                    for (var x = Mathf.Max(0, (int)cx - 40); x < Mathf.Min(width, (int)cx + 40); x++)
                    {
                        var d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                        if (pixels[y * width + x].a < 80 || d >= distance) continue;
                        distance = d; seed = y * width + x;
                    }
                if (seed < 0) throw new InvalidOperationException("Missing mounted silhouette seed " + row + "/" + column);
                owners[seed] = row * 8 + column + 1; queue.Enqueue(seed);
            }
            while (queue.Count > 0)
            {
                var p = queue.Dequeue(); var x = p % width; var y = p / width;
                for (var dy = -1; dy <= 1; dy++) for (var dx = -1; dx <= 1; dx++)
                {
                    var xx = x + dx; var yy = y + dy; if (xx < 0 || yy < 0 || xx >= width || yy >= height) continue;
                    var n = yy * width + xx; if (owners[n] != 0 || pixels[n].a < 80) continue;
                    owners[n] = owners[p]; queue.Enqueue(n);
                }
            }
            var bodies = Enumerable.Range(1, 48).Select(id => new Body { Id = id, Left = width, Bottom = height }).ToArray();
            for (var i = 0; i < owners.Length; i++)
            {
                if (owners[i] == 0) continue; var id = owners[i] - 1; var b = bodies[id]; var x = i % width; var y = i / width;
                b.Left = Math.Min(b.Left, x); b.Right = Math.Max(b.Right, x); b.Bottom = Math.Min(b.Bottom, y); b.Top = Math.Max(b.Top, y); b.Count++; bodies[id] = b;
            }
            if (bodies.Any(b => b.Count < 1000)) throw new InvalidOperationException("Incomplete mounted silhouette in separated atlas.");
            return bodies.ToList();
        }
        private static Vector2 HoofAnchor(int[] owners, int width, Body body, float center, float ground, float height, bool right)
        {
            var sum = Vector2.zero; var count = 0;
            for (var y = body.Bottom; y <= Mathf.Min(body.Top, ground + height * .24f); y++)
                for (var x = body.Left; x <= body.Right; x++)
                    if (owners[y * width + x] == body.Id && (x >= center) == right) { sum += new Vector2(x, y); count++; }
            return count > 0 ? sum / count : new Vector2(center + (right ? 1 : -1) * height * .1f, ground);
        }
        private static List<Body> Components(Color32[] pixels, int width, int height, out int[] owners)
        {
            owners = new int[pixels.Length]; var seen = new bool[pixels.Length]; var result = new List<Body>(); var queue = new Queue<int>(); var id = 0;
            for (var i = 0; i < pixels.Length; i++)
            {
                if (seen[i] || pixels[i].a < 80) continue;
                seen[i] = true; queue.Enqueue(i); var body = new Body { Id = ++id, Left = i % width, Right = i % width, Bottom = i / width, Top = i / width };
                while (queue.Count > 0)
                {
                    var point = queue.Dequeue(); var x = point % width; var y = point / width; owners[point] = body.Id; body.Count++;
                    body.Left = Math.Min(body.Left, x); body.Right = Math.Max(body.Right, x); body.Bottom = Math.Min(body.Bottom, y); body.Top = Math.Max(body.Top, y);
                    for (var dy = -1; dy <= 1; dy++) for (var dx = -1; dx <= 1; dx++)
                    {
                        var xx = x + dx; var yy = y + dy; if (xx < 0 || xx >= width || yy < 0 || yy >= height) continue;
                        var next = yy * width + xx;
                        if (!seen[next] && pixels[next].a >= 80) { seen[next] = true; queue.Enqueue(next); }
                    }
                }
                if (body.Count > 1000 && body.Top - body.Bottom > height / 12f) result.Add(body);
            }
            return result;
        }
        public static void RenderPreview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Mounted QA camera").AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 4.9f;
            camera.transform.position = Vector3.back * 10; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.07f, .11f, .12f);
            var directions = new[] { Vector2.down, Vector2.right, Vector2.up, Vector2.left };
            for (var row = 0; row < 4; row++) for (var character = 0; character < 4; character++)
            {
                var actor = new GameObject("Mounted QA"); actor.transform.position = new Vector3((character - 1.5f) * 3f, 3.3f - row * 2.2f, 0);
                var definition = TemporaryCharacterCatalog.Get(character); actor.AddComponent<SpriteRenderer>();
                actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
                actor.AddComponent<PlayerFacing>().SetFromMovement(directions[row]);
                var visual = actor.AddComponent<PlayerSpriteFacingVisual>(); visual.InitializeForCharacter(definition); visual.Mount();
                if (row == 3) { if (character == 0) visual.SetSwordSkin(true); visual.CommitSpriteAttack((WeaponBehaviourType)character, directions[row]); }
                visual.AdvanceGait(row == 3 ? .1f : 1f, row == 3 ? .01f : .1f); visual.ApplyFacing();
                var label = new GameObject("Label").AddComponent<TextMesh>(); label.transform.position = actor.transform.position + Vector3.up * 1.4f;
                label.text = PlayerAnimationCatalog.CharacterNames[character] + (row == 3 ? " / ATTACK" : " / " + new[] { "FRONT", "SIDE", "BACK" }[row]);
                label.fontSize = 30; label.characterSize = .09f; label.anchor = TextAnchor.MiddleCenter;
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            }
            var render = new RenderTexture(2000, 1300, 24); camera.targetTexture = render; camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = render; var texture = new Texture2D(2000, 1300, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 2000, 1300), 0, 0); texture.Apply(); Directory.CreateDirectory("Reports");
            File.WriteAllBytes("Reports/Mounted_Soldiers_Preview_2026-10-07.png", texture.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null; Object.DestroyImmediate(texture); Object.DestroyImmediate(render);
        }
    }
}
