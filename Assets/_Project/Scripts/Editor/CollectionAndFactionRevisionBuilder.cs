using System;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using Object = UnityEngine.Object;

namespace Joseon.Editor
{
    public static class CollectionAndFactionRevisionBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        public static void ApplyFromCommandLine()
        {
            WeaponCollectionRevisionBuilder.SetLocalizedStrings();
            foreach (var faction in CampaignEnemyArtCatalog.Factions)
                foreach (var role in CampaignEnemyArtCatalog.Roles)
                {
                    var path = "Assets/_Project/Resources/EnemyMotion/Enemy_" + faction + "_" + role + "_v1.png";
                    PlayerMotionAssetBuilder.Import(path, 3, false, false, true, 6, false, true);
                }
            var changed = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:EnemyData", new[] { Root }))
            {
                var data = AssetDatabase.LoadAssetAtPath<EnemyData>(AssetDatabase.GUIDToAssetPath(guid));
                if (!TryChapterTroop(data, out var chapter)) continue;
                var serialized = new SerializedObject(data);
                serialized.FindProperty("animationResource").stringValue = CampaignEnemyArtCatalog.Path(chapter, data.Behaviour);
                serialized.FindProperty("spriteTint").colorValue = Color.white;
                serialized.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(data); changed++;
                foreach (var language in new[] { "ko", "en" })
                {
                    var table = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_" + language + ".asset");
                    table.AddEntry(data.DescriptionLocalizationKey, language == "ko" ? "시대·진영별 자료를 참고한 게임용 병사 외형 · 공격 예고 후 타격" :
                        "Faction/period-inspired game artwork · strikes after a visible windup");
                    EditorUtility.SetDirty(table); EditorUtility.SetDirty(table.SharedData);
                }
            }
            if (changed != 30) throw new InvalidOperationException("Expected exactly 30 regular land troop definitions, got " + changed);
            AssetDatabase.SaveAssets(); EnemyAnimationCatalog.ClearCache(); PrototypeLocalization.ClearCache();
            Debug.Log("Five-run weapon collection rules and 12 faction attack atlases applied to 30 regular enemy definitions. No combat stats, maps, bosses, tutorial or naval assets changed.");
        }

        public static bool TryChapterTroop(EnemyData data, out int chapter)
        {
            chapter = 0;
            if (data == null || !data.RawId.StartsWith("enemy.campaign", StringComparison.Ordinal)) return false;
            var parts = data.RawId.Split('.');
            return parts.Length == 3 && int.TryParse(parts[1].Substring("campaign".Length), out chapter) && chapter >= 1 && chapter <= 6;
        }

        public static void RenderPreviewFromCommandLine()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraActor = new GameObject("Faction art QA camera"); var camera = cameraActor.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 1.5f; camera.transform.position = Vector3.back * 10;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f, .11f, .15f);
            var sheet = new Texture2D(1800, 1200, TextureFormat.RGB24, false);
            try
            {
                for (var faction = 0; faction < 4; faction++) for (var role = 0; role < 3; role++)
                {
                    var chapter = new[] { 1, 2, 4, 6 }[faction];
                    var type = new[] { EnemyBehaviourType.InfantryContact, EnemyBehaviourType.SpearThrust, EnemyBehaviourType.ArcherProjectile }[role];
                    var actor = new GameObject("Applied faction enemy"); actor.AddComponent<SpriteRenderer>();
                    var fallback = ProductionArtCatalog.Enemy(type, false);
                    actor.AddComponent<PrototypeVisual>().Initialize(fallback, Color.white, 1f, 5);
                    var visual = actor.AddComponent<EnemySpriteAnimation>();
                    visual.Configure(type, false, fallback, CampaignEnemyArtCatalog.Path(chapter, type));
                    try
                    {
                        for (var pose = 0; pose < 3; pose++)
                        {
                            visual.Cancel(); visual.Prepare(pose == 2 ? Vector2.up : pose == 1 ? Vector2.right : Vector2.down, .3f);
                            if (pose == 1) visual.Strike(Vector2.right);
                            visual.Apply();
                            PlayerMotionAssetBuilder.Capture(camera, sheet, role * 600 + pose * 200, (3 - faction) * 300, 200, 300);
                        }
                    }
                    finally { Object.DestroyImmediate(actor); }
                }
                sheet.Apply(); Directory.CreateDirectory("Reports"); File.WriteAllBytes("Reports/Campaign_Faction_Enemies_Applied.png", sheet.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(sheet); Object.DestroyImmediate(cameraActor); }
        }

        public static void BuildReviewedFromCommandLine()
        { RenderPreviewFromCommandLine(); PrototypeWindowsBuild.BuildFromCommandLine(); }

        public static void ApplyAndPreviewFromCommandLine()
        { ApplyFromCommandLine(); RenderPreviewFromCommandLine(); }
    }
}
