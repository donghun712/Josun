using System;
using Joseon.Gameplay.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Editor
{
    // Targeted text/data change only; never regenerates scenes, stages or equipment.
    public static class FlameHudSwordRevisionBuilder
    {
        public const string SwordDescription = "최초 전방 60° · 거리 1.35 · 강화마다 피해량·공격 속도 +10% · 사거리 +5% (합산) · Lv5 이후 별도 진화 선택";
        public const string SwordEnglish = "Front 60 degrees, reach 1.35; damage and attack speed +10%, reach +5% per upgrade (additive); evolution is a separate choice after Lv5";

        public static void ApplyFromCommandLine()
        {
            var sword = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/_Project/Data/Prototype/Weapon_Sword.asset");
            if (sword == null) throw new InvalidOperationException("Missing Hwando data.");
            var data = new SerializedObject(sword);
            data.FindProperty("debugLevelUpDescription").stringValue = SwordDescription;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(sword);
            Local("weapon.sword.description", SwordDescription, SwordEnglish);
            Local("weapon.naval.flame.description", "거북선 고유무장 Lv1 · 적 유무와 관계없이 5초마다 전방 60° 화염 · 0.8초 분사/최대 4회 피해",
                "Turtle innate Lv1; breathe a 60-degree flame every 5 seconds with or without enemies; 0.8s burst, up to 4 damage ticks");
            Local("naval.refitting", "거북선 개조 중…", "Refitting to Turtle Ship…");
            Local("hud.preparing_choices", "강화 선택 준비 중…", "Preparing upgrade choices…");
            AssetDatabase.SaveAssets();
            Joseon.Gameplay.Prototype.PrototypeLocalization.ClearCache();
            Debug.Log("Flame/HUD/sword revision applied without regenerating existing stages or weapon balance data.");
        }

        private static void Local(string key, string ko, string en)
        {
            foreach (var locale in new[] { "ko", "en" })
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_" + locale + ".asset");
                if (table == null) throw new InvalidOperationException("Missing locale " + locale);
                var entry = table.GetEntry(key) ?? table.AddEntry(key, locale == "ko" ? ko : en);
                entry.Value = locale == "ko" ? ko : en;
                EditorUtility.SetDirty(table); EditorUtility.SetDirty(table.SharedData);
            }
        }
    }
}
