using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Editor
{
    public static class PlayerAppearanceAuditBuilder
    {
        public const string Root = "Reports/PlayerAppearance_20261023";
        public static void CaptureBeforeFromCommandLine() => Capture("Before");
        public static void CaptureAfterFromCommandLine() => Capture("After");
        public static void CaptureQualityFromCommandLine() => Capture("Quality20261103");
        public static void CaptureQualityBaselineFromCommandLine() => Capture("QualityBaseline20261103");
        private static readonly Vector2[] Directions = { Vector2.down, Vector2.right, Vector2.up, Vector2.left };
        public static GameObject Actor(int index, bool mounted = false, int sword = 0, bool hero = false)
        {
            var actor = new GameObject("Player Appearance QA"); actor.AddComponent<SpriteRenderer>();
            var definition = TemporaryCharacterCatalog.Get(index);
            actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
            actor.AddComponent<PlayerFacing>();
            var visual = actor.AddComponent<PlayerSpriteFacingVisual>(); visual.InitializeForCharacter(definition);
            if (sword == 1) visual.SetLongSwordSkin(true);
            if (sword == 2) visual.SetSwordSkin(true);
            if (mounted) visual.Mount(hero ? "MountedMotion/Mounted_YiSeongGye_v4" : null);
            return actor;
        }

        private static void Capture(string revision)
        {
            Directory.CreateDirectory(Root + "/" + revision);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Player audit camera"); var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 1.30f; camera.transform.position = Vector3.back * 10;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f, .11f, .14f);
            var rows = new List<PoseRow>();
            try
            {
                for (var mount = 0; mount < 2; mount++)
                {
                    var sheet = new Texture2D(1440, 960, TextureFormat.RGB24, false);
                    try
                    {
                        for (var column = 0; column < 6; column++)
                        for (var view = 0; view < 4; view++)
                        {
                            var index = column < 3 ? 0 : column-2;
                            var sword = column < 3 ? column : 0;
                            var actor = Actor(index, mount == 1, sword);
                            try
                            {
                                var visual = actor.GetComponent<PlayerSpriteFacingVisual>();
                                actor.GetComponent<PlayerFacing>().SetFromMovement(Directions[view]);
                                visual.ApplyFacing();
                                camera.orthographicSize = mount == 1 ? 1.45f : 1.15f;
                                PlayerMotionAssetBuilder.Capture(camera, sheet, column*240, (3-view)*240, 240, 240);
                                rows.Add(Row(actor, index, mount == 1, sword, view));
                            }
                            finally { Object.DestroyImmediate(actor); }
                        }
                        sheet.Apply(); File.WriteAllBytes(Root+"/"+revision+"/"+(mount == 1 ? "Mounted" : "Foot")+"_Directions.png", sheet.EncodeToPNG());
                    }
                    finally { Object.DestroyImmediate(sheet); }
                }
                for (var index = 0; index < 4; index++)
                {
                    MotionSheet(camera, revision, index, false, false);
                    MotionSheet(camera, revision, index, true, false);
                }
                MotionSheet(camera, revision, 0, true, true);
                CapturePortraits(camera, revision);
                CaptureShips(camera, revision);
                ExportSlots(revision);
                File.WriteAllText(Root+"/"+revision+"/Poses.json", JsonUtility.ToJson(new PoseSnapshot { rows = rows.ToArray() }, true));
                Debug.Log("Player appearance audit captured: " + revision);
            }
            finally { Object.DestroyImmediate(cameraObject); }
        }

        private static void CaptureShips(Camera camera, string revision)
        {
            var sheet = new Texture2D(800, 1000, TextureFormat.RGB24, false);
            try
            {
                camera.orthographicSize = 2.1f;
                for (var column = 0; column < 2; column++)
                for (var direction = 0; direction < 4; direction++)
                {
                    var actor = new GameObject("Yi Sun-sin ship appearance QA");
                    try
                    {
                        actor.AddComponent<SpriteRenderer>(); actor.AddComponent<PlayerFacing>();
                        var visual = actor.AddComponent<NavalShipVisual>(); visual.Configure();
                        if (column == 1) visual.SetTurtle(); visual.RenderPose(direction, 0, false);
                        PlayerMotionAssetBuilder.Capture(camera, sheet, column*400, (3-direction)*250, 400,250);
                    }
                    finally { Object.DestroyImmediate(actor); }
                }
                sheet.Apply(); File.WriteAllBytes(Root+"/"+revision+"/YiSunSin_Ship_Directions.png",sheet.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(sheet); }
        }

        private static void CapturePortraits(Camera camera, string revision)
        {
            var sheet = new Texture2D(1200, 600, TextureFormat.RGB24, false);
            try
            {
                for (var index = 0; index < 4; index++)
                for (var mode = 0; mode < 2; mode++)
                {
                    var actor = new GameObject("Portrait QA");
                    try
                    {
                        var source = mode == 0 ? PlayerAnimationCatalog.FrontPortrait(index) : PlayerPortraitCatalog.Get(index);
                        actor.AddComponent<SpriteRenderer>(); actor.AddComponent<PrototypeVisual>().Initialize(source, Color.white, 1.15f, 10);
                        camera.orthographicSize = .8f;
                        PlayerMotionAssetBuilder.Capture(camera, sheet, index*300, (1-mode)*300, 300, 300);
                    }
                    finally { Object.DestroyImmediate(actor); }
                }
                sheet.Apply(); File.WriteAllBytes(Root+"/"+revision+"/Portrait_Source_Vs_Masked.png", sheet.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(sheet); PlayerPortraitCatalog.Clear(); }
        }

        private static void MotionSheet(Camera camera, string revision, int index, bool mounted, bool hero)
        {
            // Four directions x (eight walking samples + eight attack samples).
            var sheet = new Texture2D(2560, 720, TextureFormat.RGB24, false);
            try
            {
                for (var view = 0; view < 4; view++)
                {
                    var actor = Actor(index, mounted, 0, hero);
                    try
                    {
                        var visual = actor.GetComponent<PlayerSpriteFacingVisual>();
                        actor.GetComponent<PlayerFacing>().SetFromMovement(Directions[view]);
                        camera.orthographicSize = mounted ? 1.5f : 1.25f;
                        for (var sample = 0; sample < 8; sample++)
                        {
                            visual.AdvanceGait((mounted ? MountedSoldierVisual.StrideDistance : PlayerSpriteFacingVisual.StrideDistance)/8, .1f);
                            visual.ApplyFacing();
                            PlayerMotionAssetBuilder.Capture(camera, sheet, sample*160, (3-view)*180, 160, 180);
                        }
                        visual.PrepareSpriteAttack((WeaponBehaviourType)index, Directions[view], .30f);
                        for (var sample = 0; sample < 8; sample++)
                        {
                            if (sample == 3) visual.CommitSpriteAttack((WeaponBehaviourType)index, Directions[view]);
                            if (sample > 0 && sample != 3)
                            {
                                var seconds = sample < 3 ? .10f : .045f;
                                visual.AdvanceGait(.03f, seconds); visual.AdvanceSpriteAttack(seconds);
                            }
                            visual.ApplyFacing();
                            PlayerMotionAssetBuilder.Capture(camera, sheet, (8+sample)*160, (3-view)*180, 160, 180);
                        }
                    }
                    finally { Object.DestroyImmediate(actor); }
                }
                sheet.Apply(); File.WriteAllBytes(Root+"/"+revision+"/"+(hero ? "YiSeongGye" : PlayerAnimationCatalog.CharacterNames[index])+
                    (mounted ? "_Mounted" : "_Foot")+"_Motion.png", sheet.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(sheet); }
        }

        private static PoseRow Row(GameObject actor, int index, bool mounted, int sword, int view)
        {
            var visual = actor.GetComponent<PlayerSpriteFacingVisual>();
            var held = mounted ? visual.MountedVisual.HeldSword : visual.HeldSaingeom;
            var frame = actor.GetComponent<SpriteRenderer>().sprite;
            return new PoseRow { character = PlayerAnimationCatalog.CharacterNames[index], mounted = mounted, swordVariant = sword,
                direction = view, sprite = frame == null ? "" : frame.name, bodyHeight = visual.RenderedBodyHeight,
                sourcePpu = frame == null ? 0 : frame.pixelsPerUnit, heldSword = held != null && held.enabled,
                heldPosition = held == null ? Vector3.zero : held.transform.localPosition,
                heldScale = held == null ? Vector3.zero : held.transform.localScale };
        }

        private static void ExportSlots(string revision)
        {
            var catalog = MotionSkinTemplateCatalog.Load();
            var rows = catalog.Templates.Where(t => t.Id.StartsWith("character.") || new[] { "weapon.sword", "weapon.sword.evolved", "weapon.sword.long", "weapon.spear", "weapon.spear.evolved", "weapon.bow", "weapon.bow.evolved", "weapon.matchlock", "weapon.matchlock.evolved" }.Contains(t.Id))
                .Select(t => new SlotRow { id = t.Id, driver = t.PlaybackDriver,
                    textures = t.TextureSlots.Select(s => new TextureRow { role = s.role, runtimeName = s.runtimeTextureName, path = AssetDatabase.GetAssetPath(s.source) }).ToArray(),
                    frameCount = t.Clips.Sum(c => c.frames.Length), weaponSocketFrames = t.Clips.Sum(c => c.frames.Count(f => f.hasWeaponSocket)),
                    silhouettePolicy = "Exact alpha/layout required for direct atlas swaps; new silhouettes require a new visual mesh/metrics, never new colliders." }).ToArray();
            File.WriteAllText(Root+"/"+revision+"/SkinSlots.json", JsonUtility.ToJson(new SlotSnapshot { rows = rows }, true));
        }
        [Serializable] private sealed class PoseSnapshot { public string[] columns = { "Sword", "Long sword", "Saingeom", "Spear", "Bow", "Matchlock" }; public string[] directions = { "Front", "Right", "Back", "Left" }; public PoseRow[] rows; }
        [Serializable] private sealed class PoseRow { public string character, sprite; public bool mounted, heldSword; public int swordVariant, direction; public float bodyHeight, sourcePpu; public Vector3 heldPosition, heldScale; }
        [Serializable] private sealed class SlotSnapshot { public SlotRow[] rows; }
        [Serializable] private sealed class SlotRow { public string id, driver, silhouettePolicy; public TextureRow[] textures; public int frameCount, weaponSocketFrames; }
        [Serializable] private sealed class TextureRow { public string role, runtimeName, path; }
    }
}
