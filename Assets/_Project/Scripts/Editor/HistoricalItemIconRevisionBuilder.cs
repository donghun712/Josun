using System;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Joseon.Editor
{
    public static class HistoricalItemIconRevisionBuilder
    {
        public const string ArtRoot = "Assets/_Project/Resources/PrototypeArt/ItemIcons_v2/";
        public const string PreviewPath = "Reports/Historical_Item_Icons_v2.png";

        public static void ApplyAndBuildWindowsFromCommandLine()
        {
            ApplyFromCommandLine();
            PrototypeWindowsBuild.BuildFromCommandLine();
        }

        [MenuItem("Joseon/Apply Historical Item Icons v2")]
        public static void ApplyFromCommandLine()
        {
            foreach (var entry in HistoricalItemIconCatalog.Entries)
            {
                var path = ArtRoot + entry.FileName + ".png";
                if (!File.Exists(path)) throw new InvalidOperationException("Missing historical item art: " + path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Default;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = false;
                importer.isReadable = false;
                importer.filterMode = FilterMode.Point;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 512;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            PrototypeItemIcons.ClearCache();
            RenderPreview();
            Debug.Log("Historical UI art revision applied: 18 weapons, 11 passives, 1 horse evolution; gameplay and original combat artwork unchanged.");
        }

        private static void RenderPreview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var board = new GameObject("Historical Icon Preview");
            var cameraObject = new GameObject("Preview Camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 3.4f;
            camera.aspect = 1.5f;
            camera.transform.position = Vector3.back * 10f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.09f, .12f, .15f);
            var sprites = new System.Collections.Generic.List<Sprite>();
            var previous = RenderTexture.active;
            var render = RenderTexture.GetTemporary(1440, 960, 24, RenderTextureFormat.ARGB32);
            var target = new Texture2D(1440, 960, TextureFormat.RGB24, false);
            try
            {
                for (var index = 0; index < HistoricalItemIconCatalog.Entries.Count; index++)
                {
                    var entry = HistoricalItemIconCatalog.Entries[index];
                    var texture = PrototypeItemIcons.Get(entry.Id);
                    var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), texture.height);
                    sprites.Add(sprite);
                    var icon = new GameObject(entry.Id);
                    icon.transform.SetParent(board.transform);
                    icon.transform.position = new Vector2(-4.05f + index % 6 * 1.62f, 2.75f - index / 6 * 1.34f);
                    icon.transform.localScale = Vector3.one * 1.03f;
                    icon.AddComponent<SpriteRenderer>().sprite = sprite;
                    var label = new GameObject("Name");
                    label.transform.SetParent(board.transform);
                    label.transform.position = icon.transform.position + Vector3.down * .58f;
                    var text = label.AddComponent<TextMesh>();
                    // Versioned filenames stay in the catalog/report, not in overlapping preview labels.
                    text.text = entry.FileName.Split('_')[0];
                    text.fontSize = 36; text.characterSize = .043f;
                    text.anchor = TextAnchor.MiddleCenter; text.color = Color.white;
                }
                camera.targetTexture = render;
                camera.Render();
                RenderTexture.active = render;
                target.ReadPixels(new Rect(0, 0, 1440, 960), 0, 0);
                target.Apply();
                File.WriteAllBytes(PreviewPath, target.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous; camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(render);
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(board);
                UnityEngine.Object.DestroyImmediate(cameraObject);
                foreach (var sprite in sprites) UnityEngine.Object.DestroyImmediate(sprite);
            }
        }
    }
}
