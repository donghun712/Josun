using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Editor
{
    public static class TutorialPoisonShieldRevisionBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        public const string ShieldDescription = "1회 방어 · 재생 12초 · 강화마다 재생 속도 +10% (합산) · 중첩 없음\n방패 Lv5 + 방어력 Lv3 → 도깨비 방패 진화 선택";
        public const string DokkaebiDescription = "1회 방어 · 강화된 재생 속도 유지 · 희미한 도깨비 문양 · 파괴 시 작은 주변 넉백 · 중첩 없음";
        public const string ShieldEvolutionDescription = "방패 Lv5 + 방어력 Lv3 · 진화 선택 시 도깨비 방패 · 파괴 시 작은 주변 넉백";
        public const string GarlicDescription = "연한 보라색 독 지대 · 범위 내 지속 피해 · 기존 화염 지대 진화 능력치 유지";
        public static void ApplyFromCommandLine()
        {
            WihwadoTutorialRevisionBuilder.ApplyData();
            ApplyData(); ConfigureArtwork(); PrototypeLocalizationBuilder.Build();
            AssetDatabase.SaveAssets(); PrototypeLocalization.ClearCache();
            ContentRegistryValidator.ValidateAll();
            Debug.Log("Tutorial/Ming localization, garlic poison and separate shield Lv5 + Defense Lv3 evolution applied.");
        }
        public static void ApplyData()
        {
            SetText<WeaponData>("Weapon_fireEvolved", "마늘", "debugLevelUpDescription", GarlicDescription);
            SetText<WeaponEvolutionData>("Evolution_fire", "마늘", "debugDescription", "화염 지대 Lv5 + 지속시간 Lv3 · 연한 보라색 독 지대로 진화");
            SetText<WeaponData>("Weapon_Shield", "방패", "debugLevelUpDescription", ShieldDescription);
            ConfigureShieldEvolution();
        }
        private static void ConfigureShieldEvolution()
        {
            var source = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_Shield.asset");
            var passive = AssetDatabase.LoadAssetAtPath<PassiveData>(Root + "Passive_Defense.asset");
            if (source == null || passive == null) throw new System.InvalidOperationException("Shield/Defense source data is missing.");
            var weapon = Create<WeaponData>("Weapon_ShieldEvolved");
            EditorUtility.CopySerialized(source, weapon);
            weapon.name = "Weapon_ShieldEvolved";
            var so = new SerializedObject(weapon); Id(so, "weapon.shield.evolved");
            so.FindProperty("maxLevel").intValue = 1; so.FindProperty("levelUpEffectValue").floatValue = 0f;
            so.FindProperty("cooldown").floatValue = source.Cooldown / (1f + (source.MaxLevel - 1) * source.LevelUpAttackSpeedBonus);
            so.FindProperty("debugDisplayName").stringValue = "도깨비 방패";
            so.FindProperty("debugLevelUpDescription").stringValue = DokkaebiDescription; Save(so);
            var recipe = Create<WeaponEvolutionData>("Evolution_Shield"); so = new SerializedObject(recipe); Id(so, "evolution.shield");
            so.FindProperty("sourceWeapon").objectReferenceValue = source;
            so.FindProperty("requiredWeaponLevel").intValue = WeaponEvolutionData.PrototypeRequiredWeaponLevel;
            so.FindProperty("requiredPassive").objectReferenceValue = passive;
            so.FindProperty("requiredPassiveLevel").intValue = WeaponEvolutionData.PrototypeRequiredPassiveLevel;
            so.FindProperty("additionalRequiredPassive").objectReferenceValue = null;
            so.FindProperty("consumedWeapon").objectReferenceValue = null;
            so.FindProperty("evolvedWeapon").objectReferenceValue = weapon;
            so.FindProperty("debugDisplayName").stringValue = "도깨비 방패";
            so.FindProperty("debugDescription").stringValue = ShieldEvolutionDescription; Save(so);
            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { Root.TrimEnd('/') }))
            {
                var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid));
                so = new SerializedObject(stage); Append(so.FindProperty("evolutionPool"), recipe); Save(so);
            }
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(Root + "ContentRegistry_Prototype.asset");
            so = new SerializedObject(registry); Append(so.FindProperty("definitions"), weapon); Append(so.FindProperty("definitions"), recipe);
            Save(so); registry.Rebuild();
        }
        private static T Create<T>(string name) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Root + name + ".asset");
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, Root + name + ".asset"); return asset;
        }
        private static void Id(SerializedObject so, string id)
        {
            so.FindProperty("id").stringValue = id; so.FindProperty("nameLocalizationKey").stringValue = id + ".name";
            so.FindProperty("descriptionLocalizationKey").stringValue = id + ".description";
        }
        private static void Save(SerializedObject so) { so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(so.targetObject); }
        private static void Append(SerializedProperty list, Object item)
        {
            for (var i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == item) return;
            var index = list.arraySize; list.arraySize++; list.GetArrayElementAtIndex(index).objectReferenceValue = item;
        }
        private static void SetText<T>(string name, string title, string descriptionProperty, string description) where T : ScriptableObject
        {
            var data = AssetDatabase.LoadAssetAtPath<T>(Root + name + ".asset");
            if (data == null) return;
            var so = new SerializedObject(data);
            so.FindProperty("debugDisplayName").stringValue = title;
            so.FindProperty(descriptionProperty).stringValue = description;
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(data);
        }
        public static void ConfigureArtwork()
        {
            const string path = "Assets/_Project/Resources/PrototypeArt/Weapon_DokkaebiShield_v1.png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new System.InvalidOperationException("Dokkaebi shield source sprite is missing.");
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center; settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings); importer.spritePixelsPerUnit = 1024;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }
        public static void SetLocalizedStrings()
        {
            var ko = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_ko.asset");
            var en = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_en.asset");
            if (ko == null || en == null) return;
            var entries = new (string key, string ko, string en)[] {
                ("weapon.fire.evolved.name", "마늘", "Garlic"),
                ("weapon.fire.evolved.description", GarlicDescription, "Pale purple poison field · continuous area damage · retains the evolved Fire Area's stats"),
                ("evolution.fire.name", "마늘", "Garlic"),
                ("evolution.fire.description", "화염 지대 Lv5 + 지속시간 Lv3 · 연한 보라색 독 지대로 진화", "Fire Area Lv5 + Duration Lv3 · evolves into a pale purple poison field"),
                ("weapon.shield.dokkaebi.name", "도깨비 방패", "Dokkaebi Shield"),
                ("weapon.shield.evolved.name", "도깨비 방패", "Dokkaebi Shield"),
                ("weapon.shield.evolved.description", DokkaebiDescription, "Blocks one hit · retains upgraded recharge speed · faint Dokkaebi motif · tiny nearby knockback on break · never stacks"),
                ("evolution.shield.name", "도깨비 방패", "Dokkaebi Shield"),
                ("evolution.shield.description", ShieldEvolutionDescription, "Shield Lv5 + Defense Lv3 · choose evolution to obtain Dokkaebi Shield · tiny nearby knockback on break"),
                ("weapon.shield.description", ShieldDescription, "Blocks one hit · base recharge 12s · +10% recharge speed per upgrade (additive) · never stacks\nShield Lv5 + Defense Lv3 unlocks the Dokkaebi Shield evolution choice"),
                ("passive.duration.description", "화염·독 지대·불길·도깨비불 지속시간 +10% (합산)", "Fire / poison fields, fire trails and spirit flame duration +10% (additive)")
            };
            foreach (var e in entries) { ko.AddEntry(e.key, e.ko); en.AddEntry(e.key, e.en); }
            EditorUtility.SetDirty(ko); EditorUtility.SetDirty(en); EditorUtility.SetDirty(ko.SharedData); EditorUtility.SetDirty(en.SharedData);
        }
    }
}
