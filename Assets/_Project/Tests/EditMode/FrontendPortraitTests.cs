using System.Linq;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class FrontendPortraitTests
    {
        [TestCase("Sword_v1")] [TestCase("Spear_v1")] [TestCase("Bow_v1")] [TestCase("Rifle_v1")]
        [TestCase("YiSeongGye_Mounted_v1")] [TestCase("Panokseon_Side_v1")]
        public void SelectionArtKeepsResolutionTransparencyAndBoundedFraming(string name)
        {
            var image = Resources.Load<Texture2D>(FrontendPortraitCatalog.Root + name);
            Assert.That(image, Is.Not.Null); Assert.That(Mathf.Max(image.width, image.height), Is.GreaterThanOrEqualTo(1024));
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(image));
            Assert.That(importer.alphaSource, Is.EqualTo(TextureImporterAlphaSource.FromInput));
            Assert.That(importer.alphaIsTransparency, Is.True); Assert.That(importer.npotScale, Is.EqualTo(TextureImporterNPOTScale.None));
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
            var rect = FrontendPortraitCatalog.Source(name);
            Assert.That(rect.width, Is.GreaterThan(0)); Assert.That(rect.height, Is.GreaterThan(0));
            Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(0)); Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(0));
            Assert.That(rect.xMax, Is.LessThanOrEqualTo(1.001f)); Assert.That(rect.yMax, Is.LessThanOrEqualTo(1.001f));
            if (name.StartsWith("Panokseon")) Assert.That(image.width * rect.width / (image.height * rect.height), Is.GreaterThan(2.4f));
        }
        [Test] public void CustomBodyOrWeaponSelectionUsesItsActualSkinInsteadOfUnrelatedDefaultArt()
        {
            var library = CosmeticSkinLibrary.Load(); var originals = library.Skins.ToArray();
            var custom = ScriptableObject.CreateInstance<CosmeticSkinDefinition>();
            var profile = new ProfileSaveData();
            try
            {
                var body = originals.Single(s => s.GroupId == "character.sword" && s.IsDefault);
                custom.Configure("qa.portrait.body", "QA body", body.GroupId, false, body.Profiles);
                library.Configure(originals.Concat(new[] { custom }).ToArray()); profile.SetSelectedSkin(body.GroupId, custom.Id);
                Assert.That(FrontendPortraitCatalog.Character(0, profile), Is.Null);
                Assert.That(PlayerPortraitCatalog.Get(0, profile), Is.Not.Null);
                profile.SetSelectedSkin(body.GroupId, null);
                var weapon = originals.Single(s => s.GroupId == "weapon.sword" && s.IsDefault);
                custom.Configure("qa.portrait.weapon", "QA weapon", weapon.GroupId, false, weapon.Profiles);
                profile.SetSelectedSkin(weapon.GroupId, custom.Id);
                Assert.That(FrontendPortraitCatalog.Character(0, profile), Is.Null);
                profile.SetSelectedSkin(weapon.GroupId, null);
                Assert.That(FrontendPortraitCatalog.Character(0, profile), Is.Not.Null);
            }
            finally { library.Configure(originals); Object.DestroyImmediate(custom); PlayerPortraitCatalog.Clear(); }
        }
    }
}
