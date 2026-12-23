using System;
using System.Linq;
using Joseon.Gameplay.Player;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class CosmeticSkinLibraryBuilder
    {
        public const string Root = "Assets/_Project/Resources/Cosmetics";
        public static void BuildDefaults(MotionSkinTemplateCatalog catalog)
        {
            Folder(Root + "/Defaults");
            foreach (var group in catalog.Templates.GroupBy(t => CosmeticSkinLibrary.GroupFor(t.Id)))
            {
                var path = Root + "/Defaults/" + group.Key.Replace('.', '_') + ".asset";
                var definition = AssetDatabase.LoadAssetAtPath<CosmeticSkinDefinition>(path);
                if (definition == null) { definition = ScriptableObject.CreateInstance<CosmeticSkinDefinition>(); AssetDatabase.CreateAsset(definition, path); }
                definition.Configure("skin.default." + group.Key, group.First().DisplayName + " 기본", group.Key, true,
                    group.Select(t => AssetDatabase.LoadAssetAtPath<CosmeticSkinProfile>(MotionSkinTemplateBuilder.Root + "/Defaults/" + t.Id.Replace('.', '_') + ".asset")).ToArray());
                EditorUtility.SetDirty(definition);
            }
            RefreshLibrary();
        }
        [MenuItem("Joseon/Cosmetics/Refresh Skin Library")]
        public static void RefreshLibrary()
        {
            Folder(Root);
            var library = AssetDatabase.LoadAssetAtPath<CosmeticSkinLibrary>(Root + "/Library.asset");
            if (library == null) { library = ScriptableObject.CreateInstance<CosmeticSkinLibrary>(); AssetDatabase.CreateAsset(library, Root + "/Library.asset"); }
            library.Configure(AssetDatabase.FindAssets("t:CosmeticSkinDefinition", new[] { "Assets/_Project" })
                .Select(g => AssetDatabase.LoadAssetAtPath<CosmeticSkinDefinition>(AssetDatabase.GUIDToAssetPath(g))).OrderBy(s => !s.IsDefault).ThenBy(s => s.Id).ToArray());
            library.Validate(); EditorUtility.SetDirty(library); AssetDatabase.SaveAssets();
        }
        public static CosmeticSkinDefinition CreateSkin(MotionSkinTemplate template)
        {
            RefreshLibrary(); var group = CosmeticSkinLibrary.GroupFor(template.Id);
            var original = CosmeticSkinLibrary.Load().Skins.Single(s => s.GroupId == group && s.IsDefault);
            const string userRoot = "Assets/_Project/Skins"; Folder(userRoot);
            var path = AssetDatabase.GenerateUniqueAssetPath(userRoot + "/" + group.Replace('.', '_') + "_Skin.asset");
            var profiles = original.Profiles.Select(p => {
                var copy = UnityEngine.Object.Instantiate(p); copy.name = p.name + " skin";
                AssetDatabase.CreateAsset(copy, AssetDatabase.GenerateUniqueAssetPath(userRoot + "/" + p.name + "_Profile.asset")); return copy;
            }).ToArray();
            var skin = ScriptableObject.CreateInstance<CosmeticSkinDefinition>();
            skin.Configure("skin.custom." + Guid.NewGuid().ToString("N"), template.DisplayName + " 스킨", group, false, profiles);
            AssetDatabase.CreateAsset(skin, path); RefreshLibrary(); Selection.activeObject = skin; return skin;
        }
        private static void Folder(string path)
        { if (AssetDatabase.IsValidFolder(path)) return; var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/'); Folder(parent); AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path)); }
    }
}
