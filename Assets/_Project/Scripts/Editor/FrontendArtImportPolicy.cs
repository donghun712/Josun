using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public sealed class FrontendArtImportPolicy : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/_Project/Resources/Frontend/")) return;
            Configure((TextureImporter)assetImporter, assetPath);
        }
        private static void Configure(TextureImporter importer, string path)
        {
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false; importer.isReadable = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = path.Contains("/Stages/") ? 1024 : 2048;
            var portrait = path.Contains("/Portraits/");
            importer.textureCompression = portrait ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            importer.alphaSource = portrait ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = portrait;
        }
        public static void ApplyFromCommandLine()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Project/Resources/Frontend" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Configure(importer, path); importer.SaveAndReimport();
            }
            Debug.Log("Frontend texture import settings applied: preserve original aspect ratios.");
        }
    }
}
