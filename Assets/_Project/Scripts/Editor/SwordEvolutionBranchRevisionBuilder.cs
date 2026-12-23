using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Editor
{
    public static class SwordEvolutionBranchRevisionBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        public const string LongSwordId = "weapon.sword.long";
        public const string LongRecipeId = "evolution.sword.long";
        public const string BaseDescription = "최초 전방 60° · 거리 1.35 · 강화마다 피해량·공격 속도 +10% · 사거리 +5% (합산) · Lv5 이후 별도 진화 선택";
        public const string SpecialWeaponDescription = "2회 공격마다 전방 90° 푸른 관통 검기 / 순차 낙뢰 4발 교대 · 각 피해 100% · 사거리 1.5배";
        private const string LongDescription = "진화 직전 환도 범위 +50% · 2회 연속 베기 · 기존 피해량·공격 속도 보너스 유지";
        private const string LongRecipeDescription = "환도 Lv5 + 공격력 Lv3 · 범위 +50% · 2회 연속 베기";
        private const string SpecialRecipeDescription = "환도 Lv5 + 공격력 Lv3 + 행운 Lv3 · 2회 공격마다 90° 검기 / 순차 낙뢰 4발 교대";

        public static void ApplyFromCommandLine()
        {
            ApplyData();
            ContentRegistryValidator.ValidateAll();
            Debug.Log("Sword evolution branches applied: Hwando stays Hwando through Lv5; Longsword=5/3, Saingeom=5/3/3.");
        }

        public static void ApplyData()
        {
            var sword = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_Sword.asset");
            var attack = AssetDatabase.LoadAssetAtPath<PassiveData>(Root + "Passive_AttackPower.asset");
            var luck = AssetDatabase.LoadAssetAtPath<PassiveData>(Root + "Passive_Luck.asset");
            var special = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(Root + "Evolution_SwordAttackPower.asset");
            if (sword == null || attack == null || luck == null || special == null) throw new System.InvalidOperationException("Missing sword evolution definitions.");
            var longSword = LoadOrCreate<WeaponData>("Weapon_YiSunSinLongSword.asset");
            var so = new SerializedObject(longSword);
            Identify(so, LongSwordId);
            so.FindProperty("debugDisplayName").stringValue = "쌍룡검";
            so.FindProperty("debugLevelUpDescription").stringValue = LongDescription;
            // Runtime evolution inherits the attained sword's complete stat layers, then adds range x1.5.
            so.FindProperty("damage").floatValue = sword.Damage * 1.4f;
            so.FindProperty("cooldown").floatValue = sword.Cooldown / 1.4f;
            so.FindProperty("range").floatValue = sword.Range * (1f + sword.LevelUpRangeBonus * 4f) * 1.5f;
            so.FindProperty("arcDegrees").floatValue = 90f;
            so.FindProperty("maxLevel").intValue = 1;
            so.FindProperty("levelUpEffectValue").floatValue = 0;
            so.FindProperty("behaviour").enumValueIndex = (int)WeaponBehaviourType.SwordArc;
            Save(so);
            var ordinary = LoadOrCreate<WeaponEvolutionData>("Evolution_YiSunSinLongSword.asset");
            so = new SerializedObject(ordinary); Identify(so, LongRecipeId);
            ConfigureRecipe(so, sword, attack, longSword, null);
            so.FindProperty("debugDisplayName").stringValue = "쌍룡검";
            so.FindProperty("debugDescription").stringValue = LongRecipeDescription; Save(so);
            so = new SerializedObject(special);
            ConfigureRecipe(so, sword, attack, special.EvolvedWeapon, luck);
            so.FindProperty("debugDescription").stringValue = SpecialRecipeDescription; Save(so);
            so = new SerializedObject(special.EvolvedWeapon); so.FindProperty("debugLevelUpDescription").stringValue = SpecialWeaponDescription; Save(so);
            so = new SerializedObject(sword); so.FindProperty("debugLevelUpDescription").stringValue = BaseDescription; Save(so);

            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { Root.TrimEnd('/') }))
            {
                var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid));
                if (stage.EvolutionPool.Contains(ordinary)) continue;
                so = new SerializedObject(stage); var pool = so.FindProperty("evolutionPool"); var count = pool.arraySize;
                pool.arraySize++; pool.GetArrayElementAtIndex(count).objectReferenceValue = ordinary; Save(so);
            }
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(Root + "ContentRegistry_Prototype.asset");
            so = new SerializedObject(registry); var definitions = so.FindProperty("definitions");
            foreach (var definition in new ContentDefinition[] { longSword, ordinary })
            {
                if (registry.Definitions.Contains(definition)) continue;
                var count = definitions.arraySize; definitions.arraySize++;
                definitions.GetArrayElementAtIndex(count).objectReferenceValue = definition;
            }
            Save(so); registry.Rebuild(); EditorUtility.SetDirty(registry);
            SetLocalizedDescriptions(); AssetDatabase.SaveAssets(); PrototypeLocalization.ClearCache();
        }

        public static void SetLocalizedDescriptions()
        {
            var ko = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_ko.asset");
            var en = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_en.asset");
            if (ko == null || en == null) return;
            ko.AddEntry("weapon.sword.description", BaseDescription);
            en.AddEntry("weapon.sword.description", "Starts at 60 degrees / 1.35 reach; damage and attack speed +10%, reach +5% per upgrade (additive); separate evolution after Lv5");
            ko.AddEntry("weapon.sword.evolved.description", SpecialWeaponDescription);
            en.AddEntry("weapon.sword.evolved.description", "Every 2 attacks alternate a 90-degree blue piercing wave and 4 sequential sky strikes; each deals 100% damage at 1.5x reach");
            ko.AddEntry(LongSwordId + ".name", "쌍룡검"); en.AddEntry(LongSwordId + ".name", "Ssangryonggeom");
            ko.AddEntry(LongSwordId + ".description", LongDescription);
            en.AddEntry(LongSwordId + ".description", "Range +50% relative to the attained Hwando; two successive slashes, retaining damage and attack speed bonuses");
            ko.AddEntry(LongRecipeId + ".name", "쌍룡검"); en.AddEntry(LongRecipeId + ".name", "Ssangryonggeom");
            ko.AddEntry(LongRecipeId + ".description", LongRecipeDescription);
            en.AddEntry(LongRecipeId + ".description", "Hwando Lv5 + Attack Lv3; range +50%, two successive slashes");
            ko.AddEntry("evolution.sword.attack_power.description", SpecialRecipeDescription);
            en.AddEntry("evolution.sword.attack_power.description", "Hwando Lv5 + Attack Lv3 + Luck Lv3; alternate a 90-degree wave and 4 sequential lightning strikes every 2 attacks");
            EditorUtility.SetDirty(ko); EditorUtility.SetDirty(en);
            // Adding new keys also changes the shared ID/key map. Persist it with the locale tables.
            EditorUtility.SetDirty(ko.SharedData); EditorUtility.SetDirty(en.SharedData);
        }

        private static void ConfigureRecipe(SerializedObject so, WeaponData sword, PassiveData attack, WeaponData target, PassiveData luck)
        {
            so.FindProperty("sourceWeapon").objectReferenceValue = sword;
            so.FindProperty("requiredWeaponLevel").intValue = 5;
            so.FindProperty("requiredPassive").objectReferenceValue = attack;
            so.FindProperty("requiredPassiveLevel").intValue = 3;
            so.FindProperty("additionalRequiredPassive").objectReferenceValue = luck;
            so.FindProperty("additionalRequiredPassiveLevel").intValue = 3;
            so.FindProperty("evolvedWeapon").objectReferenceValue = target;
            so.FindProperty("consumedWeapon").objectReferenceValue = null;
        }
        private static void Identify(SerializedObject so, string id)
        {
            so.FindProperty("id").stringValue = id; so.FindProperty("nameLocalizationKey").stringValue = id + ".name";
            so.FindProperty("descriptionLocalizationKey").stringValue = id + ".description";
        }
        private static void Save(SerializedObject so) { so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(so.targetObject); }
        private static T LoadOrCreate<T>(string name) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Root + name);
            if (asset == null) { asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, Root + name); }
            return asset;
        }
    }
}
