using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Joseon.Editor
{
    // Render authored terrain directly. No HUD, actors, capture overlays or player-save access.
    public static class FrontendPreviewBuilder
    {
        // One landmark per playable map, in stage selection order. Names come from the terrain renderer.
        private static readonly string[] Landmarks = {
            "Supply Cart", "Yi Seong-gye",
            "Generated Camp Tent", "Warming Torch", "Solid Warehouse", "Solid ThatchedHouse", "Passable Gate Roof",
            "Authored Scenery Lantern", "Generated Building", "Solid Hall", "Solid CourtyardWall", "Passable Gate Roof",
            "Generated Building", "Solid Warehouse", "Solid Hall", "Solid Watchtower", "Passable Gate Roof",
            "Solid Watchtower", "Generated Camp Tent", "Solid ThatchedHouse", "Solid Warehouse", "Panokseon",
            "Solid CharredStorehouse", "Generated Building", "Supply Cart", "Solid Warehouse", "Generated Building",
            "Solid Watchtower", "Warming Torch", "Solid GuardHut", "Solid Hall", "Passable Gate Roof"
        };

        private static void Compose(Camera camera, Transform chunk, int index)
        {
            var name = Landmarks[index];
            Transform subject;
            if (index == 1 || index == 21)
            {
                subject = new GameObject(name).transform;
                subject.SetParent(chunk, false);
                subject.localPosition = index == 21 ? new Vector2(-6, 8) : new Vector2(-18.5f, 2f);
                var hero = subject.gameObject.AddComponent<SpriteRenderer>();
                hero.sprite = index == 21 ? NavalArtCatalog.Hull(false, 1) :
                    Joseon.Gameplay.Player.MountedAnimationCatalog.GetResource("MountedMotion/Mounted_YiSeongGye_v4").Walk[1][0];
                hero.sortingOrder = 5000;
                subject.localScale = Vector3.one * (index == 21 ? 7.6f / NavalArtCatalog.Projection(hero.sprite).Bounds.size.x :
                    3.6f / hero.sprite.bounds.size.y);
            }
            else subject = chunk.Find(name);
            if (subject == null) throw new System.InvalidOperationException($"Stage {index} has no preview landmark '{name}'.");
            var renderers = subject.GetComponentsInChildren<SpriteRenderer>();
            var bounds = new Bounds(subject.position, Vector3.zero);
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            camera.orthographicSize = Mathf.Clamp(Mathf.Max(bounds.size.y * .94f, bounds.size.x * .44f), 2.3f, 7f);
            var marginX = camera.orthographicSize * 16f / 9f;
            var center = bounds.center;
            center.x += (index % 2 == 0 ? .32f : -.32f) * camera.orthographicSize;
            center.y -= camera.orthographicSize * .14f;
            camera.transform.position = new Vector3(Mathf.Clamp(center.x, -24 + marginX, 24 - marginX),
                Mathf.Clamp(center.y, -24 + camera.orthographicSize, 24 - camera.orthographicSize), -10);
        }

        [MenuItem("Joseon/Art/Bake Frontend Stage Previews")]
        public static void BakeFromCommandLine()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            const string root = "Assets/_Project/Resources/Frontend/Stages";
            Directory.CreateDirectory(root);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var definitions = AssetDatabase.FindAssets("t:PrototypeStageData", new[] { "Assets/_Project" })
                .Select(g => AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            for (var index = 0; index < TemporaryStageCatalog.Count; index++)
            {
                var definition = definitions.Single(d => d.Id.Value == TemporaryStageCatalog.Id(index));
                var actor = new GameObject("Frontend terrain preview");
                var cameraObject = new GameObject("Frontend preview camera");
                var camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true; camera.orthographicSize = definition.IsNavalStage ? 12 : 10.5f;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.06f, .1f, .1f);
                camera.transform.position = definition.IsNavalStage ? new Vector3(-10, 10, -10) : new Vector3(0, 6, -10);
                var render = RenderTexture.GetTemporary(960, 540, 24);
                var previous = RenderTexture.active;
                Texture2D image = null;
                try
                {
                    var arena = actor.AddComponent<PrototypeArenaPresentation>(); arena.Build(definition.Environment);
                    foreach (var depth in arena.EnvironmentRoot.GetComponentsInChildren<SpriteDepthVisual>()) depth.Refresh();
                    Compose(camera, arena.EnvironmentRoot.GetChild(0), index);
                    camera.targetTexture = render; camera.Render(); RenderTexture.active = render;
                    image = new Texture2D(960, 540, TextureFormat.RGB24, false);
                    image.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); image.Apply();
                    File.WriteAllBytes(root + "/Stage_" + index.ToString("00") + ".png", image.EncodeToPNG());
                }
                finally
                {
                    RenderTexture.active = previous; camera.targetTexture = null;
                    RenderTexture.ReleaseTemporary(render);
                    if (image != null) Object.DestroyImmediate(image);
                    Object.DestroyImmediate(actor); Object.DestroyImmediate(cameraObject);
                }
            }
            AssetDatabase.Refresh();
            Debug.Log("Frontend art: baked " + TemporaryStageCatalog.Count + " clean previews from the authored stage environments.");
        }
    }
}
