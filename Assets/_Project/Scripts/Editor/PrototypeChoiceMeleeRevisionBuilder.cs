using System.IO;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Joseon.Editor
{
    public static class PrototypeChoiceMeleeRevisionBuilder
    {
        public static void ApplyFromCommandLine()
        {
            // Narrow asset migration: retain existing weapon balance, icons and player profile.
            var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>("Assets/_Project/Data/Prototype/Evolution_Jujakung.asset");
            var so = new SerializedObject(recipe);
            so.FindProperty("requiredConsumedWeaponLevel").intValue = 5;
            so.FindProperty("debugDescription").stringValue = "활 Lv5 + 공격 속도 Lv3 + 화염 지대 Lv5 · 화염 지대를 소모하고 주작궁으로 합성";
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(recipe);
            PrototypeLocalizationBuilder.Build(); AssetDatabase.SaveAssets();
            RenderPreview();
            Debug.Log("Choice/melee revision applied: once-per-run evolution offers; 1.5 owned upgrade weight; fire Lv5 fusion; independent archer sword/spear effects.");
        }
        private static void RenderPreview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Melee preview camera").AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 3.8f; camera.transform.position = Vector3.back * 10;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.07f, .12f, .13f);
            void Label(string text, Vector2 position)
            {
                var label = new GameObject(text).AddComponent<TextMesh>(); label.transform.position = position;
                label.text = text; label.fontSize = 44; label.characterSize = .1f; label.anchor = TextAnchor.MiddleCenter;
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            }
            foreach (var spear in new[] { false, true })
            {
                var owner = new GameObject("Archer effect preview"); owner.transform.position = new Vector3(spear ? 1f : -4.5f, -.4f, 0);
                var sprite = Resources.Load<Sprite>(TemporaryCharacterCatalog.Get(2).SpriteResourcePath);
                var renderer = owner.AddComponent<SpriteRenderer>(); renderer.sprite = sprite;
                owner.transform.localScale = Vector3.one * (1.15f / sprite.bounds.size.y);
                owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
                if (spear)
                {
                    var weapon = owner.AddComponent<LinearMeleeWeapon>(); weapon.Initialize(10, 1, 3.8f, .65f);
                    weapon.Attack(); weapon.EffectVisual.Advance(.07f);
                }
                else
                {
                    var weapon = owner.AddComponent<MeleeArcWeapon>(); weapon.Initialize(10, 1, 2.7f, 125);
                    weapon.Attack(); weapon.EffectVisual.Advance(.06f);
                }
                Label(spear ? "ARCHER + SPEAR THRUST" : "ARCHER + SWORD SLASH", new Vector2(spear ? 3f : -3f, 2.8f));
            }
            Label("INDEPENDENT WEAPON EFFECTS / BODY REMAINS BOW", new Vector2(0, -2.8f));
            var render = new RenderTexture(1600, 800, 24); camera.targetTexture = render; camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = render;
            var texture = new Texture2D(1600, 800, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1600, 800), 0, 0); texture.Apply();
            Directory.CreateDirectory("Reports");
            File.WriteAllBytes("Reports/Archer_Melee_Effects_Preview_2026-10-07.png", texture.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null;
            Object.DestroyImmediate(texture); Object.DestroyImmediate(render);
        }
    }
}
