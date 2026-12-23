using UnityEngine;
using UnityEngine.Rendering;

namespace Joseon.Gameplay.Prototype
{
    // Readable game-native iron balls, not modern explosive shells or glowing magic orbs.
    public static class NavalProjectileArt
    {
        private static Sprite ironBall;
        public static Texture2D OriginalTexture => ironBall == null ? null : ironBall.texture;
        public static void Apply(SpriteRenderer renderer, bool hostile, float size)
        {
            if (ironBall == null)
            {
                const int n = 24; var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
                var pixels = new Color[n * n];
                for (var y = 0; y < n; y++) for (var x = 0; x < n; x++)
                {
                    var p = new Vector2((x + .5f) / n - .5f, (y + .5f) / n - .5f);
                    if (p.magnitude > .47f) continue;
                    var light = Mathf.Clamp01(1 - Vector2.Distance(p, new Vector2(-.19f, .21f)) * 1.7f);
                    pixels[y * n + x] = p.magnitude > .40f ? new Color(.22f, .19f, .16f) : Color.Lerp(new Color(.34f, .33f, .30f), new Color(.94f, .88f, .73f), light);
                }
                texture.SetPixels(pixels); texture.Apply(false, true); ironBall = Sprite.Create(texture, new Rect(0, 0, n, n), Vector2.one * .5f, n);
            }
            renderer.sprite = ironBall; renderer.color = hostile ? new Color(1, .58f, .35f) : Color.white;
            renderer.transform.localScale = Vector3.one * size;
            renderer.sortingOrder = hostile ? PrototypeAttackTelegraph.HostileWarningOrder - 1 : 30004;
            var group = renderer.GetComponent<SortingGroup>();
            if (group == null) group = renderer.gameObject.AddComponent<SortingGroup>();
            group.sortingOrder = renderer.sortingOrder; group.sortAtRoot = true;
        }
    }
}
