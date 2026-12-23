using System.IO;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Joseon.Editor
{
    public static class PrototypeRangedVisualPreviewBuilder
    {
        [MenuItem("Joseon/Preview Arrow and Matchlock Silhouettes")]
        public static void RenderFromCommandLine()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Preview camera").AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 3.5f;
            camera.transform.position = new Vector3(0, 0, -10); camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.15f, .22f, .2f);
            void Label(string text, Vector2 position)
            {
                var label = new GameObject(text).AddComponent<TextMesh>(); label.transform.position = position;
                label.text = text; label.fontSize = 36; label.characterSize = .07f; label.anchor = TextAnchor.MiddleCenter;
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            }
            for (var row = 0; row < 2; row++)
            {
                var y = 2f - row * 1.2f; Label(row == 0 ? "PLAYER ARROWS" : "ENEMY ARROWS", new Vector2(-4, y));
                for (var i = 0; i < 4; i++)
                {
                    var arrow = new GameObject("Arrow preview"); arrow.transform.position = new Vector3(-1.3f + i * 1.6f, y, 0);
                    arrow.transform.rotation = Quaternion.Euler(0, 0, i * 90);
                    RangedProjectileArt.ApplyArrow(arrow.AddComponent<SpriteRenderer>(), row == 1, .1f, .88f, 30006);
                }
            }
            var owner = new GameObject("Gun aim"); owner.transform.position = new Vector3(-4.5f, -.65f);
            var warning = PrototypeAttackTelegraph.Create(owner.transform, "Gun warning", Color.red);
            warning.SetStyle(AttackTelegraphStyle.ThinAimLine); warning.Show(Vector2.right, 9, .4f);
            Label("BEFORE FIRING: ONE THIN RED LINE", new Vector2(0, -1.15f));
            var shot = new GameObject("Fired lead ball").AddComponent<MatchlockShotVisual>();
            shot.Show(new Vector2(-4.5f, -2f), Vector2.right, 9); shot.Advance(.11f);
            Label("FIRED: LEAD BALL + SHORT TRACER", new Vector2(0, -2.65f));
            const int width = 1600, height = 900;
            var render = new RenderTexture(width, height, 24); camera.targetTexture = render; camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = render;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply(); Directory.CreateDirectory("Reports");
            File.WriteAllBytes("Reports/Historical_Arrow_Visuals_2026-10-08.png", texture.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null;
            Object.DestroyImmediate(texture); Object.DestroyImmediate(render);
            Debug.Log("Ranged projectile visual preview exported.");
        }
    }
}
