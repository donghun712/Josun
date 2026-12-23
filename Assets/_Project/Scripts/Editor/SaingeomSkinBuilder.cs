using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Player;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class SaingeomSkinBuilder
    {
        [Serializable] private sealed class Metrics { public string[] names; public int[] runOffsets, runs, detailRunOffsets, detailRuns; public float[] saddle; public float bodyHeight; }
        public static void Bake()
        {
            BakeSheets(new[] { "PlayerMotion/Player_Sword_Walk_v5", "PlayerMotion/Attack_Sword_v5", "PrototypeArt/Player_Sword_SideWalk_Test_v4" }, false);
        }
        public static void BakeMounted() => BakeSheets(new[] { MountedAnimationCatalog.Path(0) }, true);
        private static void BakeSheets(string[] resources, bool mounted)
        {
            Directory.CreateDirectory("Assets/_Project/Resources/Saingeom");
            foreach (var resource in resources)
            {
                var path = "Assets/_Project/Resources/" + resource + ".png";
                var image = new Texture2D(2, 2); image.LoadImage(File.ReadAllBytes(path)); var pixels = image.GetPixels32();
                var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                var textureName = Path.GetFileNameWithoutExtension(path);
                var metricPath = "Assets/_Project/Resources/" + (mounted ? "MountedMotion/" : "PlayerMotion/") + textureName + "_Metrics.json";
                var metrics = File.Exists(metricPath) ? JsonUtility.FromJson<Metrics>(File.ReadAllText(metricPath)) : null;
                var poses = new List<SaingeomSkinCatalog.Pose>();
                foreach (var sprite in sprites)
                {
                    var w = Mathf.RoundToInt(sprite.rect.width); var h = Mathf.RoundToInt(sprite.rect.height);
                    var foreground = new bool[w * h]; var details = new bool[w * h];
                    var index = metrics == null ? -1 : Array.IndexOf(metrics.names, sprite.name);
                    if (index >= 0)
                    {
                        Fill(foreground, w, metrics.runs, metrics.runOffsets[index], metrics.runOffsets[index + 1]);
                        if (metrics.detailRunOffsets != null) Fill(details, w, metrics.detailRuns, metrics.detailRunOffsets[index], metrics.detailRunOffsets[index + 1]);
                        else Array.Copy(foreground, details, foreground.Length);
                    }
                    else for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
                        foreground[y * w + x] = Pixel(x, y).a > 50;
                    Color32 Pixel(int x, int y) => pixels[((int)sprite.rect.y + y) * image.width + (int)sprite.rect.x + x];
                    var neutral = new bool[w * h];
                    for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
                    {
                        var p = Pixel(x, y); var max = Mathf.Max(p.r, p.g, p.b); var min = Mathf.Min(p.r, p.g, p.b);
                        // Travel poses have a sheathed sword. Ignore silver stirrups and horse tack
                        // below the saddle instead of treating them as the rider's held blade.
                        var riderBlade = !mounted || sprite.name.StartsWith("attack", StringComparison.Ordinal)
                            && y > (index >= 0 && metrics.saddle != null ? metrics.saddle[index] + metrics.bodyHeight * .08f : h * .55f);
                        neutral[y * w + x] = riderBlade && foreground[y * w + x] && min > 110 && max - min < 42;
                    }
                    var seen = new bool[neutral.Length]; var best = new List<Vector2>(); var bestScore = 0f;
                    for (var i = 0; i < neutral.Length; i++)
                    {
                        if (seen[i] || !neutral[i]) continue;
                        var queue = new Queue<int>(); queue.Enqueue(i); seen[i] = true; var component = new List<Vector2>();
                        while (queue.Count > 0)
                        {
                            var p = queue.Dequeue(); var x = p % w; var y = p / w; component.Add(new Vector2(x, y));
                            for (var dy = -1; dy <= 1; dy++) for (var dx = -1; dx <= 1; dx++)
                            {
                                var xx = x + dx; var yy = y + dy; if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                                var n = yy * w + xx; if (!seen[n] && neutral[n]) { seen[n] = true; queue.Enqueue(n); }
                            }
                        }
                        if (component.Count < 18) continue;
                        Axis(component, out var center, out var axis, out var low, out var high);
                        var length = high - low; var thickness = component.Max(p => Mathf.Abs(Cross(p - center, axis))) * 2f + 1f;
                        var score = length * length / thickness;
                        if (length > h * .13f && score > bestScore) { best = component; bestScore = score; }
                    }
                    if (best.Count == 0)
                    {
                        if (!mounted) throw new InvalidOperationException("No held blade detected: " + textureName + "/" + sprite.name);
                        // Mounted travel poses carry the sword sheathed; do not invent a floating blade.
                        poses.Add(new SaingeomSkinCatalog.Pose { name = sprite.name, runs = Runs(foreground, w, h), detailRuns = Runs(details, w, h) });
                        continue;
                    }
                    Axis(best, out var mid, out var direction, out var a, out var b);
                    var first = mid + direction * a; var last = mid + direction * b;
                    var torso = sprite.pivot;
                    var guard = Vector2.Distance(first, torso) < Vector2.Distance(last, torso) ? first : last;
                    var tip = guard == first ? last : first; direction = (tip - guard).normalized;
                    // Mask steel and its outline, not hands, clothes, or the existing scabbard.
                    var remove = new bool[w * h]; var padding = Mathf.Max(3, Mathf.RoundToInt(h * .02f));
                    foreach (var p in best)
                        for (var dy = -padding; dy <= padding; dy++) for (var dx = -padding; dx <= padding; dx++)
                        {
                            var x = (int)p.x + dx; var y = (int)p.y + dy;
                            if (x >= 0 && x < w && y >= 0 && y < h && Vector2.Dot(new Vector2(x, y) - guard, direction) >= -1)
                                remove[y * w + x] = true;
                        }
                    for (var i = 0; i < remove.Length; i++) if (remove[i]) foreground[i] = details[i] = false;
                    poses.Add(new SaingeomSkinCatalog.Pose { name = sprite.name, guard = guard, direction = direction,
                        bladeLength = Vector2.Distance(guard, tip), runs = Runs(foreground, w, h), detailRuns = Runs(details, w, h) });
                    Debug.Log($"SAINGEOM POSE {textureName}/{sprite.name}: guard={guard} dir={direction} blade={Vector2.Distance(guard, tip):0.0} steelPixels={best.Count}");
                }
                File.WriteAllText("Assets/_Project/Resources/Saingeom/" + textureName + ".json", JsonUtility.ToJson(new SaingeomSkinCatalog.Sheet { poses = poses.ToArray() }));
                UnityEngine.Object.DestroyImmediate(image);
            }
            AssetDatabase.Refresh(); SaingeomSkinCatalog.ClearCache();
        }
        private static void Fill(bool[] pixels, int width, int[] runs, int first, int last)
        { for (var i = first; i < last; i += 3) for (var x = runs[i + 1]; x < runs[i + 2]; x++) pixels[runs[i] * width + x] = true; }
        private static int[] Runs(bool[] pixels, int w, int h)
        {
            var result = new List<int>();
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    if (!pixels[y * w + x]) continue; var left = x;
                    while (x < w && pixels[y * w + x]) x++;
                    result.Add(y); result.Add(left); result.Add(x);
                }
            return result.ToArray();
        }
        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        private static void Axis(List<Vector2> points, out Vector2 center, out Vector2 axis, out float low, out float high)
        {
            center = Vector2.zero; foreach (var p in points) center += p; center /= points.Count;
            var xx = 0f; var yy = 0f; var xy = 0f;
            foreach (var p in points) { var d = p - center; xx += d.x * d.x; yy += d.y * d.y; xy += d.x * d.y; }
            var angle = .5f * Mathf.Atan2(2 * xy, xx - yy); axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            low = float.MaxValue; high = float.MinValue;
            foreach (var p in points) { var dot = Vector2.Dot(p - center, axis); low = Mathf.Min(low, dot); high = Mathf.Max(high, dot); }
        }
    }
}
