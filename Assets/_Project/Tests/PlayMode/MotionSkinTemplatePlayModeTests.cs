using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class MotionSkinTemplatePlayModeTests
    {
        private string previousPath, fixture;
        private byte[] originalSave;
        private CosmeticSkinProfile profile;
        private readonly List<Texture2D> ownedTextures = new List<Texture2D>();
        [SetUp] public void IsolateSave()
        {
            BalanceTestSession.End(); previousPath = ProfileSaveService.EditorTestSavePath;
            fixture = Path.Combine(Path.GetTempPath(), "JoseonMotionSkinQA", System.Guid.NewGuid().ToString("N"), "profile.json");
            ProfileSaveService.EditorTestSavePath = fixture; ProfileSaveService.CreateDefault().Save(new ProfileSaveData());
            originalSave = File.ReadAllBytes(fixture);
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            BalanceTestSession.End(); Time.timeScale = 1;
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            if (profile != null) Object.Destroy(profile);
            foreach (var texture in ownedTextures) Object.Destroy(texture); ownedTextures.Clear();
            Assert.That(File.ReadAllBytes(fixture), Is.EqualTo(originalSave)); ProfileSaveService.EditorTestSavePath = previousPath;
        }
        private void Configure(MotionSkinTemplate template, bool recolor = false)
        {
            if (profile != null) Object.Destroy(profile);
            profile = ScriptableObject.CreateInstance<CosmeticSkinProfile>();
            profile.Configure(template, template.TextureSlots.Select(s => {
                var replacement = s.source;
                if (recolor)
                {
                    var pixels = s.source.GetPixels32();
                    for (var i = 0; i < pixels.Length; i++) pixels[i].r = (byte)(pixels[i].r * .8f);
                    replacement = new Texture2D(s.source.width, s.source.height, TextureFormat.RGBA32, false) { name = "QA cosmetic hull" };
                    replacement.SetPixels32(pixels); replacement.Apply(); ownedTextures.Add(replacement);
                }
                return new CosmeticTextureReplacement { source = s.source, replacement = replacement, runtimeTextureName = s.runtimeTextureName };
            }).ToArray(),
                template.TintRendererPrefixes.Select(p => new CosmeticRendererTint { rendererPrefix = p, tint = new Color(.85f, .9f, 1, 1) }).ToArray());
        }
        [UnityTest] public IEnumerator FourPlayableCharactersReuseTheirOriginalAttackAndMountedGaitWithUnchangedStats()
        {
            var names = new[] { "sword", "spear", "bow", "matchlock" };
            for (var i = 0; i < 4; i++)
            {
                BalanceTestSession.Begin(i); Time.timeScale = 1;
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
                var actor = Object.FindFirstObjectByType<PlayerProgression>().gameObject;
                var health = actor.GetComponent<Health>(); var motor = actor.GetComponent<PlayerMotor>(); var collider = actor.GetComponent<CircleCollider2D>();
                var hp = health.CurrentHealth; var speed = motor.MoveSpeed; var radius = collider.radius; var offset = collider.offset;
                var visual = actor.GetComponent<PlayerSpriteFacingVisual>(); var primary = visual.PrimaryAttackStyle;
                var pending = actor.GetComponent<PlayerProgression>().PendingLevelUps;
                Configure(MotionSkinTemplateCatalog.Load().Find("character." + names[i]));
                var binder = actor.AddComponent<CosmeticSkinBinder>(); binder.Bind(profile);
                for (var n = 0; n < 4; n++) { visual.CommitSpriteAttack((Joseon.Gameplay.Data.WeaponBehaviourType)i, Vector2.right); visual.AdvanceSpriteAttack(.06f); yield return null; }
                Assert.That(visual.PrimaryAttackStyle, Is.EqualTo(primary));
                Assert.That(health.CurrentHealth, Is.EqualTo(hp)); Assert.That(motor.MoveSpeed, Is.EqualTo(speed));
                Assert.That(collider.radius, Is.EqualTo(radius)); Assert.That(collider.offset, Is.EqualTo(offset));
                Assert.That(actor.GetComponent<PlayerProgression>().PendingLevelUps, Is.EqualTo(pending));
                binder.Clear(); visual.Mount();
                Configure(MotionSkinTemplateCatalog.Load().Find("character." + names[i] + ".mounted")); binder.Bind(profile);
                yield return null; yield return null;
                Assert.That(visual.IsMounted, Is.True); Assert.That(visual.MountedVisual.CurrentSprite, Is.Not.Null);
                Assert.That(collider.radius, Is.EqualTo(radius)); Assert.That(collider.offset, Is.EqualTo(offset));
                Assert.That(motor.MoveSpeed, Is.EqualTo(speed)); Assert.That(health.CurrentHealth, Is.EqualTo(hp));
                binder.Clear(); LogAssert.NoUnexpectedReceived();
            }
        }
        [UnityTest] public IEnumerator PanokAndTurtleKeepTheSameProjectionSocketsWeaponsAndHitboxAcrossCosmeticBinding()
        {
            BalanceTestSession.Begin(0, true); Time.timeScale = 1;
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var actor = Object.FindFirstObjectByType<PlayerProgression>().gameObject; var ship = actor.GetComponent<NavalShipVisual>();
            var collider = actor.GetComponent<CircleCollider2D>(); var radius = collider.radius;
            foreach (var turtle in new[] { false, true })
            {
                if (turtle) { ship.SetTurtle(); yield return new WaitForSecondsRealtime(.2f); }
                Configure(MotionSkinTemplateCatalog.Load().Find(turtle ? "character.yisunsin.turtle" : "character.yisunsin.panok"), true);
                var binder = actor.GetComponent<CosmeticSkinBinder>() ?? actor.AddComponent<CosmeticSkinBinder>();
                foreach (var direction in new[] { Vector2.down, Vector2.right, Vector2.up, Vector2.left })
                {
                    actor.GetComponent<PlayerFacing>().SetFromMovement(direction);
                    ship.Face(direction); ship.RenderPose(ship.DirectionIndex, 0, false); yield return null;
                    Assert.That(ship.BowDirection, Is.EqualTo(direction));
                    var area = ship.ProjectedHullArea; var socket = ship.BatterySocket(0); var mouth = ship.Mouth;
                    var count = actor.GetComponents<NavalWeapon>().Length;
                    binder.Bind(profile); yield return null; yield return null;
                    Assert.That(ship.ProjectedHullArea, Is.EqualTo(area).Within(.0001f));
                    Assert.That(ship.BatterySocket(0), Is.EqualTo(socket)); Assert.That(ship.Mouth, Is.EqualTo(mouth));
                    Assert.That(collider.radius, Is.EqualTo(radius)); Assert.That(actor.GetComponents<NavalWeapon>().Length, Is.EqualTo(count));
                    Assert.That(ship.OarCount, Is.Zero); binder.Clear();
                }
                LogAssert.NoUnexpectedReceived();
            }
        }
    }
}
