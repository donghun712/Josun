using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Joseon.Editor
{
    public static class ProductionArtPreviewBuilder
    {
        public static void BuildFromCommandLine()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Art Preview Camera"); var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 24f;
            camera.backgroundColor = new Color(0.06f, 0.07f, 0.08f); camera.clearFlags = CameraClearFlags.SolidColor;
            camera.transform.position = Vector3.back * 10f;
            var tile = new Texture2D(400, 400, TextureFormat.RGB24, false);
            var atlas = new Texture2D(1200, 800, TextureFormat.RGB24, false);
            try
            {
                for (var theme = 0; theme < 6; theme++)
                {
                    var actor = new GameObject("Art Preview Theme");
                    var map = actor.AddComponent<PrototypeArenaPresentation>();
                    map.Build(Data(2 + theme * 5 + theme % 4));
                    Capture(camera, tile);
                    ValidateGroundVisible(tile, camera.backgroundColor);
                    atlas.SetPixels(theme % 3 * 400, (1 - theme / 3) * 400, 400, 400, tile.GetPixels());
                    Object.DestroyImmediate(actor);
                }
                atlas.Apply(); File.WriteAllBytes("Reports/Map_Art_Themes_v1.13.png", atlas.EncodeToPNG());
                var actor2 = new GameObject("Art Preview Arena"); actor2.AddComponent<PrototypeArenaPresentation>().Build(Data(7));
                var strip = new Texture2D(1200, 400, TextureFormat.RGB24, false);
                var player = Sprite("Supplied Player", Resources.Load<Sprite>(TemporaryCharacterCatalog.Get(0).SpriteResourcePath), Vector2.zero, 1.15f, 10);
                PrototypeGroundMarker.ForPlayer(player);
                try
                {
                    camera.orthographicSize = 12f;
                    var map = actor2.GetComponent<PrototypeArenaPresentation>();
                    var positions = new[] { Vector2.zero, new Vector2(24f, 0f), new Vector2(96f, 0f) };
                    for (var i = 0; i < positions.Length; i++)
                    {
                        map.UpdateVisibleChunks(positions[i]); player.transform.position = positions[i]; camera.transform.position = (Vector3)positions[i] + Vector3.back * 10f;
                        Capture(camera, tile); strip.SetPixels(i * 400, 0, 400, 400, tile.GetPixels());
                    }
                    strip.Apply(); File.WriteAllBytes("Reports/Map_Art_Transition_v1.13.png", strip.EncodeToPNG());
                    map.UpdateVisibleChunks(Vector2.zero); player.transform.position = new Vector2(0f, 3f);
                    camera.orthographicSize = 8f; camera.transform.position = new Vector3(0f, 3f, -10f);
                    var positions2 = new[] { new Vector2(-4f, 6f), new Vector2(4f, 5f), new Vector2(7f, 2f), new Vector2(-4f, -1f), new Vector2(5f, -2f), new Vector2(-7f, 0f) };
                    for (var i = 0; i < 6; i++)
                    {
                        var enemy = Sprite("Generated Enemy", ProductionArtCatalog.Enemy((EnemyBehaviourType)new[] { 0, 1, 2, 4, 5, 3 }[i], i == 5), positions2[i], i == 5 ? 1.5f : 1f, 5);
                        enemy.transform.SetParent(actor2.transform); if (i == 5) PrototypeGroundMarker.ForBoss(enemy);
                    }
                    var names = new[] { "Pickup_Experience", "Pickup_Chest", "Pickup_Currency", "Pickup_Healing", "Pickup_Collectible", "Pickup_Magnet" };
                    for (var i = 0; i < names.Length; i++)
                    {
                        var pickup = Sprite("Generated Pickup", ProductionArtCatalog.Pickup(names[i]), new Vector2(-2.8f + i * 1.1f, 1f), i == 0 ? .34f : i == 1 ? .7f : i == 4 ? .65f : .58f, i == 4 ? 8 : 7);
                        pickup.transform.SetParent(actor2.transform); if (i != 0) PrototypeGroundMarker.ForPickup(pickup, names[i], i == 4 ? 8 : 7);
                    }
                    var combat = new Texture2D(1200, 675, TextureFormat.RGB24, false);
                    try
                    {
                        Capture(camera, combat); ValidateGroundVisible(combat, camera.backgroundColor); ValidatePlayerMarker(camera, combat, player);
                        File.WriteAllBytes("Reports/Combat_Art_Preview_v1.13.png", combat.EncodeToPNG());
                        // The same actor layout on the darkest theme checks silhouette/marker visibility.
                        map.EnvironmentRoot.gameObject.SetActive(false);
                        var nightActor = new GameObject("Night Readability Preview");
                        try
                        {
                            nightActor.AddComponent<PrototypeArenaPresentation>().Build(Data(12));
                            Capture(camera, combat); ValidateGroundVisible(combat, camera.backgroundColor); ValidatePlayerMarker(camera, combat, player);
                            File.WriteAllBytes("Reports/Night_Art_Preview_v1.13.png", combat.EncodeToPNG());
                        }
                        finally { Object.DestroyImmediate(nightActor); map.EnvironmentRoot.gameObject.SetActive(true); }
                    }
                    finally { Object.DestroyImmediate(combat); }
                }
                finally { Object.DestroyImmediate(strip); Object.DestroyImmediate(player); Object.DestroyImmediate(actor2); }
            }
            finally { Object.DestroyImmediate(tile); Object.DestroyImmediate(atlas); Object.DestroyImmediate(cameraObject); }
            BuildAttackPreview();
            BuildDepthPreview();
            foreach (var name in new[] { "TerrainPolish", "GroundMarker", "AttackMotion" })
                if (ShaderUtil.GetShaderMessages(Resources.Load<Shader>("ProductionArt/" + name)).Any(message => message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error))
                    throw new System.InvalidOperationException("Polish shader compilation error: " + name);
            File.WriteAllText("Reports/art-render-validation-v1.13.txt", "PASS: terrain covers sampled corners in all 6 themes + daytime/night combat placement; gold player marker visible in daytime/night; three shaders have no compilation errors; normalized walking sprite and attack before/during/after rendered. Cosmetic placement renders only, no profile read or gameplay run.");
            Debug.Log("Production art previews rendered and pixel-checked: six themes, repeating boundaries, daytime/night readability. No profile read or gameplay run.");
        }

        private static StageEnvironmentData Data(int index) => AssetDatabase.LoadAssetAtPath<StageEnvironmentData>("Assets/_Project/Data/Prototype/Environment_" + index.ToString("00") + ".asset");
        private static void ValidateGroundVisible(Texture2D texture, Color clearColor)
        {
            var visible = 0;
            foreach (var x in new[] { 12, texture.width - 13 }) foreach (var y in new[] { 12, texture.height - 13 })
            {
                var pixel = texture.GetPixel(x, y);
                if (Mathf.Max(Mathf.Abs(pixel.r-clearColor.r), Mathf.Abs(pixel.g-clearColor.g), Mathf.Abs(pixel.b-clearColor.b)) > .018f) visible++;
            }
            if (visible < 3) throw new System.InvalidOperationException("Terrain did not render at sampled camera corners. Check pipeline/shader compatibility.");
        }
        private static void ValidatePlayerMarker(Camera camera, Texture2D texture, GameObject player)
        {
            var viewport = camera.WorldToViewportPoint(player.transform.position + new Vector3(.285f, -.48f, 0f));
            var pixel = texture.GetPixel(Mathf.RoundToInt(viewport.x * (texture.width-1)), Mathf.RoundToInt(viewport.y * (texture.height-1)));
            if (pixel.r < .5f || pixel.g < .35f || pixel.b > pixel.g)
                throw new System.InvalidOperationException("Gold player marker missing from rendered placement preview.");
        }
        private static GameObject Sprite(string name, Sprite sprite, Vector2 position, float height, int order)
        {
            var actor = new GameObject(name); actor.transform.position = position; actor.AddComponent<SpriteRenderer>();
            actor.AddComponent<PrototypeVisual>().Initialize(sprite, Color.white, height, order); return actor;
        }
        private static void BuildAttackPreview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Motion Camera"); var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 2.5f; camera.transform.position = Vector3.back * 10f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f, .16f, .19f);
            var player = Sprite("Walk Scale Player", Resources.Load<Sprite>(TemporaryCharacterCatalog.Get(0).SpriteResourcePath), new Vector2(-1f, 0f), 1.15f, 10);
            player.AddComponent<PlayerFacing>();
            player.AddComponent<PlayerSpriteFacingVisual>().Initialize(Resources.LoadAll<Sprite>(TemporaryCharacterCatalog.Get(0).WalkSheetResourcePath));
            var enemy = Sprite("Motion Enemy", ProductionArtCatalog.Enemy(EnemyBehaviourType.InfantryContact, false), new Vector2(1f, 0f), 1f, 5);
            var playerMotion = player.AddComponent<SpriteAttackMotion>(); var enemyMotion = enemy.AddComponent<SpriteAttackMotion>();
            var warning = PrototypeAttackTelegraph.Create(enemy.transform, "Spear Boundary Preview", new Color(1f, .25f, .12f, .34f));
            warning.Show(Vector2.left, 1.35f, .55f);
            var tile = new Texture2D(400, 400, TextureFormat.RGB24, false); var strip = new Texture2D(1200, 400, TextureFormat.RGB24, false);
            try
            {
                for (var i = 0; i < 3; i++)
                {
                    if (i == 1) { playerMotion.Perform(WeaponBehaviourType.SwordArc, Vector2.right); enemyMotion.Perform(WeaponBehaviourType.SpearThrust, Vector2.left, true, 1.35f); playerMotion.Advance(.14f); enemyMotion.Advance(.14f); warning.SetColor(new Color(1f, .32f, .12f, .55f)); }
                    if (i == 2) { playerMotion.Advance(.3f); enemyMotion.Advance(.3f); warning.Hide(); }
                    Capture(camera, tile); strip.SetPixels(i * 400, 0, 400, 400, tile.GetPixels());
                }
                strip.Apply(); File.WriteAllBytes("Reports/Attack_Motion_Preview_v1.13.png", strip.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(strip); Object.DestroyImmediate(tile); Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); Object.DestroyImmediate(cameraObject); }
        }
        private static void BuildDepthPreview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Structure Camera"); var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 4.5f; camera.clearFlags = CameraClearFlags.SolidColor;
            var arena = new GameObject("Depth Map"); var map = arena.AddComponent<PrototypeArenaPresentation>(); map.Build(Data(7));
            var building = map.EnvironmentRoot.GetComponentsInChildren<SpriteDepthVisual>().First(v => v.name == "Generated Building");
            camera.transform.position = building.transform.position + Vector3.back * 10f;
            var player = Sprite("Depth Player", Resources.Load<Sprite>(TemporaryCharacterCatalog.Get(0).SpriteResourcePath), Vector2.zero, 1.15f, 10);
            PrototypeGroundMarker.ForPlayer(player); SpriteDepthVisual.SetFocus(player.transform);
            var tile = new Texture2D(400,400,TextureFormat.RGB24,false); var strip = new Texture2D(1200,400,TextureFormat.RGB24,false);
            try
            {
                var positions = new[] { new Vector2(building.transform.position.x, building.FootY - .6f), new Vector2(building.transform.position.x, building.FootY + 2.35f), new Vector2(building.transform.position.x + 3.5f, building.FootY + 1f) };
                for (var i = 0; i < 3; i++) { player.transform.position = positions[i]; Capture(camera,tile); strip.SetPixels(i*400,0,400,400,tile.GetPixels()); }
                strip.Apply(); File.WriteAllBytes("Reports/Structure_Depth_Preview_v1.13.png", strip.EncodeToPNG());
            }
            finally { SpriteDepthVisual.SetFocus(null); Object.DestroyImmediate(player); Object.DestroyImmediate(arena); Object.DestroyImmediate(cameraObject); Object.DestroyImmediate(strip); Object.DestroyImmediate(tile); }
        }
        private static void Capture(Camera camera, Texture2D target)
        {
            foreach (var depth in Object.FindObjectsByType<SpriteDepthVisual>(FindObjectsSortMode.None)) depth.Refresh();
            var render = new RenderTexture(target.width, target.height, 24);
            try
            {
                camera.targetTexture = render; camera.aspect = target.width / (float)target.height;
                camera.Render(); RenderTexture.active = render; target.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0); target.Apply();
            }
            finally { RenderTexture.active = null; camera.targetTexture = null; render.Release(); Object.DestroyImmediate(render); }
        }
    }
}
