using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class PlayerAppearanceAuditTests
    {
        private static Texture2D PixelTexture(string name, params Color[] colors)
        {
            var texture = new Texture2D(colors.Length, 1) { name = name, filterMode = FilterMode.Point };
            texture.SetPixels(colors); texture.Apply(); return texture;
        }
        [Test] public void SharedReplacementTextureDoesNotSelectAnotherSourcesMask()
        {
            var a = PixelTexture("same name", Color.red); var b = PixelTexture("same name", Color.blue);
            var replacement = PixelTexture("shared replacement", Color.green);
            var ma = PixelTexture("mask a", Color.white); var mb = PixelTexture("mask b", Color.black);
            var profile = ScriptableObject.CreateInstance<CosmeticSkinProfile>();
            try
            {
                var first = new CosmeticTextureReplacement { source = a, replacement = replacement, overlayMask = ma };
                var second = new CosmeticTextureReplacement { source = b, replacement = replacement, overlayMask = mb };
                profile.Configure(null, new[] { first, second });
                Assert.That(profile.MappingFor(a), Is.SameAs(first)); Assert.That(profile.MappingFor(b), Is.SameAs(second));
                Assert.That(profile.MappingFor(b).overlayMask, Is.SameAs(mb));
            }
            finally { foreach (var o in new Object[] { a,b,replacement,ma,mb,profile }) Object.DestroyImmediate(o); }
        }
        [Test] public void CostumeMaskKeepsTheHandheldEquipmentUnchangedAndWeaponLayerStillWins()
        {
            var source = PixelTexture("source", Color.red, Color.blue);
            var body = PixelTexture("body", Color.green, Color.green);
            var bodyMask = PixelTexture("body mask", Color.white, Color.black);
            var weapon = PixelTexture("weapon", Color.red, Color.yellow);
            var weaponMask = PixelTexture("weapon mask", Color.black, Color.white);
            Texture2D first = null, second = null;
            try
            {
                first = CosmeticAtlasComposer.Compose(source, body, null, null, new Color(.5f,.5f,.5f,1), Color.white, bodyMask);
                var pixels = first.GetPixels();
                Assert.That(pixels[0].g, Is.EqualTo(.5f).Within(.01f)); Assert.That(pixels[1], Is.EqualTo(Color.blue));
                second = CosmeticAtlasComposer.Compose(source, body, weapon, weaponMask, Color.white, Color.white, bodyMask);
                var equipped = second.GetPixels()[1];
                Assert.That(equipped.r, Is.EqualTo(Color.yellow.r).Within(1f/255));
                Assert.That(equipped.g, Is.EqualTo(Color.yellow.g).Within(1f/255));
                Assert.That(equipped.b, Is.EqualTo(Color.yellow.b).Within(1f/255));
            }
            finally { foreach (var o in new Object[] { source,body,bodyMask,weapon,weaponMask,first,second }) if (o != null) Object.DestroyImmediate(o); }
        }
        [Test] public void SameSpriteCanHaveDistinctRendererSpecificCompositesAndClearRestoresBoth()
        {
            var source = PixelTexture("shared", Color.white); var sprite = Sprite.Create(source, new Rect(0,0,1,1), Vector2.one*.5f,1);
            var template = ScriptableObject.CreateInstance<MotionSkinTemplate>(); var profile = ScriptableObject.CreateInstance<CosmeticSkinProfile>();
            var root = new GameObject("skin cache fixture");
            try
            {
                template.Configure("qa", "qa", MotionTemplateKind.Character, "", "qa", "", new CosmeticMotionClip[0],
                    new[] { new CosmeticTextureSlot { source = source, runtimeTextureName = source.name, role = "motion.atlas" } }, new[] { "First", "Second" });
                profile.Configure(template, null, new[] { new CosmeticRendererTint { rendererPrefix = "First", tint = Color.red }, new CosmeticRendererTint { rendererPrefix = "Second", tint = Color.green } });
                var a = new GameObject("First renderer"); a.transform.SetParent(root.transform); var ar = a.AddComponent<SpriteRenderer>(); ar.sprite = sprite;
                var b = new GameObject("Second renderer"); b.transform.SetParent(root.transform); var br = b.AddComponent<SpriteRenderer>(); br.sprite = sprite;
                var binder = root.AddComponent<CosmeticSkinBinder>(); binder.BindLayers(profile, null); binder.ApplyVisuals();
                Assert.That(ar.sprite.texture, Is.Not.SameAs(br.sprite.texture));
                Assert.That(ar.sprite.texture.GetPixels()[0].r, Is.GreaterThan(.99f)); Assert.That(br.sprite.texture.GetPixels()[0].g, Is.GreaterThan(.99f));
                binder.Clear(); Assert.That(ar.sprite, Is.SameAs(sprite)); Assert.That(br.sprite, Is.SameAs(sprite));
            }
            finally { foreach (var o in new Object[] { root,profile,template,sprite,source }) Object.DestroyImmediate(o); }
        }
        [Test] public void AuthoringPreviewAndRuntimeUseTheSameProtectedCostumeMask()
        {
            var source = PixelTexture("source",Color.red,Color.blue); var replacement = PixelTexture("costume",Color.green,Color.blue);
            var mask = PixelTexture("costume mask",Color.white,Color.black);
            var template = ScriptableObject.CreateInstance<MotionSkinTemplate>(); var profile = ScriptableObject.CreateInstance<CosmeticSkinProfile>();
            var previewType = System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Joseon.Editor.MotionSkinTemplatePreview")).First(t => t != null);
            try
            {
                template.Configure("qa","qa",MotionTemplateKind.Character,"","qa","",new CosmeticMotionClip[0],
                    new[] { new CosmeticTextureSlot { source=source,runtimeTextureName=source.name,role="motion.atlas" } },new[] { "Player Motion Silhouette" });
                profile.Configure(template,new[] { new CosmeticTextureReplacement { source=source,replacement=replacement,overlayMask=mask } },
                    new[] { new CosmeticRendererTint { rendererPrefix="Player Motion Silhouette",tint=new Color(.5f,.5f,.5f,1) } });
                var texture = (Texture2D)previewType.GetMethod("PreviewTexture").Invoke(null,new object[] { profile,new CosmeticMotionClip { id="idle.front" },source });
                Assert.That(texture.GetPixels()[0].g,Is.EqualTo(.5f).Within(.01f));
                Assert.That(texture.GetPixels()[1],Is.EqualTo(Color.blue));
            }
            finally
            {
                previewType.GetMethod("InvalidatePreviews").Invoke(null,null);
                foreach(var o in new Object[] { source,replacement,mask,template,profile }) Object.DestroyImmediate(o);
            }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void PortraitUsesGameSilhouetteRatherThanOpaqueAtlasBackground(int character)
        {
            try
            {
                var portrait = PlayerPortraitCatalog.Get(character);
                var pixels = portrait.texture.GetPixels32();
                Assert.That(pixels.Count(p => p.a == 0), Is.GreaterThan(pixels.Length*.1f));
                Assert.That(pixels.Count(p => p.a >= 128), Is.GreaterThan(pixels.Length*.1f));
                Assert.That(portrait.rect.position, Is.EqualTo(Vector2.zero));
                Assert.That(PlayerPortraitCatalog.Get(character), Is.SameAs(portrait));
            }
            finally { PlayerPortraitCatalog.Clear(); }
        }
        [Test] public void PortraitUsesSelectedCostumeTintWithoutEditingSourceTextureOrStats()
        {
            var frame = PlayerAnimationCatalog.FrontPortrait(0);
            var profile = ScriptableObject.CreateInstance<CosmeticSkinProfile>();
            try
            {
                var template = MotionSkinTemplateCatalog.Load().Find("character.sword");
                profile.Configure(template, null, new[] { new CosmeticRendererTint { rendererPrefix = "Player Motion Silhouette", tint = new Color(.5f,1,1,1) } });
                var original = PlayerPortraitCatalog.Create(frame, null, null).texture.GetPixels32();
                var tinted = PlayerPortraitCatalog.Create(frame, profile, null).texture.GetPixels32();
                var sample = System.Array.FindIndex(original, p => p.a >= 128 && p.r > 32);
                Assert.That(sample, Is.GreaterThanOrEqualTo(0));
                Assert.That(tinted[sample].r, Is.EqualTo(original[sample].r*.5f).Within(2));
                Assert.That(tinted[sample].g, Is.EqualTo(original[sample].g).Within(2));
                Assert.That(frame.texture.name, Is.EqualTo("Player_Sword_Walk_v5"));
            }
            finally { PlayerPortraitCatalog.Clear(); Object.DestroyImmediate(profile); }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void NearDiagonalAttackPreservesTravelDirectionButCardinalAttackStillTurns(int character)
        {
            var actor = Character(character); var visual = actor.GetComponent<PlayerSpriteFacingVisual>(); var facing = actor.GetComponent<PlayerFacing>();
            try
            {
                facing.SetFromMovement(Vector2.down); visual.ApplyFacing();
                var nearDiagonal = new Vector2(1,-.99f);
                facing.SetFromMovement(nearDiagonal); visual.ApplyFacing(); Assert.That(visual.CurrentDirection, Is.EqualTo(PlayerVisualDirection.Front));
                visual.PrepareSpriteAttack((WeaponBehaviourType)character, nearDiagonal, .3f);
                Assert.That(visual.CurrentDirection, Is.EqualTo(PlayerVisualDirection.Front));
                visual.CommitSpriteAttack((WeaponBehaviourType)character, nearDiagonal); Assert.That(visual.CurrentAttackFrame, Is.EqualTo(3));
                visual.CancelSpriteAttack(); visual.PrepareSpriteAttack((WeaponBehaviourType)character, Vector2.right, .3f);
                Assert.That(visual.CurrentDirection, Is.EqualTo(PlayerVisualDirection.Side));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void HeroUsesCleanPreparationBridgeWithoutChangingContactPhase(int view)
        {
            var actor = Character(0); var visual = actor.GetComponent<PlayerSpriteFacingVisual>();
            try
            {
                var direction = new[] { Vector2.down, Vector2.right, Vector2.up }[view];
                actor.GetComponent<PlayerFacing>().SetFromMovement(direction); visual.Mount("MountedMotion/Mounted_YiSeongGye_v4");
                visual.PrepareSpriteAttack(WeaponBehaviourType.SwordArc, direction,.3f); visual.AdvanceGait(0,.22f); visual.ApplyFacing();
                Assert.That(visual.MountedVisual.AttackFrame, Is.EqualTo(2));
                Assert.That(visual.MountedVisual.CurrentSprite.name, Is.EqualTo("attack"+new[] { "front", "side", "back" }[view]+"_1"));
                visual.CommitSpriteAttack(WeaponBehaviourType.SwordArc,direction); visual.ApplyFacing();
                Assert.That(visual.MountedVisual.CurrentSprite.name, Does.EndWith("_3")); Assert.That(visual.MountedVisual.AttackFrame, Is.EqualTo(3));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        private static GameObject Character(int index)
        {
            var actor = new GameObject("Player QA"); actor.AddComponent<SpriteRenderer>(); var definition = TemporaryCharacterCatalog.Get(index);
            actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath),Color.white,1.15f,10);
            actor.AddComponent<PlayerFacing>(); actor.AddComponent<PlayerSpriteFacingVisual>().InitializeForCharacter(definition); return actor;
        }
    }
}
