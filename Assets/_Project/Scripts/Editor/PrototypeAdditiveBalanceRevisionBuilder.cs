using Joseon.Gameplay.Data;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class PrototypeAdditiveBalanceRevisionBuilder
    {
        [MenuItem("Joseon/Apply Additive Weapon and Passive Balance")]
        public static void ApplyFromCommandLine()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:WeaponData", new[] { "Assets/_Project/Data/Prototype" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(guid));
                var serialized = new SerializedObject(data);
                if (data.MaxLevel > 1)
                {
                    string description = null;
                    switch (data.Behaviour)
                    {
                        case WeaponBehaviourType.SwordArc: description = "강화마다 피해량·공격 속도 +10% · 사거리 +5% (합산)"; break;
                        case WeaponBehaviourType.MatchlockShot: description = "강화마다 피해량 +10% (합산) · 관통 대상 +1명"; break;
                        case WeaponBehaviourType.FireArea: description = "강화마다 피해량·지속시간·범위 +10% (합산)"; break;
                        case WeaponBehaviourType.ThrownExplosion: description = "강화마다 피해량·범위 +10% (합산)"; break;
                    }
                    if (description != null)
                    {
                        serialized.FindProperty("levelUpEffectValue").floatValue = .1f;
                        serialized.FindProperty("debugLevelUpDescription").stringValue = description;
                    }
                }
                if (data.Behaviour == WeaponBehaviourType.MatchlockShot)
                {
                    serialized.FindProperty("penetrationTargetCount").intValue = data.MaxLevel > 1 ? 1 : 5;
                    if (data.MaxLevel == 1)
                        serialized.FindProperty("debugLevelUpDescription").stringValue = "사거리 9→11 · 강화된 관통 인원 유지";
                }
                serialized.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(data);
            }
            foreach (var guid in AssetDatabase.FindAssets("t:PassiveData", new[] { "Assets/_Project/Data/Prototype" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<PassiveData>(AssetDatabase.GUIDToAssetPath(guid));
                var serialized = new SerializedObject(data);
                if (data.Id.Value == "passive.magnetism")
                {
                    serialized.FindProperty("effectValue").floatValue = .1f;
                    serialized.FindProperty("debugDescription").stringValue = "경험치 흡인 범위 +10% (합산)";
                }
                if (data.Id.Value == "passive.attack_speed")
                    serialized.FindProperty("debugDescription").stringValue = "모든 무기 공격 속도 +10% (합산)";
                serialized.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(data);
            }
            PrototypeLocalizationBuilder.Build(); AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("Additive balance applied: sword/matchlock/fire/explosive 10%; magnetism 10%; matchlock targets 1..5, evolved 5. Weapon and passive layers multiply independently.");
        }
    }
}
