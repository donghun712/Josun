using System;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Progression;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class PrototypeSpiritFlameRevisionBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private const string Art = "Assets/_Project/Resources/PrototypeArt/Weapon_SpiritFlame_v1.png";
        [MenuItem("Joseon/Apply Spirit Flame and Bow Fan Revision")]
        public static void ApplyFromCommandLine()
        {
            AssetDatabase.ImportAsset(Art, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(Art);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 256f;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 256; importer.SaveAndReimport();
            if (AssetDatabase.LoadAssetAtPath<Sprite>(Art) == null) throw new InvalidOperationException("Missing spirit flame sprite");
            ConfigureWisps(AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_coins.asset"), false);
            ConfigureWisps(AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_coinsEvolved.asset"), true);
            var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(Root + "Evolution_coins.asset");
            var recipeObject = new SerializedObject(recipe);
            recipeObject.FindProperty("requiredWeaponLevel").intValue = WeaponEvolutionData.PrototypeRequiredWeaponLevel;
            recipeObject.FindProperty("requiredPassiveLevel").intValue = WeaponEvolutionData.PrototypeRequiredPassiveLevel;
            recipeObject.FindProperty("debugDisplayName").stringValue = "임시 진화 도깨비불";
            recipeObject.FindProperty("debugDescription").stringValue = "임시 도깨비불 Lv5 + 임시 경험치 획득 Lv3 · 도깨비불 5개 · 적 투사체 상쇄";
            recipeObject.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(recipe);
            var bow = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_Bow.asset");
            var bowObject = new SerializedObject(bow);
            bowObject.FindProperty("debugLevelUpDescription").stringValue = "강화마다 화살 +1발 · 부채꼴 동시 발사";
            bowObject.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(bow);
            PrototypeLocalizationBuilder.Build();
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("Spirit flame revision applied: 1-5 wisps, temporary orbit, evolution-only projectile interception, symmetric bow fan. Legacy IDs and saves preserved.");
        }
        public static void ConfigureWisps(WeaponData data, bool evolved)
        {
            var so = new SerializedObject(data);
            so.FindProperty("debugDisplayName").stringValue = evolved ? "임시 진화 도깨비불" : "임시 도깨비불";
            so.FindProperty("debugLevelUpDescription").stringValue = evolved
                ? "도깨비불 5개 · 잠시 회전 · 적 투사체 상쇄" : "2초간 회전 · 강화마다 +1개 · 진화 후 적 탄막 상쇄";
            so.FindProperty("cancelsEnemyProjectiles").boolValue = evolved;
            so.FindProperty("projectileCount").intValue = evolved ? 5 : 1;
            so.FindProperty("levelUpEffect").enumValueIndex = (int)UpgradeType.ProjectileCount;
            so.FindProperty("levelUpEffectValue").floatValue = 1f;
            so.FindProperty("cooldown").floatValue = evolved ? 3.4f : 4.5f;
            so.FindProperty("effectDuration").floatValue = evolved ? 2.3f : 2f;
            so.FindProperty("tickInterval").floatValue = evolved ? .25f : .35f;
            so.FindProperty("secondarySize").floatValue = evolved ? .4f : .32f;
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(data);
        }
    }
}
