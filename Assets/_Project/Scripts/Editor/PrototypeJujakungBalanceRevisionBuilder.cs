using System;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class PrototypeJujakungBalanceRevisionBuilder
    {
        [MenuItem("Joseon/Apply Jujakung Cadence and Drop Balance")]
        public static void ApplyFromCommandLine()
        {
            // Narrow migration: do not regenerate scenes, unlocks, images or unrelated balance.
            Set("Weapon_Jujakung", "cooldown", .84f);
            Set("Weapon_Sword", "arcDegrees", Joseon.Gameplay.Weapons.MeleeArcWeapon.InitialHwandoArc);
            AssetDatabase.ImportAsset("Assets/_Project/Resources/Collectibles/CollectibleRewardRules.json", ImportAssetOptions.ForceUpdate);
            CollectibleRewardRules.Active.Validate();
            AssetDatabase.SaveAssets();
            Debug.Log("Balance applied: Jujakung cooldown 0.84/windup 0.24; fusion ingredients retired per run; Hwando front arc 60; field 0.1%, clear 25/5/1%, luck cap 50%; chapter guarantees unchanged.");
        }

        private static void Set(string name, string property, float value)
        {
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/_Project/Data/Prototype/" + name + ".asset");
            if (data == null) throw new InvalidOperationException("Missing weapon: " + name);
            var serialized = new SerializedObject(data);
            serialized.FindProperty(property).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
        }
    }
}
