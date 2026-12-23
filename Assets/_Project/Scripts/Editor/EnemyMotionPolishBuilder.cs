using System;
using System.IO;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Editor
{
    public static class EnemyMotionPolishBuilder
    {
        [MenuItem("Joseon/Animation/Import Enemy Motion and Player Polish")]
        public static void Configure()
        {
            PlayerMotionAssetBuilder.Configure();
            foreach (var name in EnemyAnimationCatalog.Names)
                PlayerMotionAssetBuilder.Import("Assets/_Project/Resources/EnemyMotion/Enemy_" + name + "_Attack_v6.png", 3, false, false, true);
            for (var i = 1; i < 4; i++)
                PlayerMotionAssetBuilder.Import("Assets/_Project/Resources/PlayerMotion/Player_" + PlayerAnimationCatalog.CharacterNames[i] + "_SideWalk_v6.png", 2, true, false, false, 4, true);
            EnemyAnimationCatalog.ClearCache(); PlayerAnimationCatalog.ClearCache();
        }

        [MenuItem("Joseon/Animation/Render Enemy Motion and Player Polish")]
        public static void BuildFromCommandLine()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Configure(); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Directory.CreateDirectory("Reports/MotionPolish_v6");
            var cameraObject = new GameObject("Enemy Motion QA Camera"); var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 1.8f; camera.transform.position = Vector3.back * 10;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f, .11f, .15f);
            try
            {
                foreach (EnemyBehaviourType type in Enum.GetValues(typeof(EnemyBehaviourType))) RenderEnemy(camera, type);
                for (var i = 0; i < 4; i++) RenderPlayer(camera, i);
                RenderLegCloseups(camera);
            }
            finally { Object.DestroyImmediate(cameraObject); }
            Debug.Log("Enemy attack / player polish contact sheets rendered using active runtime components.");
        }

        private static void RenderEnemy(Camera camera, EnemyBehaviourType type)
        {
            var sheet = new Texture2D(1800, 1200, TextureFormat.RGB24, false);
            var actor = new GameObject("Enemy Frame QA"); actor.AddComponent<SpriteRenderer>();
            var fallback = ProductionArtCatalog.Enemy(type, false);
            actor.AddComponent<PrototypeVisual>().Initialize(fallback, Color.white, type == EnemyBehaviourType.BossCommander ? 1.5f : 1f, 5);
            var visual = actor.AddComponent<EnemySpriteAnimation>(); visual.Configure(type, false, fallback);
            try
            {
                for (var row = 0; row < 4; row++)
                {
                    var direction = new[] { Vector2.down, Vector2.right, Vector2.up, Vector2.left }[row];
                    visual.Cancel(); visual.Prepare(direction, .3f);
                    for (var frame = 0; frame < 6; frame++)
                    {
                        if (frame == 3) visual.Strike(direction);
                        visual.Apply(); PlayerMotionAssetBuilder.Capture(camera, sheet, frame * 300, (3 - row) * 300, 300, 300);
                        visual.Advance(frame < 3 ? .1f : .08f);
                    }
                }
                sheet.Apply(); File.WriteAllBytes("Reports/MotionPolish_v6/Enemy_" + EnemyAnimationCatalog.Names[(int)type] + ".png", sheet.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(sheet); }
        }

        private static void RenderPlayer(Camera camera, int index)
        {
            var actor = new GameObject("Player Layer QA"); actor.AddComponent<SpriteRenderer>();
            var definition = TemporaryCharacterCatalog.Get(index);
            actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
            var facing = actor.AddComponent<PlayerFacing>();
            var visual = actor.AddComponent<PlayerSpriteFacingVisual>(); visual.InitializeForCharacter(definition);
            var sheet = new Texture2D(2400, 1200, TextureFormat.RGB24, false);
            try
            {
                for (var row = 0; row < 4; row++)
                {
                    var direction = row % 2 == 0 ? Vector2.right : Vector2.up;
                    facing.SetFromMovement(direction); visual.CancelSpriteAttack();
                    for (var frame = 0; frame < 8; frame++)
                    {
                        if (row < 2)
                        {
                            visual.CancelSpriteAttack(); visual.PrepareSpriteAttack((WeaponBehaviourType)index, direction, .3f);
                            if (frame >= 3) { visual.CommitSpriteAttack((WeaponBehaviourType)index, direction); visual.AdvanceSpriteAttack((frame - 3) % 3 * .08f); }
                            else visual.AdvanceSpriteAttack(frame * .1f);
                        }
                        visual.AdvanceGait(PlayerSpriteFacingVisual.StrideDistance / 8f, .1f); visual.ApplyFacing();
                        PlayerMotionAssetBuilder.Capture(camera, sheet, frame * 300, (3 - row) * 300, 300, 300);
                    }
                }
                sheet.Apply(); File.WriteAllBytes("Reports/MotionPolish_v6/Player_" + PlayerAnimationCatalog.CharacterNames[index] + ".png", sheet.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(sheet); }
        }

        private static void RenderLegCloseups(Camera camera)
        {
            camera.orthographicSize = .85f;
            var sheet = new Texture2D(2400, 900, TextureFormat.RGB24, false);
            try
            {
                for (var index = 0; index < 4; index++)
                {
                    var actor = new GameObject("Leg Seam Closeup QA"); actor.AddComponent<SpriteRenderer>();
                    var definition = TemporaryCharacterCatalog.Get(index);
                    actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
                    actor.AddComponent<PlayerFacing>(); var visual = actor.AddComponent<PlayerSpriteFacingVisual>();
                    visual.InitializeForCharacter(definition);
                    try
                    {
                        for (var row = 0; row < 3; row++)
                        {
                            if (row > 0) visual.AdvanceGait(PlayerSpriteFacingVisual.StrideDistance * (row == 1 ? .25f : .5f), row == 1 ? .1f : .2f);
                            visual.CancelSpriteAttack(); visual.CommitSpriteAttack((WeaponBehaviourType)index, Vector2.right); visual.ApplyFacing();
                            PlayerMotionAssetBuilder.Capture(camera, sheet, index * 600, (2 - row) * 300, 600, 300);
                        }
                    }
                    finally { Object.DestroyImmediate(actor); }
                }
                sheet.Apply(); File.WriteAllBytes("Reports/MotionPolish_v6/MovingLeg_Closeups.png", sheet.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(sheet); }
        }
    }
}
