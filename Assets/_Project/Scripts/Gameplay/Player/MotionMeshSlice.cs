using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    // Geometry-only layering: keep original textures intact and avoid UV-warped feet.
    public static class MotionMeshSlice
    {
        public static Mesh FromSprite(Sprite sprite, Rect region)
        {
            var bounds = new Rect(-sprite.pivot / sprite.pixelsPerUnit, sprite.rect.size / sprite.pixelsPerUnit);
            return Build(new[] { bounds }, new[] { new Rect(sprite.rect.position / new Vector2(sprite.texture.width, sprite.texture.height),
                sprite.rect.size / new Vector2(sprite.texture.width, sprite.texture.height)) }, region, true);
        }
        public static Mesh Crop(Mesh source, Rect region, bool inside)
        {
            var vertices = source.vertices; var uv = source.uv;
            var bounds = new Rect[vertices.Length / 4]; var textures = new Rect[bounds.Length];
            for (var i = 0; i < bounds.Length; i++)
            {
                bounds[i] = Rect.MinMaxRect(vertices[i * 4].x, vertices[i * 4].y, vertices[i * 4 + 2].x, vertices[i * 4 + 2].y);
                textures[i] = Rect.MinMaxRect(uv[i * 4].x, uv[i * 4].y, uv[i * 4 + 2].x, uv[i * 4 + 2].y);
            }
            return Build(bounds, textures, region, inside);
        }
        private static Mesh Build(Rect[] bounds, Rect[] textures, Rect region, bool inside)
        {
            var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var colors = new List<Color32>(); var triangles = new List<int>();
            for (var i = 0; i < bounds.Length; i++)
            {
                var b = bounds[i];
                if (inside) Add(Rect.MinMaxRect(Mathf.Max(b.xMin, region.xMin), Mathf.Max(b.yMin, region.yMin),
                    Mathf.Min(b.xMax, region.xMax), Mathf.Min(b.yMax, region.yMax)), b, textures[i], vertices, uv, colors, triangles);
                else
                {
                    if (!b.Overlaps(region)) { Add(b, b, textures[i], vertices, uv, colors, triangles); continue; }
                    var left = Mathf.Max(b.xMin, region.xMin); var right = Mathf.Min(b.xMax, region.xMax);
                    Add(Rect.MinMaxRect(b.xMin, b.yMin, left, b.yMax), b, textures[i], vertices, uv, colors, triangles);
                    Add(Rect.MinMaxRect(right, b.yMin, b.xMax, b.yMax), b, textures[i], vertices, uv, colors, triangles);
                    Add(Rect.MinMaxRect(left, b.yMin, right, Mathf.Max(b.yMin, region.yMin)), b, textures[i], vertices, uv, colors, triangles);
                    Add(Rect.MinMaxRect(left, Mathf.Min(b.yMax, region.yMax), right, b.yMax), b, textures[i], vertices, uv, colors, triangles);
                }
            }
            var result = new Mesh { name = "Layered locomotion geometry", hideFlags = HideFlags.DontSave };
            if (vertices.Count > ushort.MaxValue) result.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            result.SetVertices(vertices); result.SetUVs(0, uv); result.SetColors(colors); result.SetTriangles(triangles, 0);
            result.RecalculateBounds(); return result;
        }
        private static void Add(Rect part, Rect source, Rect texture, List<Vector3> vertices, List<Vector2> uv, List<Color32> colors, List<int> triangles)
        {
            if (part.width <= .000001f || part.height <= .000001f) return;
            var start = vertices.Count;
            for (var corner = 0; corner < 4; corner++)
            {
                var p = new Vector2(corner < 2 ? part.xMin : part.xMax, corner == 1 || corner == 2 ? part.yMax : part.yMin);
                vertices.Add(p); uv.Add(texture.position + (p - source.position) / source.size * texture.size);
                colors.Add(new Color32(255, 255, 255, 255));
            }
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
        }
    }
}
