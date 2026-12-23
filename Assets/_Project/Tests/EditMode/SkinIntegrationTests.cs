using System;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class SkinIntegrationTests
    {
        [Test] public void CombatIndexPreservesVisualOverridesAndDefaultFallback()
        {
            var index = CombatSkinIndex.Load();
            Assert.That(index, Is.Not.Null);
            foreach (var skin in CosmeticSkinLibrary.Load().Skins)
            {
                var changed = skin.Profiles.Any(p => p.HasChanges);
                Assert.That(index.HasVisualChanges(skin.GroupId, skin.Id), Is.EqualTo(changed), skin.Id);
                if (skin.IsDefault) Assert.That(index.HasVisualChanges(skin.GroupId, "obsolete"), Is.EqualTo(changed));
            }
            var custom = new CombatSkinIndex { entries = new[] {
                new CombatSkinIndex.Entry { group = "sword", id = "painted", isDefault = true, hasChanges = true },
                new CombatSkinIndex.Entry { group = "sword", id = "plain" }
            }};
            Assert.That(custom.HasVisualChanges("sword", null), Is.True);
            Assert.That(custom.HasVisualChanges("sword", "plain"), Is.False);
        }
        [Test] public void LibraryCoversAllTemplatesWithIndependentCharacterWeaponAndEnemyDefaults()
        {
            var library = CosmeticSkinLibrary.Load(); Assert.That(library, Is.Not.Null); library.Validate();
            Assert.That(library.Skins.Count(s => s.IsDefault), Is.EqualTo(44));
            Assert.That(library.Skins.Count(s => s.IsDefault && s.GroupId.StartsWith("character.")), Is.EqualTo(6));
            Assert.That(library.Skins.Count(s => s.IsDefault && s.GroupId.StartsWith("weapon.")), Is.EqualTo(28));
            foreach (var template in MotionSkinTemplateCatalog.Load().Templates)
                Assert.That(library.Selected(new ProfileSaveData(), CosmeticSkinLibrary.GroupFor(template.Id)).ForTemplate(template.Id), Is.Not.Null);
        }
        [TestCase("weapon.sword")][TestCase("weapon.sword.long")][TestCase("weapon.sword.evolved")]
        [TestCase("weapon.spear")][TestCase("weapon.spear.evolved")][TestCase("weapon.bow")]
        [TestCase("weapon.bow.evolved")][TestCase("weapon.jujakung")][TestCase("weapon.matchlock")][TestCase("weapon.matchlock.evolved")]
        public void HandheldWeaponTemplatesIncludeWalkingAndMountedAtlases(string id)
        {
            var template = MotionSkinTemplateCatalog.Load().Find(id);
            Assert.That(template.Clips.Any(c => c.id == "walk.front"), Is.True);
            Assert.That(template.Clips.Any(c => c.id == "walk.side"), Is.True);
            Assert.That(template.Clips.Any(c => c.id == "mounted.attack.back"), Is.True);
            Assert.That(template.Clips.Any(c => c.id == "mounted.walk.side"), Is.True);
            Assert.That(template.TextureSlots.Any(s => s.role == "motion.atlas" && s.source.name.StartsWith("Mounted_")), Is.True);
        }
        [Test] public void OldSaveMigrationAndIndependentChoicesPreserveExistingProgressAndUnknownSkinIds()
        {
            var old = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":9,\"temporaryCurrency\":345,\"maxHealthUpgradeLevel\":4,\"weaponCollectibleIds\":[\"weapon.bow\"],\"bestKills\":128}");
            Assert.That(old.Normalize(), Is.True); Assert.That(old.SchemaVersion, Is.EqualTo(ProfileSaveData.CurrentSchemaVersion));
            old.SetSelectedSkin("character.sword", "skin.actor.custom"); old.SetSelectedSkin("weapon.sword", "skin.weapon.custom");
            var loaded = JsonUtility.FromJson<ProfileSaveData>(JsonUtility.ToJson(old)); loaded.Normalize();
            Assert.That(loaded.GetSelectedSkin("character.sword"), Is.EqualTo("skin.actor.custom"));
            Assert.That(loaded.GetSelectedSkin("weapon.sword"), Is.EqualTo("skin.weapon.custom"));
            Assert.That(loaded.TemporaryCurrency, Is.EqualTo(345)); Assert.That(loaded.MaxHealthUpgradeLevel, Is.EqualTo(4));
            Assert.That(loaded.BestKills, Is.EqualTo(128)); Assert.That(loaded.HasWeaponCollectible("weapon.bow"), Is.True);
            Assert.That(CosmeticSkinLibrary.Load().Selected(loaded, "character.sword").IsDefault, Is.True);
            loaded.SetSelectedSkin("weapon.sword", ""); Assert.That(loaded.GetSelectedSkin("character.sword"), Is.EqualTo("skin.actor.custom"));
        }
        [Test] public void MissingMountedContextIsRejectedBeforeRegistration()
        {
            var library = ScriptableObject.CreateInstance<CosmeticSkinLibrary>(); var skin = ScriptableObject.CreateInstance<CosmeticSkinDefinition>();
            var original = CosmeticSkinLibrary.Load().Skins.Single(s => s.GroupId == "character.sword" && s.IsDefault);
            try
            {
                skin.Configure("fixture", "fixture", original.GroupId, false, new[] { original.ForTemplate("character.sword") });
                library.Configure(new[] { original, skin }); Assert.Throws<InvalidOperationException>(library.Validate);
            }
            finally { Object.DestroyImmediate(skin); Object.DestroyImmediate(library); }
        }
        [Test] public void WeaponOverlayDoesNotOverwriteBodyAndExplicitMaskKeepsUnchangedWeaponColor()
        {
            var original = Texture(Color.red, Color.blue); var body = Texture(Color.green, Color.green);
            var weapon = Texture(Color.red, new Color(1, 1, 0, 1)); var mask = Texture(Color.black, Color.white);
            Texture2D result = null;
            try
            {
                result = CosmeticAtlasComposer.Compose(original, body, weapon, null, Color.white, Color.white);
                var pixels = result.GetPixels(); Assert.That(pixels[0].g, Is.GreaterThan(.95f)); Assert.That(pixels[0].r, Is.LessThan(.05f));
                Assert.That(pixels[1].r, Is.GreaterThan(.95f)); Assert.That(pixels[1].g, Is.GreaterThan(.95f)); Assert.That(pixels[1].b, Is.LessThan(.05f));
                Object.DestroyImmediate(result);
                result = CosmeticAtlasComposer.Compose(original, body, original, mask, Color.white, Color.white);
                pixels = result.GetPixels(); Assert.That(pixels[0].g, Is.GreaterThan(.95f), "masked pixels: " + string.Join(",", pixels)); Assert.That(pixels[1].b, Is.GreaterThan(.95f), "masked pixels: " + string.Join(",", pixels));
                Assert.That(result.width, Is.EqualTo(original.width)); Assert.That(result.GetPixels32().All(p => p.a == 255), Is.True);
            }
            finally { Object.DestroyImmediate(original); Object.DestroyImmediate(body); Object.DestroyImmediate(weapon); Object.DestroyImmediate(mask); if (result != null) Object.DestroyImmediate(result); }
        }
        [Test] public void PreviewUsesSelectedRgbAndItsCacheCanBeInvalidated()
        {
            var template = MotionSkinTemplateCatalog.Load().Find("character.sword"); var profile = ScriptableObject.CreateInstance<CosmeticSkinProfile>();
            try
            {
                profile.Configure(template, null, new[] { new CosmeticRendererTint { rendererPrefix = "Player Motion Silhouette", tint = new Color(.7f, .8f, .9f, 1) } });
                var type = EditorType("MotionSkinTemplatePreview");
                var color = (Color)type.GetMethod("PreviewTint").Invoke(null, new object[] { profile, template.Clips[0] });
                Assert.That(color, Is.EqualTo(new Color(.7f, .8f, .9f, 1)));
                type.GetMethod("InvalidatePreviews").Invoke(null, null);
                var cache = (System.Collections.IDictionary)type.GetField("previews", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                Assert.That(cache.Count, Is.Zero);
            }
            finally { Object.DestroyImmediate(profile); }
        }
        [Test] public void DeeplyAddedEffectRendererReceivesTintWithoutAccumulation()
        {
            var template = MotionSkinTemplateCatalog.Load().Find("weapon.fire"); var profile = ScriptableObject.CreateInstance<CosmeticSkinProfile>();
            var root = new GameObject("fixture"); var material = new Material(Shader.Find("Sprites/Default"));
            try
            {
                profile.Configure(template, null, new[] { new CosmeticRendererTint { rendererPrefix = "Flame ", tint = new Color(.5f, .75f, 1, 1) } });
                var middle = new GameObject("Nested group"); middle.transform.SetParent(root.transform);
                var binder = root.AddComponent<CosmeticSkinBinder>(); binder.BindLayers(null, profile);
                var child = new GameObject("Flame 9"); child.transform.SetParent(middle.transform); var renderer = child.AddComponent<SpriteRenderer>(); renderer.sharedMaterial = material;
                binder.ApplyVisuals(); binder.ApplyVisuals(); var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block);
                Assert.That(block.GetColor("_Color"), Is.EqualTo(new Color(.5f, .75f, 1, 1))); binder.Clear();
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(material); Object.DestroyImmediate(profile); }
        }
        [Test] public void BuildGuardRejectsInvalidAlphaBeforePlayerBuild()
        {
            var template = MotionSkinTemplateCatalog.Load().Find("weapon.naval.flame"); var source = template.TextureSlots[0];
            var replacement = new Texture2D(source.source.width, source.source.height); var profile = ScriptableObject.CreateInstance<CosmeticSkinProfile>();
            var key = Guid.NewGuid().ToString("N"); var profilePath = "Assets/_Project/Tests/EditMode/QA_InvalidSkin_" + key + ".asset";
            var texturePath = "Assets/_Project/Tests/EditMode/QA_InvalidTexture_" + key + ".asset";
            try
            {
                UnityEditor.AssetDatabase.CreateAsset(replacement, texturePath);
                profile.Configure(template, new[] { new CosmeticTextureReplacement { source = source.source, replacement = replacement, runtimeTextureName = source.runtimeTextureName } });
                UnityEditor.AssetDatabase.CreateAsset(profile, profilePath);
                var guard = Activator.CreateInstance(EditorType("CosmeticSkinBuildGuard"));
                var error = Assert.Throws<TargetInvocationException>(() => guard.GetType().GetMethod("OnPreprocessBuild").Invoke(guard, new object[] { null }));
                StringAssert.Contains("Skin validation failed before build", error.InnerException.Message);
            }
            finally { UnityEditor.AssetDatabase.DeleteAsset(profilePath); UnityEditor.AssetDatabase.DeleteAsset(texturePath); }
        }
        private static Texture2D Texture(params Color[] colors)
        { var texture = new Texture2D(colors.Length, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point }; texture.SetPixels(colors); texture.Apply(); return texture; }
        private static Type EditorType(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Joseon.Editor." + name)).First(t => t != null);
    }
}
