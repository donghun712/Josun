using System.IO;
using System.Linq;
using Joseon.Gameplay.Player;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Joseon.Editor
{
    public sealed class CombatSkinIndexBuilder : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) => Bake();
        [MenuItem("Tools/Joseon/Bake combat skin index")]
        public static void Bake()
        {
            const string path = "Assets/_Project/Resources/Cosmetics/CombatSkinIndex.json";
            var index = new CombatSkinIndex { entries = CosmeticSkinLibrary.Load().Skins.Select(s => new CombatSkinIndex.Entry {
                group = s.GroupId, id = s.Id, isDefault = s.IsDefault, hasChanges = s.Profiles.Any(p => p.HasChanges)
            }).ToArray() };
            var json = JsonUtility.ToJson(index, true);
            if (File.Exists(path) && File.ReadAllText(path) == json) return;
            File.WriteAllText(path, json);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }
    }
}
