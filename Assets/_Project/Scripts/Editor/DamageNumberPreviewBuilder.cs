using System.IO;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Joseon.Editor
{
    public static class DamageNumberPreviewBuilder
    {
        [MenuItem("Joseon/Preview Small Damage Numbers")]
        public static void RenderFromCommandLine()
        {
            var scene = EditorSceneManager.NewPreviewScene(); var previous = RenderTexture.active; RenderTexture rt = null; Texture2D capture = null;
            GameObject Actor(string name, Vector3 position)
            { var actor = new GameObject(name); SceneManager.MoveGameObjectToScene(actor, scene); actor.transform.position = position; actor.layer = 31; return actor; }
            void Label(string value, float x, float y)
            {
                var text = Actor(value, new Vector3(x, y)).AddComponent<TextMesh>(); text.text = value;
                text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
                text.anchor = TextAnchor.MiddleCenter; text.fontSize = 48; text.characterSize = .06f;
            }
            try
            {
                var camera = Actor("Damage number preview camera", new Vector3(0, 0, -10)).AddComponent<Camera>(); camera.scene = scene;
                camera.orthographic = true; camera.orthographicSize = 5; camera.cullingMask = 1 << 31; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.13f, .17f, .13f);
                Label("SMALL WEAPON DAMAGE NUMBERS", 0, 3.5f);
                var names = new[] { "1-9 / WHITE", "10-49 / YELLOW", "50-99 / RED", "100+ / PURPLE" }; var values = new[] { 9f, 10f, 50f, 100f };
                for (var i = 0; i < values.Length; i++)
                {
                    var x = -6 + i * 4; var actor = Actor("Character reference", new Vector3(x, .4f)); var sprite = PlayerAnimationCatalog.FrontPortrait(0);
                    actor.AddComponent<SpriteRenderer>().sprite = sprite; actor.transform.localScale = Vector3.one * (.85f / sprite.bounds.size.y);
                    var number = Actor("Actual damage popup", new Vector3(x, .4f)).AddComponent<FloatingDamageNumber>(); number.Show(new Vector3(x, .4f), values[i], 3); number.Advance(.12f);
                    foreach (var t in number.GetComponentsInChildren<Transform>()) t.gameObject.layer = 31;
                    Label(names[i], x, -1.2f);
                }
                Label("Actual pooled TextMesh renderers / 0.65s lifetime / pause-safe", 0, -3.5f);
                rt = new RenderTexture(1920, 1080, 24); camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
                capture = new Texture2D(1920, 1080, TextureFormat.RGB24, false); capture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); capture.Apply();
                Directory.CreateDirectory("Reports"); File.WriteAllBytes("Reports/Damage_Numbers_Runtime_Preview.png", capture.EncodeToPNG()); camera.targetTexture = null;
                Debug.Log("Damage number preview exported.");
            }
            finally
            {
                RenderTexture.active = previous; EditorSceneManager.ClosePreviewScene(scene);
                if (capture != null) Object.DestroyImmediate(capture); if (rt != null) Object.DestroyImmediate(rt);
            }
        }
    }
}
