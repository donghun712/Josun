using System.IO;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Joseon.Editor
{
    public static class PrototypeShotEffectPreviewBuilder
    {
        [MenuItem("Joseon/Preview Readable Explosion and Matchlock Effects")]
        public static void RenderFromCommandLine()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Effect preview camera").AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 5f;
            camera.transform.position = new Vector3(0, 0, -10); camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f, .14f, .14f);
            void Label(string text, float x, float y)
            {
                var label = new GameObject(text).AddComponent<TextMesh>(); label.transform.position = new Vector3(x, y, 0);
                label.text = text; label.fontSize = 44; label.characterSize = .12f; label.anchor = TextAnchor.MiddleCenter;
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            }
            void Area(float x, bool blast, float time)
            {
                var visual = new GameObject("Area preview").AddComponent<WeaponEffectVisual>(); visual.transform.position = new Vector3(x, 1.4f, 0);
                visual.Configure(1.4f, blast); visual.Advance(blast ? .75f + time : time, blast ? .75f : 0f, blast ? .35f : 3f, blast);
            }
            Area(-7f, false, .1f); Area(-2.5f, true, .035f); Area(2.5f, true, .13f); Area(7f, true, .27f);
            Label("PERSISTENT FIRE", -7f, 3.7f); Label("BLAST / 0.035s", -2.5f, 3.7f); Label("SHOCKWAVE / 0.13s", 2.5f, 3.7f); Label("SMOKE / 0.27s", 7f, 3.7f);
            var owner = new GameObject("Matchlock preview"); owner.transform.position = new Vector3(-6f, -2f, 0);
            owner.transform.localScale = Vector3.one * .35f; owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var weapon = owner.AddComponent<MatchlockWeapon>(); weapon.Initialize(10f, 1f, 11f, .4f); weapon.FireImmediate(); weapon.ShotVisual.Advance(.07f);
            Label("MATCHLOCK / BRIGHT BULLET + GOLD TRACER", 0f, -3.6f);
            var render = new RenderTexture(1920, 960, 24); camera.targetTexture = render; camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = render; var texture = new Texture2D(1920, 960, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1920, 960), 0, 0); texture.Apply(); Directory.CreateDirectory("Reports");
            File.WriteAllBytes("Reports/Shot_Effects_Preview_2026-10-06.png", texture.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null; Object.DestroyImmediate(texture); Object.DestroyImmediate(render);
            Debug.Log("Readable explosion and matchlock preview exported.");
        }
    }
}
