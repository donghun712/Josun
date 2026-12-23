using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Editor
{
    public static class MotionSoundPolishBuilder
    {
        public static string[] Ids => new[] { "Goryeo_Infantry", "Goryeo_Spearman", "Goryeo_Archer", "Joseon_Infantry", "Joseon_Spearman", "Joseon_Archer",
            "Japanese_Infantry", "Japanese_Spearman", "Japanese_Archer", "Qing_Infantry", "Qing_Spearman", "Qing_Archer",
            "Infantry", "Spearman", "Archer", "Commander", "Charger", "BurstArcher", "WihwadoPursuer", "WihwadoBlocker" };
        public static string AttackPath(string id) => EnemyAnimationCatalog.Root + "Enemy_" + id +
            (EnemyAnimationCatalog.Names.Contains(id) ? "_Attack_v6" : "_v1");
        public static void ApplyFromCommandLine()
        {
            foreach (var id in Ids)
                PlayerMotionAssetBuilder.Import("Assets/_Project/Resources/" + EnemyAnimationCatalog.WalkPath(AttackPath(id)) + ".png", 3, true, false, true, 6, false, true, true);
            EnemyAnimationCatalog.ClearCache();
            foreach (var id in Ids.Skip(12)) UpdateExistingTemplate(id);
            AssetDatabase.SaveAssets();
            var catalog = Resources.Load<MotionSkinTemplateCatalog>("MotionTemplates/Catalog");
            if (catalog != null) { catalog.Validate(); MotionSkinTemplateBuilder.Export(catalog); }
            RenderPreviewFromCommandLine(); ExportSnapshot();
            Debug.Log("20 enemy gait atlases imported; eight existing templates extended without rebuilding skins or gameplay data.");
        }
        private static void UpdateExistingTemplate(string id)
        {
            var templateId = id == "WihwadoPursuer" ? "enemy.wihwado.pursuer" : id == "WihwadoBlocker" ? "enemy.wihwado.blocker" : "enemy." + id.ToLowerInvariant();
            var template = Resources.Load<MotionSkinTemplate>("MotionTemplates/" + templateId.Replace('.', '_'));
            if (template == null) throw new InvalidOperationException("Missing existing enemy template " + templateId);
            var walking = Resources.LoadAll<Sprite>(EnemyAnimationCatalog.WalkPath(AttackPath(id)));
            var clips = template.Clips.Where(c => c.state != CosmeticMotionState.Walk).ToList();
            foreach (var direction in new[] { "front", "side", "back" })
                clips.Add(MotionSkinTemplateBuilder.Clip("walk." + direction, CosmeticMotionState.Walk, direction,
                    Enumerable.Range(0, 6).Select(i => walking.Single(s => s.name == "walk" + direction + "_" + i)).ToArray(), .8f));
            var slots = template.TextureSlots.Where(s => s.role != "motion.walk.atlas").ToList();
            slots.Add(new CosmeticTextureSlot { source = walking[0].texture, runtimeTextureName = walking[0].texture.name, role = "motion.walk.atlas" });
            template.Configure(template.Id, template.DisplayName, template.Kind, template.SharedMotionId, template.PlaybackDriver,
                "정면·측면·후면 6프레임 보행. 실제 이동 거리 기반으로 재생하며 공격 예고·타격·복귀가 보행보다 우선합니다. 스킨은 피해·범위·피격 판정을 변경하지 않습니다.",
                clips.ToArray(), slots.ToArray(), template.TintRendererPrefixes.ToArray(), template.EffectTracks.ToArray());
            template.Validate(); EditorUtility.SetDirty(template);
        }
        public static void RenderPreviewFromCommandLine()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraActor = new GameObject("Enemy gait review camera"); var camera = cameraActor.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = .85f; camera.transform.position = Vector3.back * 10;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f, .11f, .15f);
            Directory.CreateDirectory("Reports");
            try
            {
                for (var page = 0; page < 2; page++)
                {
                    var sheet = new Texture2D(1800, 1500, TextureFormat.RGB24, false);
                    try
                    {
                        for (var row = 0; row < 10; row++)
                        {
                            var id = Ids[page * 10 + row]; var actor = new GameObject(id); actor.AddComponent<SpriteRenderer>();
                            var fallback = ProductionArtCatalog.Enemy(EnemyBehaviourType.InfantryContact, false);
                            actor.AddComponent<PrototypeVisual>().Initialize(fallback, Color.white, 1, 5);
                            var animation = actor.AddComponent<EnemySpriteAnimation>(); animation.Configure(EnemyBehaviourType.InfantryContact, false, fallback, AttackPath(id));
                            try
                            {
                                foreach (var view in Enumerable.Range(0, 3))
                                {
                                    animation.Cancel(); animation.AdvanceGait(0, .2f); animation.Face(view == 0 ? Vector2.down : view == 1 ? Vector2.right : Vector2.up);
                                    for (var frame = 0; frame < 6; frame++)
                                    {
                                        if (frame == 0) animation.AdvanceGait(.001f, .01f); else animation.AdvanceGait(EnemySpriteAnimation.StrideDistance / 6, .1f);
                                        animation.Apply(); PlayerMotionAssetBuilder.Capture(camera, sheet, (view * 6 + frame) * 100, (9 - row) * 150, 100, 150);
                                    }
                                }
                            }
                            finally { Object.DestroyImmediate(actor); }
                        }
                        sheet.Apply(); File.WriteAllBytes("Reports/Enemy_Walk_Applied_" + (page + 1) + ".png", sheet.EncodeToPNG());
                    }
                    finally { Object.DestroyImmediate(sheet); }
                }
            }
            finally { Object.DestroyImmediate(cameraActor); }
        }
        [Serializable] private sealed class ContentSnapshot { public string date = "2026-10-19"; public WeaponRow[] weapons; public PassiveRow[] passives; public EvolutionRow[] evolutions; }
        [Serializable] private sealed class WeaponRow { public string id, name, behaviour; public float damage, cooldown, range; }
        [Serializable] private sealed class PassiveRow { public string id, name, effect; public float valuePerLevel; public int maxLevel; }
        [Serializable] private sealed class EvolutionRow { public string id, source, result, passive, additionalPassive, consumed; public int weaponLevel, passiveLevel, additionalPassiveLevel, consumedLevel; }
        public static void ExportSnapshot()
        {
            var snapshot = new ContentSnapshot {
                weapons = AssetDatabase.FindAssets("t:WeaponData", new[] { "Assets/_Project/Data" }).Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                    .OrderBy(w => w.RawId).Select(w => new WeaponRow { id = w.RawId, name = w.ToUpgradeDefinition().Title, behaviour = w.Behaviour.ToString(), damage = w.Damage, cooldown = w.Cooldown, range = w.Range }).ToArray(),
                passives = AssetDatabase.FindAssets("t:PassiveData", new[] { "Assets/_Project/Data" }).Select(g => AssetDatabase.LoadAssetAtPath<PassiveData>(AssetDatabase.GUIDToAssetPath(g)))
                    .Select(p => new PassiveRow { id = p.RawId, name = p.ToUpgradeDefinition().Title, effect = p.Effect.ToString(), valuePerLevel = p.EffectValue, maxLevel = p.MaxLevel }).ToArray(),
                evolutions = AssetDatabase.FindAssets("t:WeaponEvolutionData", new[] { "Assets/_Project/Data" }).Select(g => AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(AssetDatabase.GUIDToAssetPath(g)))
                    .Select(e => new EvolutionRow { id = e.RawId, source = e.SourceWeapon.RawId, result = e.EvolvedWeapon.RawId, passive = e.RequiredPassive.RawId,
                        additionalPassive = e.AdditionalRequiredPassive == null ? null : e.AdditionalRequiredPassive.RawId, consumed = e.ConsumedWeapon == null ? null : e.ConsumedWeapon.RawId,
                        weaponLevel = e.RequiredWeaponLevel, passiveLevel = e.RequiredPassiveLevel, additionalPassiveLevel = e.AdditionalRequiredPassiveLevel,
                        consumedLevel = e.ConsumedWeapon == null ? 0 : e.RequiredConsumedWeaponLevel }).ToArray()
            };
            File.WriteAllText("Reports/Current_Content_Snapshot_20261019.json", JsonUtility.ToJson(snapshot, true));
        }
        public static void BuildFromCommandLine() { ExportSnapshot(); RenderEffectsFromCommandLine(); PrototypeWindowsBuild.BuildFromCommandLine(); }
        public static void RenderEffectsFromCommandLine()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraActor = new GameObject("Effect readability review camera"); var camera = cameraActor.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 1.8f; camera.transform.position = Vector3.back * 10;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f, .16f, .13f);
            var sheet = new Texture2D(1200, 400, TextureFormat.RGB24, false);
            try
            {
                for (var column = 0; column < 4; column++)
                {
                    var actor = new GameObject("Area visual review"); var effect = actor.AddComponent<Joseon.Gameplay.Weapons.WeaponEffectVisual>();
                    effect.Configure(1.2f, column >= 2, column == 1);
                    effect.Advance(column == 2 ? .05f : .20f, 0, column >= 2 ? .35f : 3, column >= 2);
                    var enemy = new GameObject("Enemy visibility reference"); enemy.AddComponent<SpriteRenderer>();
                    enemy.AddComponent<PrototypeVisual>().Initialize(ProductionArtCatalog.Enemy(EnemyBehaviourType.InfantryContact, false), Color.white, 1, 5);
                    try { PlayerMotionAssetBuilder.Capture(camera, sheet, column * 300, 0, 300, 400); }
                    finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(enemy); }
                }
                sheet.Apply(); File.WriteAllBytes("Reports/Effect_Readability_20261019.png", sheet.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(sheet); Object.DestroyImmediate(cameraActor); }
        }
    }
}
