using System;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Editor
{
    public static class ReviewedWalkPreviewBuilder
    {
        public const string CandidatePath = "Assets/_Project/ArtReview/Player_Sword_SideWalk_candidate_v4.png";
        public const string GameplayPath = "Assets/_Project/Resources/PrototypeArt/Player_Sword_SideWalk_Test_v4.png";

        // Keep the original candidate separate; the user-enabled test copy lives in Resources.
        [MenuItem("Joseon/Art Review/Render Sword Side Walk Candidate")]
        public static void BuildFromCommandLine() => RenderPreview(false);

        [MenuItem("Joseon/Art Review/Render In-Game Sword Walk Test")]
        public static void BuildGameplayTestFromCommandLine()
        {
            ConfigureGameplayTest();
            RenderPreview(true);
        }

        private static void RenderPreview(bool gameplay)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ConfigureCandidate();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Directory.CreateDirectory("Reports/SwordWalkFrames_v4");
            var actor = new GameObject("Review Only - Not Approved");
            var cameraObject = new GameObject("Review Camera");
            var camera = cameraObject.AddComponent<Camera>();
            // Frame both mirrored sword extents, not just the torso.
            camera.orthographic = true; camera.orthographicSize = 1f;
            camera.transform.position = Vector3.back * 10f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f, .11f, .15f);
            var strip = new Texture2D(1280, 480, TextureFormat.RGB24, false);
            try
            {
                actor.AddComponent<SpriteRenderer>();
                var definition = TemporaryCharacterCatalog.Get(0);
                actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
                var facing = actor.AddComponent<PlayerFacing>(); facing.SetFromMovement(Vector2.right);
                var visual = actor.AddComponent<PlayerSpriteFacingVisual>();
                if (gameplay) visual.InitializeForCharacter(definition);
                else
                {
                    visual.Initialize(Resources.LoadAll<Sprite>(definition.WalkSheetResourcePath));
                    visual.InitializeReviewedSideWalk(AssetDatabase.LoadAllAssetsAtPath(CandidatePath).OfType<Sprite>().ToArray());
                }
                visual.AdvanceGait(.001f, .1f);
                for (var row = 0; row < 2; row++)
                {
                    facing.SetFromMovement(row == 0 ? Vector2.right : Vector2.left);
                    for (var i = 0; i < 8; i++)
                    {
                        visual.ApplyFacing();
                        var capture = Render(camera, 160, 240);
                        try
                        {
                            strip.SetPixels(i * 160, (1 - row) * 240, 160, 240, capture.GetPixels());
                            File.WriteAllBytes($"Reports/SwordWalkFrames_v4/{(row == 0 ? "right" : "left")}_{i:00}.png", capture.EncodeToPNG());
                        }
                        finally { Object.DestroyImmediate(capture); }
                        visual.AdvanceGait(PlayerSpriteFacingVisual.StrideDistance / 8f, .125f);
                    }
                }
                strip.Apply(); File.WriteAllBytes(gameplay ? "Reports/Sword_SideWalk_InGame_Test_v4.png" : "Reports/Sword_SideWalk_Review_v4.png", strip.EncodeToPNG());
                File.WriteAllText("Reports/sword-walk-validation-v4.txt",
                    "8 frames imported. Shared canvas/pivot. Mirrored left/right. Real frame playback; UV gait disabled.\n" +
                    "Sword tassel corrected: one tassel at handle pommel in each frame, clean blade tips and scabbards.\n" +
                    "VISUAL REVIEW NOT PASSED: opposite contact foot orientation / near-far leg overlap / arm motion need correction.\n" +
                    "User-enabled Resources copy is connected to sword side movement for testing, not final art approval. Corrected twelve-frame front/back fallback stays active; original player PNGs and saves untouched.\n");
            }
            finally { Object.DestroyImmediate(strip); Object.DestroyImmediate(actor); Object.DestroyImmediate(cameraObject); }
            Debug.Log("Eight-frame side cycle rendered. User-enabled gameplay test copy is separate from the review source.");
        }

        public static void ConfigureCandidate() => ConfigureSheet(CandidatePath);

        [MenuItem("Joseon/Art Review/Configure In-Game Sword Walk Test")]
        public static void ConfigureGameplayTest() => ConfigureSheet(GameplayPath);

        public static void ConfigureSheet(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var texture = new Texture2D(2, 2);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(path))) throw new InvalidOperationException("Cannot read side-walk PNG: " + path);
                // Generated canvas dimensions need not be exactly divisible by the grid.
                // Integer boundaries retain every pixel without resampling the source image.
                var width = texture.width / 4; var height = texture.height / 2;
                var pixels = texture.GetPixels32();
                var minX = width; var maxX = -1; var minY = height; var maxY = -1;
                var transparent = 0;
                for (var frame = 0; frame < 8; frame++)
                {
                    var count = 0; var column = frame % 4; var row = 1 - frame / 4;
                    var xOrigin = column * texture.width / 4; var yOrigin = row * texture.height / 2;
                    var cellWidth = (column + 1) * texture.width / 4 - xOrigin;
                    var cellHeight = (row + 1) * texture.height / 2 - yOrigin;
                    for (var y = 0; y < cellHeight; y++) for (var x = 0; x < cellWidth; x++)
                    {
                        var alpha = pixels[(yOrigin + y) * texture.width + xOrigin + x].a;
                        if (alpha < 8) transparent++;
                        if (alpha < 128) continue;
                        if (x < 2 || x >= cellWidth - 2 || y < 2 || y >= cellHeight - 2)
                            throw new InvalidOperationException("Sprite reaches cell edge; manual layout review required.");
                        count++; minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                        minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                    }
                    if (count < width * height / 20) throw new InvalidOperationException("Empty or unusable animation frame.");
                }
                if (transparent < pixels.Length / 5) throw new InvalidOperationException("Expected genuinely transparent sprite gutters.");
                minX -= 2; maxX += 2; minY -= 2; maxY += 2;
                // One shared crop and torso anchor, not per-frame tight bounds which cause scale jitter.
                var commonWidth = maxX - minX + 1; var commonHeight = maxY - minY + 1;
                var pivot = new Vector2((width * .445f - minX) / commonWidth, .5f);
                var sprites = new SpriteMetaData[8];
                for (var frame = 0; frame < 8; frame++) sprites[frame] = new SpriteMetaData
                {
                    name = "walkside_" + frame, alignment = (int)SpriteAlignment.Custom, pivot = pivot,
                    rect = new Rect(frame % 4 * texture.width / 4 + minX, (1 - frame / 4) * texture.height / 2 + minY, commonWidth, commonHeight)
                };
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.maxTextureSize = 2048;
                importer.spritePixelsPerUnit = commonHeight / 1.15f;
#pragma warning disable CS0618
                importer.spritesheet = sprites;
#pragma warning restore CS0618
                EditorUtility.SetDirty(importer);
                AssetDatabase.WriteImportSettingsIfDirty(path);
                importer.SaveAndReimport();
            }
            finally { Object.DestroyImmediate(texture); }
        }

        private static Texture2D Render(Camera camera, int width, int height)
        {
            var previous = RenderTexture.active; var render = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var target = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = render; camera.aspect = width / (float)height; camera.Render(); RenderTexture.active = render;
                target.ReadPixels(new Rect(0, 0, width, height), 0, 0); target.Apply(); return target;
            }
            catch { Object.DestroyImmediate(target); throw; }
            finally { camera.targetTexture = null; RenderTexture.active = previous; RenderTexture.ReleaseTemporary(render); }
        }
    }
}
