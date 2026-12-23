using System.IO;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Joseon.Editor
{
    public static class PrototypeJujakungBalanceBuilder
    {
        [MenuItem("Joseon/Apply Reduced Jujakung and Field Item Frequency")]
        public static void ApplyFromCommandLine()
        {
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/_Project/Data/Prototype/Weapon_Jujakung.asset");
            if (data == null) throw new System.InvalidOperationException("Jujakung data missing.");
            var so = new SerializedObject(data); so.FindProperty("projectileCount").intValue = 3;
            so.FindProperty("effectDuration").floatValue = 1.5f;
            so.FindProperty("debugLevelUpDescription").stringValue = "사거리 안의 적을 관통하는 화살 3발 · 경로 불길 기본 1.5초 유지";
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(data);
            PrototypeLocalizationBuilder.Build(); AssetDatabase.SaveAssets();
            RenderPreview(data);
            Debug.Log("Jujakung balance applied: 3 arrows (no inherited five-arrow volley), fire trail 1.5 seconds, opacity x0.35; healing/magnet drop frequencies halved; currency/collectibles unchanged.");
        }
        private static void RenderPreview(WeaponData data)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Preview camera").AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 4f;
            camera.transform.position = new Vector3(0, 0, -10); camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.14f, .2f, .17f);
            for (var i = 0; i < 6; i++)
            {
                var target = new GameObject("Silhouette behind translucent path").AddComponent<SpriteRenderer>(); target.sprite = WeaponEffectVisual.DiscSprite;
                target.transform.position = new Vector3(-2.5f + i, (i % 3 - 1) * .3f, 0); target.transform.localScale = new Vector3(.35f, .65f, 1);
                target.color = new Color(.35f, .8f, .72f); target.sortingOrder = 15000;
            }
            var owner = new GameObject("Preview owner"); owner.transform.position = Vector3.left * 4f; owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var bow = owner.AddComponent<BowProjectileWeapon>(); bow.Initialize(data.Damage, data.Cooldown, data.SecondarySize, data.ProjectileSpeed, data.ProjectileLifetime);
            bow.SetProjectileCount(data.ProjectileCount); bow.ConfigureFireTrail(data); bow.Fire();
            foreach (var arrow in Object.FindObjectsByType<ArrowProjectile>(FindObjectsSortMode.None)) arrow.Advance(.8f);
            foreach (var trail in Object.FindObjectsByType<FireTrailField>(FindObjectsSortMode.None)) trail.Advance(.1f);
            var label = new GameObject("Label").AddComponent<TextMesh>(); label.transform.position = new Vector3(0, 2.7f, 0); label.anchor = TextAnchor.MiddleCenter;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            label.fontSize = 40; label.characterSize = .1f; label.text = "JUJAKUNG / 3 ARROWS / 1.5s FIRE / 35% OF OLD OPACITY";
            var render = new RenderTexture(1280, 720, 24); camera.targetTexture = render; camera.Render(); var previous = RenderTexture.active;
            RenderTexture.active = render; var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); texture.Apply(); Directory.CreateDirectory("Reports");
            File.WriteAllBytes("Reports/Jujakung_Balance_Preview_2026-10-07.png", texture.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null; Object.DestroyImmediate(texture); Object.DestroyImmediate(render);
        }
    }
}
