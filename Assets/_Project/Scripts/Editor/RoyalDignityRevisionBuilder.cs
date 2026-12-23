using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Editor
{
    // Labels only: preserve IDs, unlocks, existing ranks and all balance numbers.
    public static class RoyalDignityRevisionBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        [MenuItem("Joseon/Apply Royal Dignity and Damage Number Revision")]
        public static void ApplyFromCommandLine()
        {
            Label("Weapon_Gonryongpo", "곤룡포", "debugLevelUpDescription", RoyalAuraBalanceRevisionBuilder.RobeDescription);
            Label("Weapon_KingsAura", "왕의 위엄", "debugLevelUpDescription", RoyalAuraBalanceRevisionBuilder.AuraDescription);
            Label("Evolution_GonryongpoDefense", "왕의 위엄", "debugDescription", "곤룡포 Lv5 + 방어력 Lv3 · 왕의 위엄 · 범위 피해와 주기적 약한 넉백");
            SetLocalizedStrings(); WeaponCollectionCatalog.ClearCache(); PrototypeLocalization.ClearCache();
            AssetDatabase.SaveAssets(); MotionSkinTemplateBuilder.BuildFromCommandLine();
            Debug.Log("Royal Dignity labels, dragon motif and damage-number integration ready. Combat stats and stable IDs preserved.");
        }
        private static void Label(string file, string name, string descriptionField, string description)
        {
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(Root + file + ".asset");
            if (asset == null) throw new System.InvalidOperationException("Missing royal aura data: " + file);
            var so = new SerializedObject(asset); so.FindProperty("debugDisplayName").stringValue = name;
            so.FindProperty(descriptionField).stringValue = description; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(asset);
        }
        public static void SetLocalizedStrings()
        {
            var ko = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_ko.asset");
            var en = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_en.asset");
            var entries = new (string key, string ko, string en)[] {
                ("weapon.gonryongpo.description", RoyalAuraBalanceRevisionBuilder.RobeDescription, "Faint dragon aura · +10% damage/radius per rank · Gonryongpo Lv5 + Defense Lv3 -> Royal Dignity"),
                ("weapon.gonryongpo.evolved.name", "왕의 위엄", "Royal Dignity"),
                ("weapon.gonryongpo.evolved.description", RoyalAuraBalanceRevisionBuilder.AuraDescription, "Full-range dragon aura · slightly repels nearby enemies every 4 seconds"),
                ("evolution.gonryongpo.defense.name", "왕의 위엄", "Royal Dignity"),
                ("evolution.gonryongpo.defense.description", "곤룡포 Lv5 + 방어력 Lv3 · 왕의 위엄 · 범위 피해와 주기적 약한 넉백", "Gonryongpo Lv5 + Defense Lv3 · Royal Dignity · periodic slight repulsion")
            };
            foreach (var e in entries) { ko.AddEntry(e.key, e.ko); en.AddEntry(e.key, e.en); }
            EditorUtility.SetDirty(ko); EditorUtility.SetDirty(en); EditorUtility.SetDirty(ko.SharedData); EditorUtility.SetDirty(en.SharedData);
        }
        public static void BuildReviewedFromCommandLine()
        {
            RoyalAuraBalanceRevisionBuilder.RenderPreviewFromCommandLine();
            DamageNumberPreviewBuilder.RenderFromCommandLine();
            PrototypeWindowsBuild.BuildFromCommandLine();
        }
    }
}
