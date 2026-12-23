using System;
using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    // Original generated PNGs remain intact; only rects, anchors and runtime geometry are used.
    public static class MountedAnimationCatalog
    {
        public const int Frames = 8;
        public const string Root = "MountedMotion/";
        [Serializable] public sealed class Metrics
        {
            public float bodyHeight;
            public float[] ground, center, saddle;
            public string[] names;
            public int[] runOffsets, runs;
            public Vector2[] leftHooves, rightHooves;
        }
        public sealed class Clip
        {
            public Sprite[][] Walk = new Sprite[3][], Attack = new Sprite[3][];
            public Metrics Anchors;
        }
        private static readonly Dictionary<int, Clip> cache = new Dictionary<int, Clip>();
        private static readonly Dictionary<string, Clip> resourceCache = new Dictionary<string, Clip>();
        public static string Path(int index) => Root + "Mounted_" + PlayerAnimationCatalog.CharacterNames[index] + (index <= 1 ? "_v2" : "_v1");
        public static void ClearCache() { cache.Clear(); resourceCache.Clear(); }
        public static Clip Get(int index)
        {
            if (index < 0 || index >= 4) throw new ArgumentOutOfRangeException(nameof(index));
            if (cache.TryGetValue(index, out var clip)) return clip;
            return cache[index] = GetResource(Path(index));
        }
        public static Clip GetResource(string resource)
        {
            if (resourceCache.TryGetValue(resource, out var clip)) return clip;
            var frames = Resources.LoadAll<Sprite>(resource);
            var anchors = Resources.Load<TextAsset>(resource + "_Metrics");
            if (anchors == null || frames.Length != Frames * 6) throw new InvalidOperationException("Incomplete mounted atlas: " + resource);
            clip = new Clip { Anchors = JsonUtility.FromJson<Metrics>(anchors.text) };
            if (clip.Anchors.bodyHeight <= 0 || clip.Anchors.ground.Length != 48 || clip.Anchors.runOffsets.Length != 49) throw new InvalidOperationException("Invalid mounted anchors.");
            for (var direction = 0; direction < 3; direction++)
            {
                clip.Walk[direction] = new Sprite[Frames]; clip.Attack[direction] = new Sprite[Frames];
                var suffix = new[] { "front_", "side_", "back_" }[direction];
                foreach (var sprite in frames)
                {
                    var walk = sprite.name.StartsWith("walk" + suffix, StringComparison.Ordinal);
                    var attack = sprite.name.StartsWith("attack" + suffix, StringComparison.Ordinal);
                    if (!walk && !attack) continue;
                    var prefix = (walk ? "walk" : "attack") + suffix;
                    if (int.TryParse(sprite.name.Substring(prefix.Length), out var frame) && frame >= 0 && frame < Frames)
                        (walk ? clip.Walk[direction] : clip.Attack[direction])[frame] = sprite;
                }
                for (var frame = 0; frame < Frames; frame++)
                    if (clip.Walk[direction][frame] == null || clip.Attack[direction][frame] == null)
                        throw new InvalidOperationException("Missing mounted pose: " + suffix + frame);
            }
            return resourceCache[resource] = clip;
        }
        public static Mesh Silhouette(Sprite source, Metrics data)
        {
            var index = Array.IndexOf(data.names, source.name);
            if (index < 0) throw new InvalidOperationException("Missing mounted silhouette.");
            var first = data.runOffsets[index]; var end = data.runOffsets[index + 1];
            var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var colors = new List<Color32>(); var triangles = new List<int>();
            for (var i = first; i < end; i += 3)
            {
                var start = vertices.Count;
                for (var c = 0; c < 4; c++)
                {
                    var pixel = new Vector2(c < 2 ? data.runs[i + 1] : data.runs[i + 2], data.runs[i] + (c == 1 || c == 2 ? 1 : 0));
                    vertices.Add((pixel - source.pivot) / source.pixelsPerUnit);
                    uv.Add((source.rect.position + pixel) / new Vector2(source.texture.width, source.texture.height));
                    colors.Add(new Color32(255, 255, 255, 255));
                }
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
            }
            var mesh = new Mesh { name = "Mounted silhouette " + source.name, hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds(); return mesh;
        }
    }
}
