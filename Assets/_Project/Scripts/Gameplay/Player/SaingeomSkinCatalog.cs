using System;
using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    // Geometry-only replacement. Original animation textures, torso pivots and gait stay intact.
    public static class SaingeomSkinCatalog
    {
        [Serializable] public sealed class Sheet { public Pose[] poses; }
        [Serializable] public sealed class Pose
        {
            public string name; public Vector2 guard, direction; public float bladeLength;
            public int[] runs, detailRuns;
        }
        private static readonly Dictionary<string, Sheet> sheets = new Dictionary<string, Sheet>();
        public static Sprite Sword => Resources.Load<Sprite>("PrototypeArt/Weapon_Saingeom_v1");
        public static void ClearCache() => sheets.Clear();
        internal static System.Collections.IEnumerator PrepareSwordSkins()
        {
            // Prime one pose table per frame while the player is still at the briefing.
            foreach (var key in new[] { "Player_Sword_Walk_v5", "Player_Sword_SideWalk_Test_v4", "Attack_Sword_v5" })
            {
                if (sheets.ContainsKey(key)) continue;
                var request = Resources.LoadAsync<TextAsset>("Saingeom/" + key);
                yield return request;
                if (!sheets.ContainsKey(key) && request.asset is TextAsset text)
                    sheets[key] = JsonUtility.FromJson<Sheet>(text.text);
            }
            yield return Resources.LoadAsync<Sprite>("PrototypeArt/Weapon_Ssangryonggeom_Single_v1");
            yield return Resources.LoadAsync<Sprite>("PrototypeArt/Weapon_Saingeom_v1");
        }
        public static Pose Get(Sprite sprite)
        {
            if (sprite == null) return null;
            var key = sprite.texture.name;
            if (!sheets.TryGetValue(key, out var sheet))
            {
                var text = Resources.Load<TextAsset>("Saingeom/" + key);
                sheets[key] = sheet = text == null ? null : JsonUtility.FromJson<Sheet>(text.text);
            }
            if (sheet == null) return null;
            foreach (var pose in sheet.poses) if (pose.name == sprite.name) return pose;
            return null;
        }
        public static Mesh Body(Sprite sprite, bool details = false)
        {
            var pose = Get(sprite); if (pose == null) return null;
            var runs = details ? pose.detailRuns : pose.runs;
            var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>(); var colors = new List<Color32>();
            for (var i = 0; i < runs.Length; i += 3)
            {
                var start = vertices.Count;
                for (var c = 0; c < 4; c++)
                {
                    var pixel = new Vector2(c < 2 ? runs[i + 1] : runs[i + 2], runs[i] + (c == 1 || c == 2 ? 1 : 0));
                    vertices.Add((pixel - sprite.pivot) / sprite.pixelsPerUnit);
                    uv.Add((sprite.rect.position + pixel) / new Vector2(sprite.texture.width, sprite.texture.height));
                    colors.Add(new Color32(255, 255, 255, 255));
                }
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
            }
            var mesh = new Mesh { name = "Saingeom body " + sprite.name, hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds(); return mesh;
        }
    }
}
