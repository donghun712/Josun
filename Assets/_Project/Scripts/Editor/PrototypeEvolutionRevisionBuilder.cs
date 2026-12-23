using Joseon.Gameplay.Data;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    // Only evolution thresholds and strings; leaves all weapon/passive effects and saves unchanged.
    public static class PrototypeEvolutionRevisionBuilder
    {
        [MenuItem("Joseon/Apply Guaranteed Level Five Evolutions")]
        public static void ApplyFromCommandLine()
        {
            var count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:WeaponEvolutionData", new[] { "Assets/_Project/Data/Prototype" }))
            {
                var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(AssetDatabase.GUIDToAssetPath(guid));
                var serialized = new SerializedObject(recipe);
                serialized.FindProperty("requiredWeaponLevel").intValue = WeaponEvolutionData.PrototypeRequiredWeaponLevel;
                serialized.FindProperty("requiredPassiveLevel").intValue = WeaponEvolutionData.PrototypeRequiredPassiveLevel;
                var description = serialized.FindProperty("debugDescription");
                description.stringValue = description.stringValue.Replace("Lv3 +", "Lv5 +").Replace("Lv2", "Lv3");
                serialized.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(recipe); count++;
            }
            PrototypeLocalizationBuilder.Build(); AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("Guaranteed evolution policy applied to " + count + " recipes: weapon Lv5 + paired passive Lv3; every ready evolution appears next level-up.");
        }
    }
}
