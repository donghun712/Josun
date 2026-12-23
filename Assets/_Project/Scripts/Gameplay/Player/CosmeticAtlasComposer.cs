using UnityEngine;

namespace Joseon.Gameplay.Player
{
    public static class CosmeticAtlasComposer
    {
        public static Texture2D Compose(Texture2D original, Texture2D body, Texture2D weapon, Texture2D mask, Color bodyTint, Color weaponTint, Texture2D bodyMask = null)
        {
            // Compose once per atlas/skin combination. Integer pixel comparison avoids
            // shader sampling/color-space differences changing untouched outfit pixels.
            var sourcePixels = ReadPixels(original); var bodyPixels = body == null ? sourcePixels : ReadPixels(body);
            var weaponPixels = weapon == null ? sourcePixels : ReadPixels(weapon); var maskPixels = mask == null ? null : ReadPixels(mask);
            var bodyMaskPixels = bodyMask == null ? null : ReadPixels(bodyMask);
            var output = new Color32[sourcePixels.Length];
            for (var i = 0; i < output.Length; i++)
            {
                var s = sourcePixels[i]; var w = weaponPixels[i];
                var useWeapon = weapon != null && (maskPixels == null ? w.r != s.r || w.g != s.g || w.b != s.b : maskPixels[i].r >= 128);
                var useBody = bodyMaskPixels == null || bodyMaskPixels[i].r >= 128;
                var value = useWeapon ? w : useBody ? bodyPixels[i] : s;
                var tint = useWeapon ? weaponTint : useBody ? bodyTint : Color.white;
                output[i] = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(value.r * tint.r), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(value.g * tint.g), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(value.b * tint.b), 0, 255), s.a);
            }
            var result = new Texture2D(original.width, original.height, TextureFormat.RGBA32, false) { name = original.name + " cosmetic composite", filterMode = original.filterMode };
            result.SetPixels32(output); result.Apply(); return result;
        }
        public static Color32[] ReadPixels(Texture2D texture)
        {
            if (texture.isReadable) return texture.GetPixels32();
            var rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32); var previous = RenderTexture.active;
            var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            try { Graphics.Blit(texture, rt); RenderTexture.active = rt; copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0); copy.Apply(); return copy.GetPixels32(); }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt); Release(copy); }
        }
        private static void Release(Object value) { if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value); }
    }
}
