using UnityEngine;
using UnityEngine.Rendering;

namespace Joseon.Gameplay.Prototype
{
    // Small code-native pixel silhouettes, shared by all pooled arrows and windup markers.
    // Rendering only: the leading arrow tip stays at the existing collision-sweep origin.
    public static class RangedProjectileArt
    {
        private static Sprite friendlyArrow, hostileArrow;
        public const int ArrowWidth = 64, ArrowHeight = 24;

        // Joseon bamboo arrows: natural feather, bamboo shaft, bindings and a slender
        // iron leaf-shaped point. The enemy's red binding is a gameplay cue, not a
        // claim that historical armies colour-coded their arrows this way.
        public static Color32[] CreateArrowPixels(bool hostile)
        {
            var mask = new bool[ArrowWidth * ArrowHeight];
            var pixels = new Color32[mask.Length];
            for (var y = 0; y < ArrowHeight; y++) for (var x = 0; x < ArrowWidth; x++)
            {
                var offset = Mathf.Abs(y - 11.5f);
                var featherWidth = x <= 10 ? 1f + (x - 3) * .65f : 5.55f - (x - 10) * .55f;
                var pointWidth = x <= 53 ? 1f + (x - 48) * .5f : .5f + (62 - x) * .4f;
                mask[y * ArrowWidth + x] = x >= 3 && x <= 17 && offset <= featherWidth
                    || x >= 2 && x <= 50 && offset <= 1.5f
                    || x >= 48 && x <= 62 && offset <= pointWidth;
            }
            var outline = new Color32(43, 35, 28, 255);
            var bambooLight = new Color32(214, 176, 111, 255);
            var bambooShade = new Color32(163, 119, 65, 255);
            var featherLight = new Color32(236, 225, 194, 255);
            var featherShade = new Color32(170, 149, 110, 255);
            var steelLight = new Color32(207, 204, 191, 255);
            var steelShade = new Color32(126, 123, 114, 255);
            var binding = hostile ? new Color32(177, 63, 43, 255) : new Color32(101, 68, 43, 255);
            for (var y = 0; y < ArrowHeight; y++) for (var x = 0; x < ArrowWidth; x++)
            {
                if (!mask[y * ArrowWidth + x]) continue;
                var edge = x == 0 || x == ArrowWidth - 1 || y == 0 || y == ArrowHeight - 1
                    || !mask[y * ArrowWidth + x - 1] || !mask[y * ArrowWidth + x + 1]
                    || !mask[(y - 1) * ArrowWidth + x] || !mask[(y + 1) * ArrowWidth + x];
                pixels[y * ArrowWidth + x] = edge ? outline
                    : x >= 48 ? (y >= 12 ? steelLight : steelShade)
                    : (x >= 18 && x <= 20 || x >= 45 && x <= 47) ? binding
                    : x <= 17 && Mathf.Abs(y - 11.5f) > 1.5f
                        ? ((x + y / 2) % 3 == 0 ? featherShade : featherLight)
                    : y >= 12 ? bambooLight : bambooShade;
            }
            return pixels;
        }

        public static Sprite Arrow(bool hostile)
        {
            var cached = hostile ? hostileArrow : friendlyArrow;
            if (cached != null) return cached;
            const int width = ArrowWidth, height = ArrowHeight;
            var pixels = CreateArrowPixels(hostile);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { name = hostile ? "Hostile Joseon bamboo arrow" : "Friendly Joseon bamboo arrow", filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
            texture.SetPixels32(pixels); texture.Apply(false, true);
            cached = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(62f / width, .5f), width);
            cached.name = texture.name;
            if (hostile) hostileArrow = cached; else friendlyArrow = cached;
            return cached;
        }
        public static void ApplyArrow(SpriteRenderer renderer, bool hostile, float hitRadius, float length = .88f, int order = 30004)
        {
            if (renderer == null) return; // Physics-only fixtures need no cosmetic objects.
            renderer.sprite = Arrow(hostile); renderer.color = Color.white;
            var parentScale = renderer.transform.parent == null ? Vector3.one : renderer.transform.parent.lossyScale;
            var size = renderer.sprite.bounds.size;
            renderer.transform.localScale = new Vector3(length / size.x / Mathf.Max(.001f, Mathf.Abs(parentScale.x)),
                Mathf.Clamp(hitRadius * 2f, .18f, .6f) / size.y / Mathf.Max(.001f, Mathf.Abs(parentScale.y)), 1f);
            var depth = renderer.GetComponent<SpriteDepthVisual>(); if (depth != null) depth.enabled = false;
            var group = renderer.GetComponent<SortingGroup>();
            if (group == null) group = renderer.gameObject.AddComponent<SortingGroup>();
            group.sortingOrder = order; group.sortAtRoot = true;
        }
    }
}
