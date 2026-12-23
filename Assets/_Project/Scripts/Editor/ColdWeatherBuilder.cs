using System;
using System.IO;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Editor
{
    // Climate-only migration; never regenerate weapons, waves, maps or saved profiles.
    public static class ColdWeatherBuilder
    {
        public static readonly int[] StageIndices = { 3, 27, 28, 29, 30 };
        private static readonly Vector2[] Sources = { new Vector2(0, 3), new Vector2(-12, 0),
            new Vector2(12, 0), new Vector2(0, -12), new Vector2(0, 12) };
        [MenuItem("Joseon/Apply Cold Weather and Warming Torches")]
        public static void ApplyFromCommandLine()
        {
            foreach (var index in StageIndices)
            {
                var data = AssetDatabase.LoadAssetAtPath<StageEnvironmentData>($"Assets/_Project/Data/Prototype/Environment_{index:00}.asset");
                if (data == null || !data.HasAuthoredScenery || !data.IsRepeating)
                    throw new InvalidOperationException("Cold climate requires the authored non-final map: " + index);
                var map = new StageTraversalMap(data);
                var serialized = new SerializedObject(data);
                var weather = index == 3 ? StageWeatherKind.Rain : StageWeatherKind.Snow;
                serialized.FindProperty("weather").intValue = (int)weather;
                var settings = ColdExposureSettings.ForWeather(weather); var cold = serialized.FindProperty("coldExposure");
                Float(cold, "accumulationPerSecond", settings.AccumulationPerSecond);
                Float(cold, "warmingPerSecond", settings.WarmingPerSecond); Float(cold, "graceSeconds", settings.GraceSeconds);
                Float(cold, "slowThreshold", settings.SlowThreshold); Float(cold, "dangerThreshold", settings.DangerThreshold);
                Float(cold, "maximumSlowdown", settings.MaximumSlowdown);
                Float(cold, "damageIntervalSeconds", settings.DamageIntervalSeconds);
                Float(cold, "damageHealthFraction", settings.DamageHealthFraction);
                var array = serialized.FindProperty("warmthSources"); array.arraySize = Sources.Length;
                for (var i = 0; i < Sources.Length; i++)
                {
                    if (!map.IsWalkable(Sources[i], .85f) || !map.HasClearLine(Sources[i], Sources[i] + Vector2.right, .45f))
                        throw new InvalidOperationException("Torch is inaccessible: " + index + ":" + Sources[i]);
                    var source = array.GetArrayElementAtIndex(i);
                    source.FindPropertyRelative("center").vector2Value = Sources[i];
                    source.FindPropertyRelative("radius").floatValue = 4f;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(data);
            }
            var ko = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_ko.asset");
            var en = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_en.asset");
            Local(ko, en, "cold.exposure", "추위", "Cold");
            Local(ko, en, "cold.warming", "몸 녹이는 중", "Warming");
            Local(ko, en, "cold.danger", "저체온증 위험", "Hypothermia risk");
            Local(ko, en, "cold.hint", "추위가 쌓이면 횃불로 이동하세요.\n미니맵 주황색 점: 횃불",
                "Cold builds up in rain and snow.\nOrange dots mark warming torches.");
            Local(ko, en, "cold.minimap.legend", "M·B: 보스 · 주황: 횃불", "M/B: boss · orange: torch");
            Local(ko, en, "cold.minimap.distance", "가까운 횃불 {0:0}m", "Nearest torch {0:0}m");
            EditorUtility.SetDirty(ko); EditorUtility.SetDirty(en); EditorUtility.SetDirty(ko.SharedData);
            AssetDatabase.SaveAssets(); PrototypeLocalization.ClearCache();
            Directory.CreateDirectory("Reports");
            File.WriteAllText("Reports/Cold_Weather_Configuration.json", JsonUtility.ToJson(new Configuration(), true));
            Debug.Log("Cold weather applied to 1-2 and 6-1 through 6-4; final maps, combat assets and profiles unchanged.");
        }
        private static void Float(SerializedProperty settings, string name, float value) => settings.FindPropertyRelative(name).floatValue = value;
        private static void Local(StringTable ko, StringTable en, string key, string korean, string english)
        { ko.AddEntry(key, korean); en.AddEntry(key, english); }
        public static void BuildWindowsFromCommandLine()
        { RenderPreview(); PrototypeWindowsBuild.BuildFromCommandLine(); }
        public static void RenderPreview()
        {
            // Static editor render only. Do not enter Play Mode or run any campaign.
            CampaignMapPolishBuilder.RenderPreview();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Cold weather editor preview camera"); var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 6.5f; camera.transform.position = new Vector3(0, 3, -10);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f, .1f, .11f);
            var render = RenderTexture.GetTemporary(768, 512, 24); camera.targetTexture = render;
            var image = new Texture2D(768, 512, TextureFormat.RGB24, false); var previous = RenderTexture.active;
            try
            {
                foreach (var index in new[] { 3, 27 })
                {
                    var actor = new GameObject("Cold district static preview");
                    try
                    {
                        actor.AddComponent<PrototypeArenaPresentation>().Build(AssetDatabase.LoadAssetAtPath<StageEnvironmentData>(
                            $"Assets/_Project/Data/Prototype/Environment_{index:00}.asset"));
                        foreach (var torch in actor.GetComponentsInChildren<WarmingTorchVisual>()) torch.Refresh(.35f);
                        camera.Render(); RenderTexture.active = render; image.ReadPixels(new Rect(0, 0, 768, 512), 0, 0); image.Apply();
                        File.WriteAllBytes("Reports/Cold_" + (index == 3 ? "Rain" : "Snow") + "_Torches_Editor.png", image.EncodeToPNG());
                    }
                    finally { UnityEngine.Object.DestroyImmediate(actor); }
                }
            }
            finally
            {
                RenderTexture.active = previous; camera.targetTexture = null; RenderTexture.ReleaseTemporary(render);
                UnityEngine.Object.DestroyImmediate(image); UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }
        [Serializable] private sealed class Configuration
        {
            public string[] stages = { "1-2 장마 속 행군", "6-1 북방 초소", "6-2 눈 덮인 길", "6-3 산성 외곽", "6-4 행궁 접근로" };
            public string excluded = "Tutorial, sandbox, all chapter-final maps and other regular stages";
            public float startingGraceSeconds = 30f, rainColdPerSecond = .4f, snowColdPerSecond = .6f;
            public float warmingPerSecond = 7f, warmthRadius = 4f, slowThreshold = 50f, dangerThreshold = 80f;
            public float maximumSlowdown = .15f, damageIntervalSeconds = 3f, damageMaxHealthFraction = .01f;
            public int torchesPerRepeatingDistrict = 5;
            public string rules = "Warmth needs a clear path; multiple torches do not stack, do not heal HP and immediately stop cold damage. Slowdown recovers with the gauge. Defense reduces environmental damage; shield and combat invulnerability are not consumed or changed. Pause/selection/intro/revive/result freeze cold. Revival resets exposure and grace. Torches are nonblocking, indestructible scenery, also repeated and marked orange on the minimap.";
            public string balance = "Initial prototype values, not playtested or final difficulty tuning.";
        }
    }
}
