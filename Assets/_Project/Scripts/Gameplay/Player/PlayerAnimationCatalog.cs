using System.Collections.Generic;
using Joseon.Gameplay.Data;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    public static class PlayerAnimationCatalog
    {
        public const int FramesPerClip = 6;
        public const string Root = "PlayerMotion/";
        public static readonly string[] CharacterNames = { "Sword", "Spear", "Bow", "Rifle" };
        public static readonly string[] AttackNames = { "Sword", "Spear", "Bow", "Rifle", "Coins", "Fire", "Explosion" };
        private static readonly Dictionary<string, Sprite[]> clips = new Dictionary<string, Sprite[]>();
        [System.Serializable] private class SilhouetteMetrics { public string[] names; public float[] heights; public int[] runOffsets; public int[] runs; }
        [System.Serializable] private sealed class BodyMetrics : SilhouetteMetrics { public int[] detailRunOffsets; public int[] detailRuns; }
        private static readonly Dictionary<string, SilhouetteMetrics> metrics = new Dictionary<string, SilhouetteMetrics>();
        public static string WalkPath(int index) => Root + "Player_" + CharacterNames[index] + "_Walk_v5";
        public static string AttackPath(WeaponBehaviourType behaviour) => (int)behaviour < AttackNames.Length ? Root + "Attack_" + AttackNames[(int)behaviour] + "_v5" : "";
        public static Sprite[] Walk(int index) => Load(WalkPath(index));
        public static ResourceRequest[] LoadSheetsAsync(Persistence.TemporaryCharacterDefinition character)
        {
            var walk = WalkPath(character.Index);
            var attack = AttackPath((WeaponBehaviourType)character.Index);
            return new[] {
                Resources.LoadAsync<Sprite>(character.SpriteResourcePath),
                Resources.LoadAsync<Shader>("ProductionArt/AttackMotion"),
                Resources.LoadAsync<Texture2D>(character.WalkSheetResourcePath),
                Resources.LoadAsync<Texture2D>(character.SideWalkResourcePath),
                Resources.LoadAsync<Texture2D>(walk), Resources.LoadAsync<TextAsset>(walk + "_Metrics"),
                Resources.LoadAsync<Texture2D>(attack), Resources.LoadAsync<TextAsset>(attack + "_Metrics")
            };
        }
        public static Sprite FrontPortrait(int index)
        {
            foreach (var frame in Walk(index))
                if (frame.name == "walkfront_0") return frame;
            return null;
        }
        public static Sprite[] Attack(WeaponBehaviourType behaviour) => string.IsNullOrEmpty(AttackPath(behaviour)) ? System.Array.Empty<Sprite>() : Load(AttackPath(behaviour));
        public static void ClearCache() { clips.Clear(); metrics.Clear(); MotionContactAlignment.Clear(); }
        public static float BodyPixels(Sprite source)
        {
            var data = Metrics(source);
            var index = System.Array.IndexOf(data.names, source.name);
            if (index < 0) throw new System.InvalidOperationException("Missing sprite body metrics: " + source.name);
            return data.heights[index];
        }
        internal static System.Collections.IEnumerator WarmEnemySheet(string path)
        {
            var name = path.Substring(path.LastIndexOf('/') + 1);
            if (metrics.ContainsKey(name)) yield break;
            var sheet = Resources.LoadAsync<Texture2D>(path);
            var request = Resources.LoadAsync<TextAsset>(path + "_Metrics");
            yield return request;
            if (request.asset is TextAsset asset && !metrics.ContainsKey(name))
            {
                // Unity assets and the shared cache stay on the main thread. Only parse the immutable string off-thread.
                var json = asset.text;
#if UNITY_WEBGL && !UNITY_EDITOR
                var parsed = JsonUtility.FromJson<SilhouetteMetrics>(json);
#else
                var parse = System.Threading.Tasks.Task.Run(() => JsonUtility.FromJson<SilhouetteMetrics>(json));
                while (!parse.IsCompleted) yield return null;
                var parsed = parse.GetAwaiter().GetResult();
#endif
                if (!metrics.ContainsKey(name)) metrics.Add(name, parsed);
            }
            if (!sheet.isDone) yield return sheet;
        }
        private static SilhouetteMetrics Metrics(Sprite source, bool detailsOnly = false)
        {
            var key = source.texture.name;
            if (!metrics.TryGetValue(key, out var data) || (detailsOnly && !(data is BodyMetrics)))
            {
                var root = key.StartsWith("Enemy_") ? "EnemyMotion/" : Root;
                var text = Resources.Load<TextAsset>(root + key + "_Metrics");
                if (text == null) throw new System.InvalidOperationException("Missing motion body metrics: " + key);
                metrics[key] = data = key.StartsWith("Enemy_") && !detailsOnly
                    ? JsonUtility.FromJson<SilhouetteMetrics>(text.text) : JsonUtility.FromJson<BodyMetrics>(text.text);
            }
            return data;
        }
        public static Mesh CreateSilhouetteMesh(Sprite source, Sprite target, bool detailsOnly = false)
        {
            var data = Metrics(source, detailsOnly); var index = System.Array.IndexOf(data.names, source.name);
            if (index < 0 || data.runOffsets == null) throw new System.InvalidOperationException("Missing motion silhouette mesh: " + source.name);
            var offsets = detailsOnly ? ((BodyMetrics)data).detailRunOffsets : data.runOffsets;
            var runs = detailsOnly ? ((BodyMetrics)data).detailRuns : data.runs;
            if (offsets == null || runs == null) throw new System.InvalidOperationException("Missing motion detail geometry: " + source.name);
            var first = offsets[index]; var end = offsets[index + 1];
            // Adjacent rows with identical horizontal coverage can share one quad.
            // UVs still sample the same source pixels; masks, pivots and contacts are unchanged.
            var spans = new List<RectInt>((end - first) / 3);
            var active = new Dictionary<ulong, int>();
            for (var offset = first; offset < end; offset += 3)
            {
                var y = runs[offset]; var left = runs[offset + 1]; var right = runs[offset + 2];
                var key = ((ulong)(uint)left << 32) | (uint)right;
                if (!Prototype.QualityPresentationStyle.Baseline && active.TryGetValue(key, out var existing) && spans[existing].yMax == y)
                { var span = spans[existing]; span.height++; spans[existing] = span; }
                else { active[key] = spans.Count; spans.Add(new RectInt(left, y, right - left, 1)); }
            }
            var quads = spans.Count;
            if (quads * 4 > ushort.MaxValue) throw new System.InvalidOperationException("Motion mesh is too large: " + source.name);
            var vertices = new Vector3[quads * 4]; var uv = new Vector2[quads * 4];
            var colors = new Color32[quads * 4]; var triangles = new int[quads * 6];
            var pivot = target.pivot;
            var ppu = target.pixelsPerUnit;
            var sourceRect = source.rect;
            var texture = source.texture;
            var width = texture.width;
            var height = texture.height;
            for (var i = 0; i < quads; i++)
            {
                var span = spans[i]; var y = span.yMin; var left = span.xMin; var right = span.xMax;
                var v = i * 4; var t = i * 6;
                for (var corner = 0; corner < 4; corner++)
                {
                    var pixel = new Vector2(corner < 2 ? left : right, corner == 1 || corner == 2 ? span.yMax : y);
                    vertices[v + corner] = (pixel - pivot) / ppu;
                    uv[v + corner] = new Vector2((sourceRect.x + pixel.x) / width,
                        (sourceRect.y + pixel.y) / height);
                    colors[v + corner] = new Color32(255, 255, 255, 255);
                }
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
                triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = "Motion silhouette " + source.name, hideFlags = HideFlags.DontSave };
            mesh.vertices = vertices; mesh.uv = uv; mesh.colors32 = colors; mesh.triangles = triangles;
            mesh.RecalculateBounds(); return mesh;
        }
        private static Sprite[] Load(string path)
        {
            if (!clips.TryGetValue(path, out var result)) clips[path] = result = Resources.LoadAll<Sprite>(path);
            return result;
        }
    }
}
