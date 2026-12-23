using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class MotionSkinTemplateTests
    {
        [Test] public void CatalogReloadsWithAllCurrentCharactersAndWeaponsAndNoRetiredHwacha()
        {
            var catalog = MotionSkinTemplateCatalog.Load(); Assert.That(catalog, Is.Not.Null); catalog.Validate();
            Assert.That(catalog.Templates.Count, Is.EqualTo(49));
            Assert.That(catalog.Templates.Count(t => t.Kind == MotionTemplateKind.Weapon), Is.EqualTo(28));
            foreach (var id in Enumerable.Range(0, WeaponCollectionCatalog.Count).Select(i => WeaponCollectionCatalog.Get(i).id))
                Assert.That(catalog.Find(id), Is.Not.Null, id);
            foreach (var id in new[] { "weapon.naval.cannon", "weapon.naval.archers", "weapon.naval.scatter", "weapon.naval.flame" })
                Assert.That(catalog.Find(id), Is.Not.Null, id);
            Assert.That(catalog.Templates.Any(t => t.Id.Contains("hwacha")), Is.False);
            foreach (var t in catalog.Templates)
            {
                Assert.That(t.CosmeticOnly, Is.True); Assert.That(t.TextureSlots, Is.Not.Empty, t.Id);
                var profile = Resources.Load<CosmeticSkinProfile>("MotionTemplates/Defaults/" + t.Id.Replace('.', '_'));
                Assert.That(profile, Is.Not.Null, t.Id); profile.Validate(); Assert.That(profile.Template, Is.SameAs(t));
                Assert.That(profile.Textures, Is.Empty); Assert.That(profile.Tints, Is.Empty);
            }
        }
        [TestCase("sword")][TestCase("spear")][TestCase("bow")][TestCase("matchlock")]
        public void CharacterTemplateHasCompleteThreeViewGaitAndAttack(string name)
        {
            var catalog = MotionSkinTemplateCatalog.Load(); var t = catalog.Find("character." + name);
            Assert.That(t.Clips.Count, Is.EqualTo(9));
            foreach (var direction in new[] { "front", "side", "back" })
            {
                Assert.That(t.Clips.Single(c => c.id == "walk." + direction).frames.Length, Is.EqualTo(direction == "side" ? 8 : 6));
                var attack = t.Clips.Single(c => c.id == "attack." + direction);
                Assert.That(attack.frames.Length, Is.EqualTo(6)); Assert.That(attack.frames[3].normalizedTime, Is.EqualTo(1f / 3).Within(.001f));
            }
            var mounted = catalog.Find(t.Id + ".mounted"); Assert.That(mounted.Clips.Count, Is.EqualTo(9));
            foreach (var c in mounted.Clips.Where(c => c.state != CosmeticMotionState.Idle)) Assert.That(c.frames.Length, Is.EqualTo(8));
        }
        [TestCase("character.yiseonggye.mounted")]
        [TestCase("character.yisunsin.panok")][TestCase("character.yisunsin.turtle")]
        [TestCase("enemy.ship.sekibune")][TestCase("enemy.ship.atakebune")]
        [TestCase("enemy.wihwado.pursuer")][TestCase("enemy.wihwado.blocker")]
        public void SpecialAppearancesArePreparedAndHavePersistentSourceTextures(string id)
        {
            var t = MotionSkinTemplateCatalog.Load().Find(id); Assert.That(t, Is.Not.Null); t.Validate();
            foreach (var slot in t.TextureSlots) Assert.That(UnityEditor.AssetDatabase.GetAssetPath(slot.source), Is.Not.Empty);
        }
        [Test] public void EveryWeaponDocumentsItsNativeEffectDriverAndSkinDoesNotContainGameplayFields()
        {
            foreach (var t in MotionSkinTemplateCatalog.Load().Templates.Where(t => t.Kind == MotionTemplateKind.Weapon))
            { Assert.That(t.EffectTracks.Count, Is.GreaterThan(0)); Assert.That(t.EffectTracks[0].states, Is.Not.Empty); }
            var fields = typeof(CosmeticSkinProfile).GetFields(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            CollectionAssert.AreEquivalent(new[] { "template", "textures", "tints" }, fields.Select(f => f.Name));
            foreach (var field in typeof(MotionSkinTemplate).GetFields(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                Assert.That(field.FieldType.Namespace, Is.Not.EqualTo("Joseon.Gameplay.Data"));
        }
        [Test] public void ExportedCatalogAndFramesCanBeHandedToAnArtistWithoutUnity()
        {
            Assert.That(File.Exists("ArtTemplates/MotionSkins/catalog.json"), Is.True);
            Assert.That(File.Exists("ArtTemplates/MotionSkins/README.md"), Is.True);
            foreach (var t in MotionSkinTemplateCatalog.Load().Templates)
            {
                var file = "ArtTemplates/MotionSkins/Definitions/" + t.Id + ".json";
                Assert.That(File.Exists(file), Is.True); var json = File.ReadAllText(file);
                StringAssert.Contains("\"cosmeticOnly\": true", json); StringAssert.Contains("\"textureSlots\"", json);
                foreach (var slot in t.TextureSlots)
                    Assert.That(File.Exists("ArtTemplates/MotionSkins/References/" + Path.GetFileName(UnityEditor.AssetDatabase.GetAssetPath(slot.source))), Is.True);
            }
        }
        [Test] public void WrongDimensionsOrUnlistedTexturesOrTransparencyTintAreRejected()
        {
            var t = MotionSkinTemplateCatalog.Load().Find("weapon.naval.flame");
            var source = t.TextureSlots[0]; var wrong = new Texture2D(2, 2); var profile = ScriptableObject.CreateInstance<CosmeticSkinProfile>();
            try
            {
                profile.Configure(t, new[] { new CosmeticTextureReplacement { source = source.source, replacement = wrong, runtimeTextureName = source.runtimeTextureName } });
                Assert.Throws<InvalidOperationException>(profile.Validate);
                profile.Configure(t, new[] { new CosmeticTextureReplacement { source = wrong, replacement = wrong, runtimeTextureName = "wrong" } });
                Assert.Throws<InvalidOperationException>(profile.Validate);
                profile.Configure(t, null, new[] { new CosmeticRendererTint { rendererPrefix = t.TintRendererPrefixes[0], tint = new Color(1, 1, 1, .3f) } });
                Assert.Throws<InvalidOperationException>(profile.Validate);
                profile.Configure(t, null, new[] { new CosmeticRendererTint { rendererPrefix = "Health bar", tint = Color.white } });
                Assert.Throws<InvalidOperationException>(profile.Validate);
            }
            finally { Object.DestroyImmediate(wrong); Object.DestroyImmediate(profile); }
        }
        [Test] public void EditorValidatorRejectsAChangedSilhouetteButAllowsRecolor()
        {
            var source = new Texture2D(2, 2) { name = "fixture" }; var replacement = new Texture2D(2, 2);
            var t = ScriptableObject.CreateInstance<MotionSkinTemplate>(); var p = ScriptableObject.CreateInstance<CosmeticSkinProfile>();
            var pixels = new[] { new Color32(20, 30, 40, 0), new Color32(30, 40, 50, 255), new Color32(0, 0, 0, 128), new Color32(0, 0, 0, 255) };
            source.SetPixels32(pixels); source.Apply(); replacement.SetPixels32(pixels); replacement.Apply();
            t.Configure("fixture", "fixture", MotionTemplateKind.Weapon, "", "fixture", "", Array.Empty<CosmeticMotionClip>(),
                new[] { new CosmeticTextureSlot { source = source, runtimeTextureName = source.name } }, Array.Empty<string>());
            p.Configure(t, new[] { new CosmeticTextureReplacement { source = source, replacement = replacement } });
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Joseon.Editor.CosmeticSkinProfileValidator")).First(x => x != null);
            var validate = type.GetMethod("Validate");
            try
            {
                validate.Invoke(null, new object[] { p });
                pixels[0] = new Color32(250, 0, 0, 255); replacement.SetPixels32(pixels); replacement.Apply();
                Assert.Throws<TargetInvocationException>(() => validate.Invoke(null, new object[] { p }));
            }
            finally { Object.DestroyImmediate(t); Object.DestroyImmediate(p); Object.DestroyImmediate(source); Object.DestroyImmediate(replacement); }
        }
        [Test] public void BinderChangesOnlyVisualsKeepsHitboxStatsAndRestoresOriginalFrame()
        {
            var t = MotionSkinTemplateCatalog.Load().Find("character.sword"); var slot = t.TextureSlots[0];
            var p = ScriptableObject.CreateInstance<CosmeticSkinProfile>(); var target = new Texture2D(slot.source.width, slot.source.height);
            var sprite = t.Clips[0].frames[0].CreateSprite(); var actor = new GameObject("fixture");
            try
            {
                p.Configure(t, new[] { new CosmeticTextureReplacement { source = slot.source, replacement = target, runtimeTextureName = slot.runtimeTextureName } });
                var sr = actor.AddComponent<SpriteRenderer>(); sr.sprite = sprite;
                var collider = actor.AddComponent<CircleCollider2D>(); collider.radius = .31f; collider.offset = new Vector2(.04f, -.08f);
                var health = actor.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 123);
                var sword = actor.AddComponent<MeleeArcWeapon>(); var range = sword.Range; var damage = sword.Damage; var cooldown = sword.Cooldown;
                actor.transform.position = new Vector3(3, 4, 0); var position = actor.transform.position;
                var binder = actor.AddComponent<CosmeticSkinBinder>(); binder.Bind(p); binder.ApplyVisuals();
                Assert.That(sr.sprite.texture, Is.SameAs(target)); Assert.That(sr.sprite.rect, Is.EqualTo(sprite.rect));
                Assert.That(sr.sprite.pivot, Is.EqualTo(sprite.pivot)); Assert.That(sr.sprite.pixelsPerUnit, Is.EqualTo(sprite.pixelsPerUnit));
                Assert.That(collider.radius, Is.EqualTo(.31f)); Assert.That(collider.offset, Is.EqualTo(new Vector2(.04f, -.08f)));
                Assert.That(health.CurrentHealth, Is.EqualTo(123)); Assert.That(actor.transform.position, Is.EqualTo(position));
                Assert.That(sword.Range, Is.EqualTo(range)); Assert.That(sword.Damage, Is.EqualTo(damage)); Assert.That(sword.Cooldown, Is.EqualTo(cooldown));
                var child = new GameObject("invalidate renderer cache"); child.transform.SetParent(actor.transform);
                binder.Clear(); Assert.That(sr.sprite, Is.SameAs(sprite));
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(sprite); Object.DestroyImmediate(target); Object.DestroyImmediate(p); }
        }
        [Test] public void HiddenOriginalFrameAndMeshGeometryStayCanonicalAndTintDoesNotAccumulate()
        {
            var source = new Texture2D(2, 2) { name = "fixture" }; var target = new Texture2D(2, 2);
            var t = ScriptableObject.CreateInstance<MotionSkinTemplate>(); var p = ScriptableObject.CreateInstance<CosmeticSkinProfile>();
            var actor = new GameObject("fixture"); var material = new Material(Shader.Find("Sprites/Default")); var mesh = new Mesh();
            var sprite = Sprite.Create(source, new Rect(0, 0, 2, 2), Vector2.one * .5f);
            try
            {
                t.Configure("fixture", "fixture", MotionTemplateKind.Character, "", "fixture", "", Array.Empty<CosmeticMotionClip>(),
                    new[] { new CosmeticTextureSlot { source = source, runtimeTextureName = source.name } }, new[] { "Motion" });
                p.Configure(t, new[] { new CosmeticTextureReplacement { source = source, replacement = target } },
                    new[] { new CosmeticRendererTint { rendererPrefix = "Motion", tint = new Color(.5f, .5f, .5f, 1) } });
                var sr = actor.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.forceRenderingOff = true;
                var visual = new GameObject("Motion"); visual.transform.SetParent(actor.transform);
                visual.AddComponent<MeshFilter>().sharedMesh = mesh; mesh.vertices = new[] { Vector3.zero, Vector3.up, Vector3.right };
                var renderer = visual.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
                var block = new MaterialPropertyBlock(); block.SetTexture("_MainTex", source); block.SetColor("_Color", new Color(.8f, .6f, .4f, .3f)); block.SetFloat("_Fixture", 19);
                renderer.SetPropertyBlock(block); var vertices = mesh.vertices;
                var binder = actor.AddComponent<CosmeticSkinBinder>(); binder.Bind(p);
                for (var i = 0; i < 10; i++) binder.ApplyVisuals();
                renderer.GetPropertyBlock(block); Assert.That(block.GetTexture("_MainTex"), Is.SameAs(target));
                Assert.That(block.GetColor("_Color"), Is.EqualTo(new Color(.4f, .3f, .2f, .3f)));
                Assert.That(block.GetFloat("_Fixture"), Is.EqualTo(19)); Assert.That(sr.sprite, Is.SameAs(sprite));
                CollectionAssert.AreEqual(vertices, mesh.vertices);
                binder.Clear(); renderer.GetPropertyBlock(block); Assert.That(block.GetTexture("_MainTex"), Is.SameAs(source));
                Assert.That(block.GetColor("_Color"), Is.EqualTo(new Color(.8f, .6f, .4f, .3f)));
                // A driver may select a different, unskinned atlas after the last
                // cosmetic pass. Removing a skin must not resurrect an older pose.
                binder.Bind(p); renderer.GetPropertyBlock(block);
                block.SetTexture("_MainTex", Texture2D.whiteTexture); block.SetColor("_Color", Color.white); renderer.SetPropertyBlock(block);
                binder.Clear(); renderer.GetPropertyBlock(block);
                Assert.That(block.GetTexture("_MainTex"), Is.SameAs(Texture2D.whiteTexture)); Assert.That(block.GetColor("_Color"), Is.EqualTo(Color.white));
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(sprite); Object.DestroyImmediate(mesh); Object.DestroyImmediate(material); Object.DestroyImmediate(source); Object.DestroyImmediate(target); Object.DestroyImmediate(t); Object.DestroyImmediate(p); }
        }
    }
}
