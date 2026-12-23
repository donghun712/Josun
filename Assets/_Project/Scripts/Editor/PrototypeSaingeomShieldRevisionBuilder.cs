using System.IO;
using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Joseon.Editor
{
    public static class PrototypeSaingeomShieldRevisionBuilder
    {
        public static void ApplyFromCommandLine()
        {
            const string root = "Assets/_Project/Data/Prototype/";
            var path = root + "Weapon_Shield.asset";
            var shield = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
            if (shield == null) { shield = ScriptableObject.CreateInstance<WeaponData>(); AssetDatabase.CreateAsset(shield, path); }
            var so = new SerializedObject(shield);
            so.FindProperty("id").stringValue = "weapon.shield";
            so.FindProperty("nameLocalizationKey").stringValue = "weapon.shield.name";
            so.FindProperty("descriptionLocalizationKey").stringValue = "weapon.shield.description";
            so.FindProperty("debugDisplayName").stringValue = "방패";
            so.FindProperty("debugLevelUpDescription").stringValue = "공격 1회 방어 · 소모 후 12초 재생 · 강화마다 재생 속도 +10% (합산) · 중첩 없음";
            so.FindProperty("behaviour").enumValueIndex = (int)WeaponBehaviourType.RegeneratingShield;
            so.FindProperty("cooldown").floatValue = 12; so.FindProperty("damage").floatValue = 0;
            so.FindProperty("maxLevel").intValue = 5; so.FindProperty("levelUpEffect").enumValueIndex = (int)UpgradeType.SwordCooldown;
            so.FindProperty("levelUpEffectValue").floatValue = .1f; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(shield);
            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { root.TrimEnd('/') }))
            {
                var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid));
                so = new SerializedObject(stage); var pool = so.FindProperty("weaponPool");
                if (!stage.WeaponPool.Contains(shield)) { var n = pool.arraySize; pool.arraySize++; pool.GetArrayElementAtIndex(n).objectReferenceValue = shield; }
                so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(stage);
            }
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(root + "ContentRegistry_Prototype.asset");
            if (!registry.Definitions.Contains(shield))
            {
                so = new SerializedObject(registry); var list = so.FindProperty("definitions"); var n = list.arraySize; list.arraySize++;
                list.GetArrayElementAtIndex(n).objectReferenceValue = shield; so.ApplyModifiedPropertiesWithoutUndo();
            }
            registry.Rebuild(); EditorUtility.SetDirty(registry);
            foreach (var guid in AssetDatabase.FindAssets("t:ContentDefinition", new[] { root.TrimEnd('/') }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<ContentDefinition>(AssetDatabase.GUIDToAssetPath(guid)); so = new SerializedObject(asset);
                var property = so.GetIterator(); while (property.Next(true))
                    if (property.propertyType == SerializedPropertyType.String) property.stringValue = ContentDisplayNames.Clean(property.stringValue);
                if (asset.RawId == "weapon.sword.evolved" || asset.RawId == "evolution.sword.attack_power")
                {
                    var title = so.FindProperty("debugDisplayName"); if (title != null) title.stringValue = "진화 사인검";
                    title = so.FindProperty("debugTitle"); if (title != null) title.stringValue = "진화 사인검";
                }
                so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(asset);
            }
            const string spritePath = "Assets/_Project/Resources/PrototypeArt/Weapon_Saingeom_v1.png";
            AssetDatabase.ImportAsset(spritePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(spritePath);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 512; importer.spritePivot = new Vector2(.5f, .25f);
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom; settings.spritePivot = new Vector2(.5f, .25f); settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings); importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.filterMode = FilterMode.Point;
            importer.maxTextureSize = 2048; importer.SaveAndReimport();
            TutorialPoisonShieldRevisionBuilder.ApplyData();
            PrototypeLocalizationBuilder.Build(); AssetDatabase.SaveAssets();
            SaingeomSkinBuilder.Bake(); PlayerAnimationCatalog.ClearCache();
            RenderPreview(); ContentRegistryValidator.ValidateAll();
            Debug.Log("Saingeom/shield revision applied. Registry entries=" + registry.Definitions.Count);
        }
        public static void RenderPreview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Saingeom QA camera").AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 3.1f; camera.transform.position = Vector3.back * 10;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f, .12f, .14f);
            void Label(string text, Vector2 position)
            {
                var label = new GameObject(text).AddComponent<TextMesh>(); label.transform.position = position;
                label.text = text; label.fontSize = 32; label.characterSize = .09f; label.anchor = TextAnchor.MiddleCenter;
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            }
            var directions = new[] { Vector2.down, Vector2.right, Vector2.up, Vector2.left };
            for (var row = 0; row < 3; row++) for (var i = 0; i < 4; i++)
            {
                var owner = new GameObject("Saingeom pose QA"); owner.transform.position = new Vector3((i - 1.5f) * 3f, 1.9f - row * 1.9f, 0);
                var renderer = owner.AddComponent<SpriteRenderer>();
                var definition = TemporaryCharacterCatalog.Get(0);
                owner.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
                owner.AddComponent<PlayerFacing>().SetFromMovement(directions[i]);
                var visual = owner.AddComponent<PlayerSpriteFacingVisual>(); visual.InitializeForCharacter(definition);
                if (row > 0) visual.SetSwordSkin(true);
                if (row == 2) { visual.CommitSpriteAttack(WeaponBehaviourType.SwordArc, directions[i]); visual.AdvanceSpriteAttack(.09f); visual.ApplyFacing(); }
                Label(row == 0 ? "HWANDO" : row == 1 ? "SAINGEOM WALK" : "SAINGEOM ATTACK", new Vector2(owner.transform.position.x, owner.transform.position.y + .85f));
            }
            var render = new RenderTexture(2000, 1000, 24); camera.targetTexture = render; camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = render;
            var texture = new Texture2D(2000, 1000, TextureFormat.RGB24, false); texture.ReadPixels(new Rect(0, 0, 2000, 1000), 0, 0); texture.Apply();
            Directory.CreateDirectory("Reports"); File.WriteAllBytes("Reports/Saingeom_Poses_Preview_2026-10-07.png", texture.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null; Object.DestroyImmediate(texture); Object.DestroyImmediate(render);
        }
    }
}
