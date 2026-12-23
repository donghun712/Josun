using System.IO;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Joseon.Editor
{
    public static class PrototypeEnvironmentBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        public static StageEnvironmentData[] Configure(PrototypeStageData[] stages)
        {
            var grounds = new[] { new Color(0.22f, 0.27f, 0.19f), new Color(0.3f, 0.32f, 0.29f), new Color(0.1f, 0.14f, 0.19f), new Color(0.32f, 0.3f, 0.22f), new Color(0.2f, 0.18f, 0.15f), new Color(0.54f, 0.61f, 0.63f) };
            var paths = new[] { new Color(0.4f, 0.35f, 0.25f), new Color(0.43f, 0.44f, 0.4f), new Color(0.21f, 0.25f, 0.29f), new Color(0.43f, 0.37f, 0.26f), new Color(0.3f, 0.26f, 0.22f), new Color(0.39f, 0.46f, 0.47f) };
            var roofs = new[] { new Color(0.22f, 0.23f, 0.19f), new Color(0.18f, 0.24f, 0.26f), new Color(0.1f, 0.15f, 0.2f), new Color(0.26f, 0.25f, 0.2f), new Color(0.12f, 0.13f, 0.13f), new Color(0.26f, 0.34f, 0.37f) };
            var environments = new StageEnvironmentData[stages.Length];
            for (var i = 0; i < stages.Length; i++)
            {
                var chapter = TemporaryStageCatalog.Chapter(i);
                var theme = Mathf.Max(0, chapter - 1);
                var file = Root + "Environment_" + i.ToString("00") + ".asset";
                var data = AssetDatabase.LoadAssetAtPath<StageEnvironmentData>(file);
                if (data == null) { data = ScriptableObject.CreateInstance<StageEnvironmentData>(); AssetDatabase.CreateAsset(data, file); }
                var serialized = new SerializedObject(data);
                serialized.FindProperty("id").stringValue = "environment." + TemporaryStageCatalog.Id(i);
                serialized.FindProperty("nameLocalizationKey").stringValue = "environment.theme." + theme + ".name";
                serialized.FindProperty("descriptionLocalizationKey").stringValue = "environment.theme." + theme + ".description";
                serialized.FindProperty("theme").intValue = theme;
                serialized.FindProperty("layout").intValue = i < 2 ? 0 : TemporaryStageCatalog.StageNumber(i) - 1;
                serialized.FindProperty("worldMode").intValue = i < 2 || TemporaryStageCatalog.StageNumber(i) != 5
                    ? (int)StageWorldMode.RepeatingTerrain : (int)StageWorldMode.BoundedArena;
                serialized.FindProperty("decorationSeed").intValue = 1201 + i * 37;
                serialized.FindProperty("groundColor").colorValue = grounds[theme];
                serialized.FindProperty("pathColor").colorValue = paths[theme];
                serialized.FindProperty("architectureColor").colorValue = roofs[theme];
                serialized.FindProperty("accentColor").colorValue = theme == 5 ? new Color(0.22f, 0.34f, 0.44f) : new Color(0.5f, 0.17f, 0.13f);
                serialized.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(data);
                var stageObject = new SerializedObject(stages[i]); stageObject.FindProperty("environment").objectReferenceValue = data; stageObject.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(stages[i]);
                environments[i] = data;
            }
            return environments;
        }

        // Render the actual runtime scenery without running gameplay or touching a profile.
        public static void BuildPreviewsFromCommandLine()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Environment Preview Camera"); var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 38f; camera.backgroundColor = new Color(0.06f, 0.07f, 0.08f); camera.clearFlags = CameraClearFlags.SolidColor;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            var render = new RenderTexture(400, 400, 24); camera.targetTexture = render;
            var atlas = new Texture2D(1200, 800, TextureFormat.RGB24, false);
            var tile = new Texture2D(400, 400, TextureFormat.RGB24, false);
            try
            {
                for (var chapter = 0; chapter < 6; chapter++)
                {
                    var actor = new GameObject("Preview Environment"); var environment = actor.AddComponent<PrototypeArenaPresentation>();
                    var index = 2 + chapter * 5 + chapter % 4;
                    environment.Build(AssetDatabase.LoadAssetAtPath<StageEnvironmentData>(Root + "Environment_" + index.ToString("00") + ".asset"));
                    camera.Render(); RenderTexture.active = render; tile.ReadPixels(new Rect(0f, 0f, 400f, 400f), 0, 0); tile.Apply();
                    atlas.SetPixels(chapter % 3 * 400, (1 - chapter / 3) * 400, 400, 400, tile.GetPixels());
                    Object.DestroyImmediate(actor);
                }
                atlas.Apply(); File.WriteAllBytes("Reports/Map_Themes_Preview_v1.6.png", atlas.EncodeToPNG());
                var streamingActor = new GameObject("Streaming Preview Environment");
                var streamingEnvironment = streamingActor.AddComponent<PrototypeArenaPresentation>();
                streamingEnvironment.Build(AssetDatabase.LoadAssetAtPath<StageEnvironmentData>(Root + "Environment_07.asset"));
                var player = new GameObject("Supplied Player Art Reference"); player.AddComponent<SpriteRenderer>();
                player.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(TemporaryCharacterCatalog.Get(0).SpriteResourcePath), Color.white, 1.8f, 10);
                var strip = new Texture2D(1200, 400, TextureFormat.RGB24, false);
                try
                {
                    camera.orthographicSize = 12f;
                    var positions = new[] { Vector2.zero, new Vector2(24f, 0f), new Vector2(96f, 0f) };
                    for (var i = 0; i < positions.Length; i++)
                    {
                        streamingEnvironment.UpdateVisibleChunks(positions[i]); player.transform.position = positions[i];
                        cameraObject.transform.position = (Vector3)positions[i] + Vector3.back * 10f;
                        camera.Render(); RenderTexture.active = render; tile.ReadPixels(new Rect(0f, 0f, 400f, 400f), 0, 0); tile.Apply();
                        strip.SetPixels(i * 400, 0, 400, 400, tile.GetPixels());
                    }
                    strip.Apply(); File.WriteAllBytes("Reports/Repeating_Map_Transition_v1.6.png", strip.EncodeToPNG());
                }
                finally { Object.DestroyImmediate(strip); Object.DestroyImmediate(player); Object.DestroyImmediate(streamingActor); }
            }
            finally { RenderTexture.active = null; camera.targetTexture = null; render.Release(); Object.DestroyImmediate(render); Object.DestroyImmediate(tile); Object.DestroyImmediate(atlas); Object.DestroyImmediate(cameraObject); }
            Debug.Log("Six repeating map previews rendered to Reports/Map_Themes_Preview_v1.6.png");
        }
    }
}
