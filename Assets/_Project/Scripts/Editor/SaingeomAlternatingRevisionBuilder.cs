using System.IO;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Editor
{
    public static class SaingeomAlternatingRevisionBuilder
    {
        public static void ApplyFromCommandLine()
        {
            const string description = "2회 공격마다 푸른 관통 검기 / 전방 순차 낙뢰 교대 · 각 피해 100% · 사거리 1.5배";
            const string recipeDescription = "환도 Lv5 + 공격력 Lv3 + 행운 Lv3 · 2회 공격마다 검기 / 순차 낙뢰 교대";
            SetDescription(AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/_Project/Data/Prototype/Weapon_SwordEvolved.asset"), "debugLevelUpDescription", description);
            var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>("Assets/_Project/Data/Prototype/Evolution_SwordAttackPower.asset");
            SetDescription(recipe, "debugDescription", recipeDescription);
            var serializedRecipe = new SerializedObject(recipe);
            serializedRecipe.FindProperty("additionalRequiredPassive").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PassiveData>("Assets/_Project/Data/Prototype/Passive_Luck.asset");
            serializedRecipe.FindProperty("additionalRequiredPassiveLevel").intValue = 3;
            serializedRecipe.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(recipe);
            var ko = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_ko.asset");
            var en = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_en.asset");
            ko.AddEntry("weapon.sword.evolved.description", description);
            ko.AddEntry("evolution.sword.attack_power.description", recipeDescription);
            en.AddEntry("weapon.sword.evolved.description", "Every 2 attacks alternate a blue piercing wave and sequential sky strikes ahead; each deals 100% damage at 1.5x reach");
            en.AddEntry("evolution.sword.attack_power.description", "Hwando Lv5 + Attack Lv3 + Luck Lv3; alternate a blue wave and sequential lightning every 2 attacks");
            EditorUtility.SetDirty(ko); EditorUtility.SetDirty(en); AssetDatabase.SaveAssets(); PrototypeLocalization.ClearCache();
            RenderPreview();
            Debug.Log("White slash, natural spear, and sequential Saingeom lightning revision applied; Luck Lv3 required.");
        }

        private static void SetDescription(Object asset, string field, string description)
        {
            if (asset == null) throw new System.InvalidOperationException("Missing Saingeom definition.");
            var serialized = new SerializedObject(asset); serialized.FindProperty(field).stringValue = description;
            serialized.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(asset);
        }

        public static void RenderPreview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Saingeom special preview camera").AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 4.5f;
            camera.transform.position = new Vector3(0, .7f, -10); camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.065f, .11f, .14f);
            var slash = new GameObject("Translucent white slash").AddComponent<MeleeWeaponEffectVisual>();
            slash.Show(new Vector2(-7.8f, -.4f), Vector2.right, 2.1f, 90, 0, false);
            var spear = new GameObject("Natural spear thrust").AddComponent<MeleeWeaponEffectVisual>();
            spear.Show(new Vector2(-4.4f, -.4f), Vector2.right, 2.8f, 0, .6f, true); spear.Advance(.09f);
            var wave = new GameObject("Travelling blue wave").AddComponent<SaingeomSpecialStrike>();
            wave.Launch(wave.gameObject, SaingeomStrikeKind.BladeWave, new Vector2(-.7f, -.4f), Vector2.right, 85, 2.8f);
            wave.Advance(.15f);
            var lightning = new GameObject("Frontal lightning").AddComponent<SaingeomSpecialStrike>();
            lightning.Launch(lightning.gameObject, SaingeomStrikeKind.Lightning, new Vector2(2.8f, -.4f), Vector2.right, 85, 2.8f);
            lightning.Advance(SaingeomSpecialStrike.LightningImpactTime(0)); lightning.Advance(SaingeomSpecialStrike.LightningInterval);
            lightning.Advance(SaingeomSpecialStrike.LightningInterval);
            Label("WHITE SLASH", new Vector2(-6.3f, 3.7f)); Label("WOOD / STEEL SPEAR", new Vector2(-3, 3.7f));
            Label("ATTACK 2: WAVE", new Vector2(.5f, 3.7f)); Label("ATTACK 4: SKY STRIKES", new Vector2(5.8f, 3.7f));
            Label("1 > 2 > 3: lightning advances away from the player", new Vector2(4.8f, -1.4f));
            Label("Hwando Lv5 + Attack Lv3 + Luck Lv3", new Vector2(0, -2.5f));
            var render = new RenderTexture(1800, 900, 24); camera.targetTexture = render; camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = render;
            var texture = new Texture2D(1800, 900, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1800, 900), 0, 0); texture.Apply(); Directory.CreateDirectory("Reports");
            File.WriteAllBytes("Reports/Melee_Sequential_Lightning_Preview_2026-10-09.png", texture.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null;
            Object.DestroyImmediate(texture); Object.DestroyImmediate(render);
        }

        private static void Label(string text, Vector2 position)
        {
            var label = new GameObject(text).AddComponent<TextMesh>(); label.transform.position = position;
            label.text = text; label.fontSize = 32; label.characterSize = .07f; label.anchor = TextAnchor.MiddleCenter;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
        }
    }
}
