using System.IO;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Editor
{
    public static class NationalTreasureArtImportBuilder
    {
        [MenuItem("Joseon/Import and Preview Reviewed Treasure Art")]
        public static void ApplyFromCommandLine()
        {
            AssetDatabase.Refresh();
            foreach (var file in Directory.GetFiles("Assets/_Project/Resources/Collectibles/PixelArt", "*.png"))
            {
                var path = file.Replace('\\', '/'); var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Default; importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Point; importer.mipmapEnabled = false; importer.isReadable = false;
                importer.wrapMode = TextureWrapMode.Clamp; importer.maxTextureSize = 512;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            UpdateLocalization();
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) Preview();
            else Debug.Log("Headless import: camera preview skipped because no graphics device is available.");
            AssetDatabase.SaveAssets();
            Debug.Log("Reviewed national treasure pixel art imported: " + NationalTreasureArtCatalog.AvailableCount);
        }
        public static void UpdateLocalization()
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(PrototypeLocalization.TableName);
            if (collection == null) throw new System.InvalidOperationException("Existing localization table is required.");
            var entries = new (string Key, string Ko, string En)[]
            {
                ("frontend.collection_art_header", "수집품 {0}/{1} · 국보 도트 이미지 {2}/{1}", "Collection {0}/{1} · Treasure pixel art {2}/{1}"),
                ("frontend.collection_art_detail", "{0} · {1}\n{2}", "{0} · {1}\n{2}"),
                ("frontend.art_pending", "원본 사진·도트 이미지 준비 중", "Reference photo and pixel illustration pending"),
                ("frontend.art_credit", "사진 기반 도트 재해석 · 원본 출처: ", "Photo-based pixel reinterpretation · Original source: "),
                ("frontend.art_source", "원본·출처 보기", "View original and source"),
                ("frontend.art_substitute", "유물 특징 기반 대체 도트 · 실물과 차이가 있을 수 있습니다", "Feature-based substitute pixel art · May differ from the actual artifact"),
                ("frontend.art_factual_source", "유물 정보·출처 보기", "View artifact information"),
                ("reward.new_collectible", "{0} 획득 · 즉시 저장", "{0} acquired · Saved"),
                ("reward.duplicate_collectible", "{0} 중복 · 재화 +{1}", "Duplicate {0} · Currency +{1}"),
                ("frontend.collectible_format", "{0}\n\n{1}", "{0}\n\n{1}"),
                ("result.collectible_format", "새 수집품 획득: {0}", "New collectible: {0}")
            };
            foreach (var language in new[] { SystemLanguage.Korean, SystemLanguage.English })
            {
                var locale = LocalizationEditorSettings.GetLocale(language);
                if (locale == null) throw new System.InvalidOperationException("Existing locale is required: " + language);
                var table = collection.GetTable(locale.Identifier) as StringTable;
                if (table == null) throw new System.InvalidOperationException("Existing string table is required: " + language);
                foreach (var entry in entries) table.AddEntry(entry.Key, language == SystemLanguage.Korean ? entry.Ko : entry.En);
                EditorUtility.SetDirty(table); EditorUtility.SetDirty(table.SharedData);
            }
            PrototypeLocalization.ClearCache();
        }
        private static void Preview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Treasure art review camera").AddComponent<Camera>();
            var rows = Mathf.Max(1, Mathf.CeilToInt(Mathf.Min(12, NationalTreasureArtCatalog.AvailableCount) / 4f));
            camera.orthographic = true; camera.orthographicSize = rows * 2.25f;
            camera.transform.position = new Vector3(0, 0, -10); camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.10f, .15f, .18f);
            var count = 0;
            for (var index = 0; index < NationalTreasureCatalog.Count; index++)
            {
                var entry = NationalTreasureCatalog.Get(index); var texture = NationalTreasureArtCatalog.LoadTexture(entry.id);
                if (texture == null) continue;
                var actor = new GameObject(entry.officialName).AddComponent<SpriteRenderer>();
                actor.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), texture.width / 2.4f);
                var x = -5.25f + count % 4 * 3.5f; var y = (rows - 1) * 2.25f - count / 4 * 4.5f;
                actor.transform.position = new Vector3(x, y);
                var caption = new GameObject("Caption").AddComponent<TextMesh>(); caption.transform.position = new Vector3(x, y - 1.6f);
                caption.text = (index + 1).ToString("000") + " / " + entry.id.Substring("heritage.".Length);
                caption.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); caption.GetComponent<MeshRenderer>().sharedMaterial = caption.font.material;
                caption.fontSize = 32; caption.characterSize = .06f; caption.anchor = TextAnchor.MiddleCenter;
                if (++count >= 12) break;
            }
            var height = rows * 450;
            var target = new RenderTexture(1600, height, 24); camera.targetTexture = target; camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = target;
            var output = new Texture2D(1600, height, TextureFormat.RGB24, false);
            output.ReadPixels(new Rect(0, 0, 1600, height), 0, 0); output.Apply();
            File.WriteAllBytes("Reports/NationalTreasure_Pixel_Preview_v1.png", output.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null;
            Object.DestroyImmediate(output); Object.DestroyImmediate(target);
        }
    }
}
