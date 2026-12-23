using System.IO;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Joseon.Editor
{
    public static class MeleeReachRevisionBuilder
    {
        public static void ApplyFromCommandLine()
        {
            var sword = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/_Project/Data/Prototype/Weapon_Sword.asset");
            var data = new SerializedObject(sword);
            data.FindProperty("range").floatValue = MeleeArcWeapon.InitialHwandoRange;
            data.FindProperty("arcDegrees").floatValue = MeleeArcWeapon.InitialHwandoArc;
            data.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(sword);
            // Recompute only the longsword's fallback stats and preserve both evolution branches.
            SwordEvolutionBranchRevisionBuilder.ApplyData();
            ContentRegistryValidator.ValidateAll();
            RenderPreview();
            Debug.Log("Melee reach revision: Hwando 60 degrees / 1.35, narrow steel spearhead, 90-degree travelling wave, four sequential bolts, reachable infantry attacks.");
        }

        private static void RenderPreview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Melee reach preview camera").AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 5;
            camera.transform.position = new Vector3(0, .4f, -10);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.065f, .11f, .14f);
            var swordPosition = new Vector2(-7, 1.4f);
            Character("Hwando soldier", swordPosition);
            var slash = new GameObject("Short frontal Hwando slash").AddComponent<MeleeWeaponEffectVisual>();
            slash.Show(swordPosition, Vector2.right, MeleeArcWeapon.InitialHwandoRange, MeleeArcWeapon.InitialHwandoArc, 0, false);
            var spearPosition = new Vector2(-3.9f, 1.4f);
            var spear = new GameObject("Narrow wooden steel spear").AddComponent<MeleeWeaponEffectVisual>();
            spear.Show(spearPosition, Vector2.right, 2.8f, 0, .6f, true); spear.Advance(.09f);
            var wave = new GameObject("Wide travelling arc").AddComponent<SaingeomSpecialStrike>();
            wave.Launch(wave.gameObject, SaingeomStrikeKind.BladeWave, new Vector2(1, 1.4f), Vector2.right, 85, 2.8f); wave.Advance(.21f);
            var lightning = new GameObject("Four sequential lightning strikes").AddComponent<SaingeomSpecialStrike>();
            lightning.Launch(lightning.gameObject, SaingeomStrikeKind.Lightning, new Vector2(1, -3.1f), Vector2.right, 85, 2.8f);
            lightning.Advance(SaingeomSpecialStrike.LightningImpactTime(0));
            for (var i = 1; i < SaingeomSpecialStrike.LightningCount; i++) lightning.Advance(SaingeomSpecialStrike.LightningInterval);
            // Preview the actual ready, anticipation, impact and recovery meshes already used by infantry.
            for (var i = 0; i < 4; i++)
            {
                var actor = new GameObject("Infantry attack phase " + i);
                actor.transform.position = new Vector2(-7 + i * 1.45f, -2.65f);
                var sprite = ProductionArtCatalog.Enemy(EnemyBehaviourType.InfantryContact, false);
                actor.AddComponent<PrototypeVisual>().Initialize(sprite, Color.white, 1.15f, 5);
                var animation = actor.AddComponent<EnemySpriteAnimation>(); animation.Configure(EnemyBehaviourType.InfantryContact, false, sprite);
                animation.Face(Vector2.right);
                if (i == 1) { animation.Prepare(Vector2.right, EnemyActor.MinimumContactWindup); animation.Advance(.1f); }
                if (i >= 2) { animation.Strike(Vector2.right); animation.Advance(i == 2 ? .01f : .17f); }
                animation.Apply();
            }
            Label("HWANDO: 60 DEG / 1.35", new Vector2(-6.2f, 4.2f));
            Label("SLIM WOOD / STEEL SPEAR", new Vector2(-2.6f, 4.2f));
            Label("SAINGEOM: 90 DEG WAVE", new Vector2(3.2f, 4.2f));
            Label("READY > PREPARE > HIT > RECOVER", new Vector2(-4.8f, -1.4f));
            Label("4 SKY STRIKES: NEAR > FAR", new Vector2(3.4f, -4.15f));
            var render = new RenderTexture(1800, 1000, 24); camera.targetTexture = render; camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = render;
            var texture = new Texture2D(1800, 1000, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1800, 1000), 0, 0); texture.Apply();
            File.WriteAllBytes("Reports/Melee_Reach_Preview_2026-10-09.png", texture.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null; Object.DestroyImmediate(texture); Object.DestroyImmediate(render);
        }
        private static void Character(string name, Vector2 position)
        {
            var actor = new GameObject(name); actor.transform.position = position;
            actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(TemporaryCharacterCatalog.Get(0).SpriteResourcePath), Color.white, 1.15f, 10);
        }
        private static void Label(string text, Vector2 position)
        {
            var label = new GameObject(text).AddComponent<TextMesh>(); label.transform.position = position;
            label.text = text; label.fontSize = 32; label.characterSize = .065f; label.anchor = TextAnchor.MiddleCenter;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
        }
    }
}
