using System;
using System.IO;
using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Progression;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Editor
{
    // Narrow, idempotent data migration; does not rebuild scenes or rebalance other content.
    public static class PrototypeWeaponRevisionBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private static bool Retired(ContentDefinition data) => data != null &&
            (data.Id.Value.StartsWith("weapon.hwacha", StringComparison.Ordinal) || data.Id.Value.StartsWith("evolution.hwacha", StringComparison.Ordinal));

        [MenuItem("Joseon/Apply Weapon Revision")]
        public static void ApplyFromCommandLine()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { Root.TrimEnd('/') }))
            {
                var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid));
                if (Retired(stage.StartingWeapon)) throw new InvalidOperationException("Unexpected retired starting weapon: " + stage.name);
                var serialized = new SerializedObject(stage);
                SetReferences(serialized.FindProperty("weaponPool"), stage.WeaponPool.Where(w => !Retired(w)).Cast<UnityEngine.Object>().ToArray());
                SetReferences(serialized.FindProperty("evolutionPool"), stage.EvolutionPool.Where(w => !Retired(w)).Cast<UnityEngine.Object>().ToArray());
                serialized.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(stage);
            }
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(Root + "ContentRegistry_Prototype.asset");
            var registryObject = new SerializedObject(registry);
            SetReferences(registryObject.FindProperty("definitions"), registry.Definitions.Where(d => !Retired(d)).Cast<UnityEngine.Object>().ToArray());
            registryObject.ApplyModifiedPropertiesWithoutUndo(); registry.Rebuild(); EditorUtility.SetDirty(registry);

            var bow = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_Bow.asset");
            var bowObject = new SerializedObject(bow);
            bowObject.FindProperty("projectileCount").intValue = 1;
            bowObject.FindProperty("levelUpEffect").enumValueIndex = (int)UpgradeType.ProjectileCount;
            bowObject.FindProperty("levelUpEffectValue").floatValue = 1;
            bowObject.FindProperty("debugLevelUpDescription").stringValue = "강화마다 화살 +1발 · 부채꼴 동시 발사";
            bowObject.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(bow);
            var evolved = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_BowEvolved.asset");
            var evolvedObject = new SerializedObject(evolved);
            evolvedObject.FindProperty("projectileCount").intValue = 1;
            evolvedObject.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(evolved);

            // Remove entries in both locales before removing their shared keys.
            var tables = new[] { "ko", "en" }.Select(locale => AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_" + locale + ".asset")).ToArray();
            var shared = tables[0].SharedData;
            var removedKeys = shared.Entries.Where(entry => entry.Key.StartsWith("weapon.hwacha", StringComparison.Ordinal)
                || entry.Key.StartsWith("evolution.hwacha", StringComparison.Ordinal)).Select(entry => entry.Key).ToArray();
            foreach (var table in tables)
            {
                foreach (var key in removedKeys) table.RemoveEntry(key);
                EditorUtility.SetDirty(table);
            }
            foreach (var key in removedKeys) shared.RemoveKey(key);
            EditorUtility.SetDirty(shared);
            AssetDatabase.SaveAssets();
            PrototypeLocalizationBuilder.Build();

            // Preserve recoverable copies outside Assets before removing obsolete content.
            foreach (var path in new[] { Root + "Weapon_hwacha.asset", Root + "Weapon_hwachaEvolved.asset", Root + "Evolution_hwacha.asset",
                "Assets/_Project/Resources/PlayerMotion/Attack_Hwacha_v5.png", "Assets/_Project/Resources/PlayerMotion/Attack_Hwacha_v5_Metrics.json" })
                ArchiveAsset(path);
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("Weapon revision applied: 7 families, 7 evolutions, bow +1 arrow, primary-weapon body animation only. Other balance and saves preserved.");
        }

        private static void SetReferences(SerializedProperty property, UnityEngine.Object[] values)
        {
            property.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
        private static void ArchiveAsset(string path)
        {
            if (!File.Exists(path)) return;
            var absolute = Path.GetFullPath(path);
            var projectRoot = Path.GetFullPath("Assets") + Path.DirectorySeparatorChar;
            if (!absolute.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Refusing archive outside Assets.");
            var backup = Path.GetFullPath(Path.Combine("RetiredContent/Hwacha", Path.GetFileName(path)));
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            if (!File.Exists(backup)) File.Copy(absolute, backup);
            if (File.Exists(absolute + ".meta") && !File.Exists(backup + ".meta")) File.Copy(absolute + ".meta", backup + ".meta");
            if (!AssetDatabase.DeleteAsset(path)) throw new InvalidOperationException("Could not retire asset: " + path);
        }
    }
}
