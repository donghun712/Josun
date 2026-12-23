using System.IO;
using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Joseon.Editor
{
    public static class PrototypeFusionRevisionBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private static T Load<T>(string name) where T : Object => AssetDatabase.LoadAssetAtPath<T>(Root + name + ".asset");
        private static T Create<T>(string name) where T : ScriptableObject
        { var data = Load<T>(name); if (data != null) return data; data = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(data, Root + name + ".asset"); return data; }
        private static void Id(SerializedObject so, string id)
        {
            so.FindProperty("id").stringValue = id; so.FindProperty("nameLocalizationKey").stringValue = id + ".name";
            so.FindProperty("descriptionLocalizationKey").stringValue = id + ".description";
        }
        private static void Save(SerializedObject so) { so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(so.targetObject); }

        [MenuItem("Joseon/Apply Jujakung Fusion and Duration Revision")]
        public static void ApplyFromCommandLine()
        {
            ConfigureAllData();
            // The canonical icon is imported by the historical icon pipeline.
            if (!System.IO.File.Exists("Assets/_Project/Resources/PrototypeArt/ItemIcons_v2/Jujakung.png"))
                throw new System.IO.FileNotFoundException("Missing Jujakung icon");
            PrototypeLocalizationBuilder.Build(); AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            ExportEffectPreview();
            Debug.Log("Fusion revision applied: duration passive; updated fire/wisp/matchlock pairs; evolved spear knockback 1.5; Jujakung consumes fire Lv5, piercing arrows and persistent fire paths; readable area effects.");
        }

        public static void ConfigureAllData()
        {
            var duration = Create<PassiveData>("Passive_Duration"); var so = new SerializedObject(duration); Id(so, "passive.duration");
            so.FindProperty("maxLevel").intValue = 5; so.FindProperty("effect").enumValueIndex = (int)UpgradeType.Duration;
            so.FindProperty("effectValue").floatValue = .1f; so.FindProperty("debugDisplayName").stringValue = "임시 지속시간";
            so.FindProperty("debugDescription").stringValue = "화염·불길·도깨비불 지속시간 +10% (합산)"; Save(so);
            Pair("Evolution_fire", duration, "임시 화염 지대 Lv5 + 임시 지속시간 Lv3");
            Pair("Evolution_coins", Load<PassiveData>("Passive_ExperienceGain"), "임시 도깨비불 Lv5 + 임시 경험치 획득 Lv3 · 진화 후 적 탄막 상쇄");
            Pair("Evolution_MatchlockMagnetism", Load<PassiveData>("Passive_MoveSpeed"), "임시 조총 Lv5 + 임시 이동 속도 Lv3");
            var spear = new SerializedObject(Load<WeaponData>("Weapon_SpearEvolved")); spear.FindProperty("knockbackDistance").floatValue = 1.5f; Save(spear);
            var weapon = Create<WeaponData>("Weapon_Jujakung"); so = new SerializedObject(weapon); Id(so, "weapon.jujakung");
            so.FindProperty("behaviour").enumValueIndex = (int)WeaponBehaviourType.BowProjectile;
            so.FindProperty("maxLevel").intValue = 1; so.FindProperty("levelUpEffectValue").floatValue = 0f;
            so.FindProperty("damage").floatValue = 34f; so.FindProperty("cooldown").floatValue = .84f;
            so.FindProperty("range").floatValue = 8f; so.FindProperty("secondarySize").floatValue = .22f;
            so.FindProperty("projectileSpeed").floatValue = 12f; so.FindProperty("projectileLifetime").floatValue = 2f;
            so.FindProperty("projectileCount").intValue = 3; so.FindProperty("leavesFireTrail").boolValue = true;
            so.FindProperty("fireTrailDamage").floatValue = 12f; so.FindProperty("effectDuration").floatValue = 1.5f;
            so.FindProperty("tickInterval").floatValue = .5f; so.FindProperty("debugDisplayName").stringValue = "임시 주작궁";
            so.FindProperty("debugLevelUpDescription").stringValue = "사거리 안의 적을 관통하는 화살 3발 · 경로 불길 기본 1.5초 유지"; Save(so);
            var recipe = Create<WeaponEvolutionData>("Evolution_Jujakung"); so = new SerializedObject(recipe); Id(so, "evolution.jujakung");
            so.FindProperty("sourceWeapon").objectReferenceValue = Load<WeaponData>("Weapon_Bow");
            so.FindProperty("requiredWeaponLevel").intValue = 5; so.FindProperty("requiredPassive").objectReferenceValue = Load<PassiveData>("Passive_AttackSpeed");
            so.FindProperty("requiredPassiveLevel").intValue = 3; so.FindProperty("evolvedWeapon").objectReferenceValue = weapon;
            so.FindProperty("consumedWeapon").objectReferenceValue = Load<WeaponData>("Weapon_fire");
            so.FindProperty("requiredConsumedWeaponLevel").intValue = 5;
            so.FindProperty("debugDisplayName").stringValue = "임시 주작궁 합성";
            so.FindProperty("debugDescription").stringValue = "활 Lv5 + 공격 속도 Lv3 + 화염 지대 Lv5 · 화염 지대를 소모하고 주작궁으로 합성"; Save(so);
            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { Root.TrimEnd('/') }))
            {
                var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid)); so = new SerializedObject(stage);
                Append(so.FindProperty("passivePool"), duration); Append(so.FindProperty("evolutionPool"), recipe); Save(so);
            }
            var registry = Load<ContentRegistry>("ContentRegistry_Prototype"); so = new SerializedObject(registry);
            Append(so.FindProperty("definitions"), duration); Append(so.FindProperty("definitions"), weapon); Append(so.FindProperty("definitions"), recipe);
            Save(so); registry.Rebuild();
            TutorialPoisonShieldRevisionBuilder.ApplyData();
        }
        private static void Append(SerializedProperty list, Object item)
        {
            for (var i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == item) return;
            var index = list.arraySize; list.arraySize++; list.GetArrayElementAtIndex(index).objectReferenceValue = item;
        }
        private static void Pair(string name, PassiveData passive, string description)
        {
            var so = new SerializedObject(Load<WeaponEvolutionData>(name)); so.FindProperty("requiredPassive").objectReferenceValue = passive;
            so.FindProperty("debugDescription").stringValue = description; Save(so);
        }
        private static void ExportEffectPreview()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Effect preview camera"); var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 5f; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.06f, .1f, .1f); cameraObject.transform.position = new Vector3(0, 0, -10);
            void Label(string text, float x)
            {
                var actor = new GameObject(text); actor.transform.position = new Vector3(x, 3.2f, 0f);
                var label = actor.AddComponent<TextMesh>(); label.text = text; label.fontSize = 44; label.characterSize = .14f; label.anchor = TextAnchor.MiddleCenter;
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); actor.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            }
            var owner = new GameObject("Preview owner"); owner.AddComponent<Joseon.Gameplay.Player.PlayerFacing>();
            foreach (var entry in new[] { (X: -8f, Explosion: false), (X: -2f, Explosion: true) })
            {
                var actor = new GameObject("Effect preview"); actor.transform.position = new Vector3(entry.X, 0, 0);
                var visual = actor.AddComponent<WeaponEffectVisual>(); visual.Configure(1.8f, entry.Explosion); visual.Advance(.9f, .75f, 3f, entry.Explosion);
            }
            owner.transform.position = new Vector3(3f, -1f, 0f); var bow = owner.AddComponent<BowProjectileWeapon>(); var data = Load<WeaponData>("Weapon_Jujakung");
            bow.Initialize(data.Damage, data.Cooldown, data.SecondarySize, data.ProjectileSpeed, data.ProjectileLifetime);
            bow.SetProjectileCount(data.ProjectileCount); bow.ConfigureFireTrail(data); bow.Fire();
            foreach (var arrow in Object.FindObjectsByType<ArrowProjectile>(FindObjectsSortMode.None)) arrow.Advance(.6f);
            foreach (var trail in Object.FindObjectsByType<FireTrailField>(FindObjectsSortMode.None)) trail.Advance(.1f);
            Label("FIRE AREA", -8f); Label("EXPLOSION", -2f); Label("JUJAKUNG / PIERCING FIRE TRAILS", 7f);
            var render = new RenderTexture(1920, 768, 24); camera.targetTexture = render; camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = render; var texture = new Texture2D(1920, 768, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1920, 768), 0, 0); texture.Apply(); Directory.CreateDirectory("Reports");
            File.WriteAllBytes("Reports/Fusion_Effects_Preview_2026-10-06.png", texture.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null; Object.DestroyImmediate(texture); Object.DestroyImmediate(render);
            Debug.Log("Effect preview exported; " + scene.name);
        }
    }
}
