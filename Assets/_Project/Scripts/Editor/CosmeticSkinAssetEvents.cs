using Joseon.Gameplay.Player;
using UnityEditor;
namespace Joseon.Editor
{
    public sealed class CosmeticSkinAssetEvents : AssetPostprocessor
    {
        private static bool pending;
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] from)
        {
            MotionSkinTemplatePreview.InvalidatePreviews();
            PlayerPortraitCatalog.Clear();
            var definitions = false;
            foreach (var path in deleted) if (path.StartsWith("Assets/_Project/Skins/") && path.EndsWith(".asset")) definitions = true;
            foreach (var path in moved) if (AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(CosmeticSkinDefinition)) definitions = true;
            foreach (var path in imported)
            {
                if (AssetDatabase.GetMainAssetTypeAtPath(path) != typeof(CosmeticSkinDefinition)) continue;
                var skin = AssetDatabase.LoadAssetAtPath<CosmeticSkinDefinition>(path);
                try { skin.Validate(); definitions = true; } catch { /* An unfinished draft is registered once all fields are valid. Build validation still rejects it. */ }
            }
            if (!definitions || pending) return; pending = true;
            EditorApplication.delayCall += () => { pending = false; CosmeticSkinLibraryBuilder.RefreshLibrary(); };
        }
    }
}
