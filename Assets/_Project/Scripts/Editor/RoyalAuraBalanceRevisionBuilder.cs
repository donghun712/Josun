using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;
using System.IO;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Weapons;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Joseon.Editor
{
    // Narrow, repeatable migration: no scene/campaign regeneration and no special-weapon edits.
    public static class RoyalAuraBalanceRevisionBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        public const string RobeDescription = "은은한 용 문양의 추종형 피해 오라 · 강화마다 피해·반경 +10% (합산) · 곤룡포 Lv5 + 방어력 Lv3에서 왕의 위엄 진화";
        public const string AuraDescription = "범위 전체에 용 문양이 펼쳐지는 추종형 피해 오라 · 4초마다 범위 내 적을 약하게 밀어냄";
        public const string FireDescription = "설치형 불장판 · 같은 적에게 중첩 피해 없음 · 강화마다 피해·지속시간·범위 +10% (합산)";
        public const string GarlicDescription = "설치형 마늘장판 · 장판별 중첩 피해 가능 · 지속시간 패시브와 연계";
        public const string LongDescription = "기존 Lv5 환도의 피해·공격 주기 계승 · 사거리 +50% · 2회 연속 베기 · 2연격 최소 주기 0.3초";

        [MenuItem("Joseon/Apply Royal Aura and Standard Balance Revision")]
        public static void ApplyFromCommandLine()
        {
            var robe = Weapon("Weapon_Gonryongpo", "weapon.gonryongpo", "곤룡포", RobeDescription, 5, 1, 1.1f, 5);
            var aura = Weapon("Weapon_KingsAura", "weapon.gonryongpo.evolved", "왕의 위엄", AuraDescription, 12, .75f, 1.9f, 1);
            var recipe = Asset<WeaponEvolutionData>(Root + "Evolution_GonryongpoDefense.asset");
            var so = new SerializedObject(recipe); Identity(so, "evolution.gonryongpo.defense");
            so.FindProperty("sourceWeapon").objectReferenceValue = robe;
            so.FindProperty("evolvedWeapon").objectReferenceValue = aura;
            so.FindProperty("requiredWeaponLevel").intValue = 5;
            so.FindProperty("requiredPassive").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PassiveData>(Root + "Passive_Defense.asset");
            so.FindProperty("requiredPassiveLevel").intValue = 3;
            so.FindProperty("debugDisplayName").stringValue = "왕의 위엄";
            so.FindProperty("debugDescription").stringValue = "곤룡포 Lv5 + 방어력 Lv3 · 왕의 위엄 · 범위 피해와 주기적 약한 넉백";
            Save(so);
            var curve = AssetDatabase.LoadAssetAtPath<ExperienceCurveData>(Root + "ExperienceCurve_Prototype.asset");
            so = new SerializedObject(curve); so.FindProperty("quadraticGrowth").floatValue = .25f; Save(so);
            var naval = Asset<ExperienceCurveData>("Assets/_Project/Data/Naval/ExperienceCurve_Naval_v2.asset");
            so = new SerializedObject(naval); so.FindProperty("quadraticGrowth").floatValue = 3f; Save(so);
            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { "Assets/_Project" }))
            {
                var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid));
                so = new SerializedObject(stage);
                if (stage.IsNavalStage) so.FindProperty("experienceCurve").objectReferenceValue = naval;
                else { Append(so.FindProperty("weaponPool"), robe); Append(so.FindProperty("evolutionPool"), recipe); }
                Save(so);
            }
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(Root + "ContentRegistry_Prototype.asset");
            so = new SerializedObject(registry); Append(so.FindProperty("definitions"), robe); Append(so.FindProperty("definitions"), aura); Append(so.FindProperty("definitions"), recipe); Save(so); registry.Rebuild();
            ReviseWeapon("Weapon_fire", null, FireDescription);
            ReviseWeapon("Weapon_fireEvolved", 22, GarlicDescription);
            ReviseWeapon("Weapon_SpearEvolved", 64, null);
            ReviseWeapon("Weapon_YiSunSinLongSword", null, LongDescription);
            ConfigureIcon("Gonryongpo_v1"); ConfigureIcon("KingsAura_v1");
            SetLocalizedStrings();
            WeaponCollectionCatalog.ClearCache(); PrototypeItemIcons.ClearCache();
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            MotionSkinTemplateBuilder.BuildFromCommandLine();
            Debug.Log("Royal aura and standard balance applied: robe -> Royal Dignity (defense Lv3); base fire no stacking / garlic stacking; fractional rewards; land/naval curves; special weapon data preserved.");
        }
        private static WeaponData Weapon(string file, string id, string label, string description, float damage, float cooldown, float radius, int maxLevel)
        {
            var data = Asset<WeaponData>(Root + file + ".asset"); var so = new SerializedObject(data); Identity(so, id);
            so.FindProperty("debugDisplayName").stringValue = label; so.FindProperty("debugLevelUpDescription").stringValue = description;
            so.FindProperty("behaviour").enumValueIndex = (int)WeaponBehaviourType.RoyalAura;
            so.FindProperty("damage").floatValue = damage; so.FindProperty("cooldown").floatValue = cooldown;
            so.FindProperty("range").floatValue = radius; so.FindProperty("maxLevel").intValue = maxLevel;
            so.FindProperty("levelUpEffectValue").floatValue = maxLevel > 1 ? .1f : 0;
            Save(so); return data;
        }
        private static void ReviseWeapon(string file, float? damage, string description)
        {
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + file + ".asset"); var so = new SerializedObject(data);
            if (damage.HasValue) so.FindProperty("damage").floatValue = damage.Value;
            if (description != null) so.FindProperty("debugLevelUpDescription").stringValue = description;
            Save(so);
        }
        private static void ConfigureIcon(string file)
        {
            var path = "Assets/_Project/Resources/PrototypeArt/ItemIcons_v2/" + file + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new System.InvalidOperationException("Missing royal aura artwork: " + path);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.maxTextureSize = 2048;
            importer.isReadable = true; importer.spritePixelsPerUnit = 1024; importer.SaveAndReimport();
        }
        public static void SetLocalizedStrings()
        {
            var ko = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_ko.asset");
            var en = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_en.asset");
            if (ko == null || en == null) return;
            var entries = new (string key, string ko, string en)[] {
                ("weapon.gonryongpo.name", "곤룡포", "Gonryongpo"),
                ("weapon.gonryongpo.description", RobeDescription, "Following damage aura · +10% damage/radius per rank · evolve with Gonryongpo Lv5 + Defense Lv3"),
                ("weapon.gonryongpo.evolved.name", "왕의 위엄", "Royal Dignity"),
                ("weapon.gonryongpo.evolved.description", AuraDescription, "Full-range dragon aura · slightly repels nearby enemies every 4 seconds"),
                ("evolution.gonryongpo.defense.name", "왕의 위엄", "Royal Dignity"),
                ("evolution.gonryongpo.defense.description", "곤룡포 Lv5 + 방어력 Lv3 · 왕의 위엄 · 범위 피해와 주기적 약한 넉백", "Gonryongpo Lv5 + Defense Lv3 · Royal Dignity · periodic slight repulsion"),
                ("weapon.fire.description", FireDescription, "Placed fire field · overlapping fields share one damage interval per enemy · +10% damage/duration/radius per rank"),
                ("weapon.fire.evolved.description", GarlicDescription, "Placed garlic fields · independent damage stacks between fields"),
                ("weapon.sword.long.description", LongDescription, "Inherits Lv5 Hwando stats · +50% reach · two slashes · minimum double-strike cycle 0.3s")
            };
            foreach (var entry in entries) { ko.AddEntry(entry.key, entry.ko); en.AddEntry(entry.key, entry.en); }
            EditorUtility.SetDirty(ko); EditorUtility.SetDirty(en); EditorUtility.SetDirty(ko.SharedData); EditorUtility.SetDirty(en.SharedData);
            PrototypeLocalization.ClearCache();
        }
        private static T Asset<T>(string path) where T : ScriptableObject
        { var asset = AssetDatabase.LoadAssetAtPath<T>(path); if (asset != null) return asset; asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); return asset; }
        private static void Identity(SerializedObject so, string id)
        { so.FindProperty("id").stringValue = id; so.FindProperty("nameLocalizationKey").stringValue = id + ".name"; so.FindProperty("descriptionLocalizationKey").stringValue = id + ".description"; }
        private static void Save(SerializedObject so) { so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(so.targetObject); }
        private static void Append(SerializedProperty list, Object item)
        { for (var i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == item) return; var n = list.arraySize; list.arraySize++; list.GetArrayElementAtIndex(n).objectReferenceValue = item; }

        // Renders actual runtime effects in a disposable scene, without touching
        // open/saved gameplay scenes or the player's account.
        public static void BuildReviewedFromCommandLine()
        {
            RenderPreviewFromCommandLine();
            PrototypeWindowsBuild.BuildFromCommandLine();
        }

        [MenuItem("Joseon/Preview Royal Aura and Ground Fields")]
        public static void RenderPreviewFromCommandLine()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var previousTarget = RenderTexture.active;
            RenderTexture render = null; Texture2D capture = null;
            var temporarySprites = new System.Collections.Generic.List<Sprite>();
            GameObject Actor(string label, Vector3 position)
            { var actor = new GameObject(label); SceneManager.MoveGameObjectToScene(actor, scene); actor.transform.position = position; actor.layer = 31; return actor; }
            void Layer(GameObject actor) { foreach (var t in actor.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31; }
            void Label(string text, float x, float y, float size = .075f)
            {
                var label = Actor(text, new Vector3(x, y)).AddComponent<TextMesh>(); label.text = text;
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.fontSize = 48; label.characterSize = size;
                label.anchor = TextAnchor.MiddleCenter; label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            }
            void Icon(string id, float x)
            {
                var texture = PrototypeItemIcons.Get(id);
                var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f, texture.width);
                temporarySprites.Add(sprite); var actor = Actor(id, new Vector3(x, 2.6f)); actor.transform.localScale = Vector3.one * 2.8f;
                actor.AddComponent<SpriteRenderer>().sprite = sprite;
            }
            void Body(GameObject actor)
            {
                var body = Actor("Existing character", actor.transform.position); var sprite = PlayerAnimationCatalog.FrontPortrait(0);
                var renderer = body.AddComponent<SpriteRenderer>(); renderer.sprite = sprite; body.transform.localScale = Vector3.one * (.8f / sprite.bounds.size.y);
            }
            try
            {
                var camera = Actor("Royal Aura preview camera", new Vector3(0, 0, -10)).AddComponent<Camera>();
                camera.scene = scene;
                camera.orthographic = true; camera.orthographicSize = 5; camera.cullingMask = 1 << 31;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.13f, .17f, .13f);
                Icon("weapon.gonryongpo", -4); Icon("weapon.gonryongpo.evolved", 4);
                Label("GONRYONGPO", -4, 4.35f); Label("ROYAL DIGNITY", 4, 4.35f);
                for (var i = 0; i < 2; i++)
                {
                    var actor = Actor("Aura " + i, new Vector3(-6 + i * 4, -1.8f)); actor.AddComponent<Health>().Initialize(CombatTeam.Player, 100);
                    var aura = actor.AddComponent<RoyalAuraWeapon>(); aura.Initialize(AssetDatabase.LoadAssetAtPath<WeaponData>(Root + (i == 0 ? "Weapon_Gonryongpo" : "Weapon_KingsAura") + ".asset"));
                    aura.Advance(.05f); Body(actor); Layer(actor);
                }
                for (var i = 0; i < 2; i++)
                {
                    var actor = Actor("Placed field " + i, new Vector3(2 + i * 4, -1.8f)); var vfx = actor.AddComponent<WeaponEffectVisual>();
                    vfx.Configure(1.3f, false, i == 1); vfx.Advance(.4f, 0, 4, false); Layer(actor);
                }
                Label("FOLLOWING / BASE", -6, -4.15f, .047f); Label("FOLLOWING / EVOLVED", -2, -4.15f, .047f);
                Label("PLACED FIRE / NO STACK", 2, -4.15f, .047f); Label("PLACED GARLIC / STACK", 6, -4.15f, .047f);
                render = new RenderTexture(1920, 1080, 24); camera.targetTexture = render; camera.Render(); RenderTexture.active = render;
                capture = new Texture2D(1920, 1080, TextureFormat.RGB24, false); capture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); capture.Apply();
                Directory.CreateDirectory("Reports"); File.WriteAllBytes("Reports/Royal_Aura_Runtime_Preview.png", capture.EncodeToPNG()); camera.targetTexture = null;
                Debug.Log("Royal aura runtime preview exported.");
            }
            finally
            {
                RenderTexture.active = previousTarget; EditorSceneManager.ClosePreviewScene(scene);
                if (capture != null) Object.DestroyImmediate(capture); if (render != null) Object.DestroyImmediate(render);
                foreach (var sprite in temporarySprites) Object.DestroyImmediate(sprite);
            }
        }
    }
}
