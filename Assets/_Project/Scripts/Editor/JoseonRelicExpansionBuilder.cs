using System;
using System.IO;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Editor
{
    // Append-only migration. Never recreates stages, maps, character presets or save profiles.
    public static class JoseonRelicExpansionBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private static ContentRegistry registry;
        [MenuItem("Joseon/Apply Provisional Joseon Relics")]
        public static void ApplyFromCommandLine()
        {
            registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(Root + "ContentRegistry_Prototype.asset");
            var mapae = Passive("Mapae", "passive.projectile_speed", "마패", "Mapae", UpgradeType.ProjectileSpeed, .1f, 5,
                "투사체 속도 +10% · 사거리 불변", "Projectile speed +10% · unchanged reach");
            var phoenix = Passive("Phoenix", "passive.phoenix", "봉황", "Bonghwang", UpgradeType.Revival, 1, 3,
                "부활 +1회 · 체력 50% · 2초 무적", "+1 revival · 50% HP · 2s immunity");
            var regeneration = Passive("Regeneration", "passive.regeneration", "약첩", "Herbal Packet", UpgradeType.Regeneration, .2f, 5,
                "초당 체력 회복 +0.2", "+0.2 HP/s");
            var rocket = Weapon("Singijeon", "weapon.singijeon", "신기전", "Singijeon", WeaponBehaviourType.SingijeonRocket, 32, 2.8f, 7, .9f, 1, 5,
                "로켓 화살 폭발 · 강화마다 피해·범위 +10%");
            var bigRocket = Weapon("GreatSingijeon", "weapon.singijeon.evolved", "화차", "Hwacha", WeaponBehaviourType.SingijeonRocket, 45, 2.6f, 8, 1.35f, 3, 1,
                "로켓 화살 3발 · 폭발 범위 확대");
            var seal = Weapon("Eobo", "weapon.eobo", "어보", "Royal Seal", WeaponBehaviourType.RoyalSeal, 22, 3.2f, 5, 1.15f, 1, 5,
                "가까운 적 위치에 인장 낙하 · 20% 둔화 1초 · 강화마다 피해·범위 +10%");
            var decree = Weapon("RoyalDecree", "weapon.eobo.evolved", "왕명", "Royal Decree", WeaponBehaviourType.RoyalSeal, 40, 2.8f, 5.5f, 1.8f, 1, 1,
                "인장 범위 확대 · 45% 둔화 2초 · 보스 둔화 15%");
            var rocketRecipe = Evolution("SingijeonMapae", "evolution.singijeon.mapae", rocket, bigRocket, mapae);
            Localize(rocketRecipe.NameLocalizationKey, "화차", "Hwacha");
            var sealRecipe = Evolution("EoboLuck", "evolution.eobo.luck", seal, decree,
                AssetDatabase.LoadAssetAtPath<PassiveData>(Root + "Passive_Luck.asset"));
            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { "Assets/_Project" }))
            {
                var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid));
                if (stage.IsNavalStage) continue; // Keep the five-passive naval refit recipe and naval weapon pool isolated.
                var so = new SerializedObject(stage);
                Append(so.FindProperty("passivePool"), mapae); Append(so.FindProperty("passivePool"), phoenix); Append(so.FindProperty("passivePool"), regeneration);
                Append(so.FindProperty("weaponPool"), rocket); Append(so.FindProperty("weaponPool"), seal);
                Append(so.FindProperty("evolutionPool"), rocketRecipe); Append(so.FindProperty("evolutionPool"), sealRecipe); Save(so);
            }
            foreach (var name in new[] { "Mapae_v1", "Bonghwang_Gold_v2", "Yakcheop_v1", "Singijeon_v1", "Hwacha_v1", "Eobo_v1" }) ImportIcon(name);
            Localize("collectible.stat.projectile_speed", "투사체 속도", "Projectile speed");
            registry.Rebuild(); AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            PrototypeLocalization.ClearCache(); PrototypeItemIcons.ClearCache();
            MotionSkinTemplateBuilder.BuildFromCommandLine();
            Debug.Log("Joseon relics applied: three passives, two base weapons, two evolutions. No profile mutation.");
        }
        // Rename the existing evolution in place, retaining its ID, GUID and all combat stats.
        [MenuItem("Joseon/Apply Hwacha Name and Icon")]
        public static void ApplyHwachaFromCommandLine()
        {
            ImportIcon("Hwacha_v1");
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_GreatSingijeon.asset");
            var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(Root + "Evolution_SingijeonMapae.asset");
            if (weapon == null || recipe == null) throw new InvalidOperationException("Missing existing Singijeon evolution.");
            foreach (var item in new ScriptableObject[] { weapon, recipe })
            {
                var so = new SerializedObject(item); so.FindProperty("debugDisplayName").stringValue = "화차"; Save(so);
            }
            Localize(weapon.NameLocalizationKey, "화차", "Hwacha");
            Localize(recipe.NameLocalizationKey, "화차", "Hwacha");
            Localize(weapon.DescriptionLocalizationKey, "로켓 화살 3발 · 폭발 범위 확대", "3 rocket arrows · larger explosions");
            Localize(recipe.DescriptionLocalizationKey, "신기전 Lv5 + 마패 Lv3", "Singijeon Lv5 + Mapae Lv3");
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            PrototypeLocalization.ClearCache(); PrototypeItemIcons.ClearCache();
            MotionSkinTemplateBuilder.BuildFromCommandLine();
            Debug.Log("Hwacha name and dedicated cart icon applied. Existing evolution ID and combat values retained.");
        }
        private static void ImportIcon(string name)
        {
            var path = "Assets/_Project/Resources/PrototypeArt/ItemIcons_v2/" + name + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing provisional art " + path);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false; importer.isReadable = true; importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.filterMode = FilterMode.Point;
            importer.maxTextureSize = 512; importer.spritePixelsPerUnit = 512; importer.SaveAndReimport();
        }
        private static PassiveData Passive(string file, string id, string ko, string en, UpgradeType type, float value, int cap, string desc, string english)
        {
            var data = Asset<PassiveData>(Root + "Passive_" + file + ".asset"); var so = Identity(data, id, ko, en, desc, english);
            so.FindProperty("effect").enumValueIndex = (int)type; so.FindProperty("effectValue").floatValue = value;
            so.FindProperty("maxLevel").intValue = cap; so.FindProperty("debugDisplayName").stringValue = ko; so.FindProperty("debugDescription").stringValue = desc;
            Save(so); Register(data); return data;
        }
        private static WeaponData Weapon(string file, string id, string ko, string en, WeaponBehaviourType type, float damage, float cooldown, float range, float radius, int count, int cap, string desc)
        {
            var data = Asset<WeaponData>(Root + "Weapon_" + file + ".asset"); var so = Identity(data, id, ko, en, desc, "Provisional " + en);
            so.FindProperty("debugDisplayName").stringValue = ko; so.FindProperty("debugLevelUpDescription").stringValue = desc;
            so.FindProperty("behaviour").enumValueIndex = (int)type; so.FindProperty("damage").floatValue = damage;
            so.FindProperty("cooldown").floatValue = cooldown; so.FindProperty("range").floatValue = range;
            so.FindProperty("secondarySize").floatValue = radius; so.FindProperty("projectileCount").intValue = count;
            so.FindProperty("projectileSpeed").floatValue = 8; so.FindProperty("effectDuration").floatValue = cap == 1 ? 2 : 1;
            so.FindProperty("maxLevel").intValue = cap; so.FindProperty("levelUpEffectValue").floatValue = cap == 1 ? 0 : .1f;
            Save(so); Register(data); return data;
        }
        private static WeaponEvolutionData Evolution(string file, string id, WeaponData source, WeaponData evolved, PassiveData passive)
        {
            var data = Asset<WeaponEvolutionData>(Root + "Evolution_" + file + ".asset");
            var label = evolved.ToUpgradeDefinition().Title;
            var desc = source.ToUpgradeDefinition().Title + " Lv5 + " + passive.DebugDisplayName + " Lv3";
            var so = Identity(data, id, label, label, desc, desc);
            so.FindProperty("sourceWeapon").objectReferenceValue = source; so.FindProperty("evolvedWeapon").objectReferenceValue = evolved;
            so.FindProperty("requiredPassive").objectReferenceValue = passive;
            so.FindProperty("requiredWeaponLevel").intValue = 5; so.FindProperty("requiredPassiveLevel").intValue = 3;
            so.FindProperty("debugDisplayName").stringValue = label; so.FindProperty("debugDescription").stringValue = desc;
            Save(so); Register(data); return data;
        }
        private static SerializedObject Identity(ScriptableObject data, string id, string ko, string en, string desc, string english)
        {
            var so = new SerializedObject(data); so.FindProperty("id").stringValue = id;
            so.FindProperty("nameLocalizationKey").stringValue = id + ".name"; so.FindProperty("descriptionLocalizationKey").stringValue = id + ".description";
            Localize(id + ".name", ko, en); Localize(id + ".description", desc, english); return so;
        }
        private static void Localize(string key, string ko, string en)
        {
            foreach (var lang in new[] { "ko", "en" })
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_" + lang + ".asset");
                table.AddEntry(key, lang == "ko" ? ko : en); EditorUtility.SetDirty(table); EditorUtility.SetDirty(table.SharedData);
            }
        }
        private static T Asset<T>(string path) where T : ScriptableObject
        { var data = AssetDatabase.LoadAssetAtPath<T>(path); if (data != null) return data; data = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(data, path); return data; }
        private static void Register(UnityEngine.Object item) { var so = new SerializedObject(registry); Append(so.FindProperty("definitions"), item); Save(so); }
        private static void Append(SerializedProperty list, UnityEngine.Object item)
        { for (var i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == item) return; var n = list.arraySize++; list.GetArrayElementAtIndex(n).objectReferenceValue = item; }
        private static void Save(SerializedObject so) { so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(so.targetObject); }
    }
}
