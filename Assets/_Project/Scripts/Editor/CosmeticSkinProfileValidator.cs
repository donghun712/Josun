using System;
using Joseon.Gameplay.Player;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class CosmeticSkinProfileValidator
    {
        // Existing body meshes use the original silhouette runs. A direct atlas skin
        // must keep alpha exactly; a new silhouette needs a separately rebuilt visual mesh.
        public static void Validate(CosmeticSkinProfile profile)
        {
            profile.Validate();
            foreach (var pair in profile.Textures)
            {
                var original = ReadPixels(pair.source); var replacement = ReadPixels(pair.replacement);
                var mask = pair.overlayMask == null ? null : ReadPixels(pair.overlayMask);
                for (var i = 0; i < original.Length; i++)
                    if (original[i].a != replacement[i].a)
                        throw new InvalidOperationException("알파 마스크가 변경되었습니다: " + pair.source.name + " pixel " + i + ". 단순 스킨 교체는 실루엣을 유지해야 합니다. 새 실루엣은 시각 메시만 다시 제작하세요.");
                if (mask != null)
                    for (var i = 0; i < original.Length; i++)
                        if (mask[i].r < 128 && (original[i].r != replacement[i].r || original[i].g != replacement[i].g || original[i].b != replacement[i].b))
                            throw new InvalidOperationException("허용 교체 영역 마스크 밖의 픽셀이 변경되었습니다: " + pair.source.name + " pixel " + i);
            }
        }
        public static Color32[] ReadPixels(Texture2D texture)
        {
            if (texture.isReadable) return texture.GetPixels32();
            var rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active; var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            try { Graphics.Blit(texture, rt); RenderTexture.active = rt; copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0); copy.Apply(); return copy.GetPixels32(); }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.DestroyImmediate(copy); }
        }
        [MenuItem("Joseon/Cosmetics/Validate All Skin Profiles")]
        public static void ValidateAll()
        {
            var assets = AssetDatabase.FindAssets("t:CosmeticSkinProfile");
            foreach (var guid in assets) Validate(AssetDatabase.LoadAssetAtPath<CosmeticSkinProfile>(AssetDatabase.GUIDToAssetPath(guid)));
            Debug.Log("Cosmetic skin profiles validated: " + assets.Length);
        }
    }
}
