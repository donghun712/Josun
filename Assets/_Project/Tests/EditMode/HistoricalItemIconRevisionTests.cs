using System.Collections.Generic;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class HistoricalItemIconRevisionTests
    {
        public static IEnumerable<string> IconIds => HistoricalItemIconCatalog.Entries.Select(entry => entry.Id);

        [TestCaseSource(nameof(IconIds))]
        public void EveryActualItemLoadsItsDedicatedTransparentRasterAndCorrectImporter(string id)
        {
            Assert.That(HistoricalItemIconCatalog.TryGetPath(id, out var resourcePath), Is.True);
            var texture = Resources.Load<Texture2D>(resourcePath);
            Assert.That(texture, Is.Not.Null, id);
            Assert.That(PrototypeItemIcons.Get(id), Is.SameAs(texture));
            Assert.That(PrototypeItemIcons.Get(id), Is.SameAs(PrototypeItemIcons.Get(id)), "Cached lookup");
            Assert.That(texture.name, Does.Not.StartWith("Temporary Icon"));
            var path = AssetDatabase.GetAssetPath(texture);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.alphaIsTransparency, Is.True);
            Assert.That(importer.alphaSource, Is.EqualTo(TextureImporterAlphaSource.FromInput));
            Assert.That(importer.mipmapEnabled, Is.False);
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
            var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(decoded.LoadImage(File.ReadAllBytes(path)), Is.True);
                Assert.That(decoded.width, Is.EqualTo(decoded.height));
                Assert.That(decoded.GetPixel(0, 0).a, Is.LessThan(.01f));
                Assert.That(decoded.GetPixel(decoded.width - 1, decoded.height - 1).a, Is.LessThan(.01f));
                var occupied = 0; const int samples = 64;
                for (var y = 0; y < samples; y++) for (var x = 0; x < samples; x++)
                    if (decoded.GetPixel(x * decoded.width / samples, y * decoded.height / samples).a > .5f) occupied++;
                Assert.That(occupied / (float)(samples * samples), Is.InRange(.01f, .82f), "Visible object and real transparent background");
            }
            finally { Object.DestroyImmediate(decoded); }
        }

        [Test] public void RegistryCoversAllWeaponsPassivesAndHorseWithoutDuplicatePictures()
        {
            var ids = HistoricalItemIconCatalog.Entries.Select(entry => entry.Id).ToArray();
            Assert.That(ids.Length, Is.EqualTo(39));
            Assert.That(ids.Distinct().Count(), Is.EqualTo(39));
            // Royal Decree still shares its family art; Hwacha has its own cart icon.
            Assert.That(HistoricalItemIconCatalog.Entries.Select(entry => entry.ResourcePath).Distinct().Count(), Is.EqualTo(38));
            foreach (var guid in AssetDatabase.FindAssets("t:WeaponData", new[] { "Assets/_Project/Data/Prototype" }))
                Assert.That(ids, Does.Contain(AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(guid)).RawId));
            foreach (var guid in AssetDatabase.FindAssets("t:PassiveData", new[] { "Assets/_Project/Data/Prototype" }))
                Assert.That(ids, Does.Contain(AssetDatabase.LoadAssetAtPath<PassiveData>(AssetDatabase.GUIDToAssetPath(guid)).RawId));
            foreach (var collectible in Enumerable.Range(0, WeaponCollectionCatalog.Count).Select(WeaponCollectionCatalog.Get))
                Assert.That(HistoricalItemIconCatalog.TryGetPath(collectible.iconId, out _), Is.True);
        }

        [Test] public void HorseOnlyAppearsForEvolutionAndPassivesHaveStatRelatedSubjects()
        {
            Assert.That(ContentDisplayNames.Icon("passive.move_speed", 5), Is.EqualTo("passive.move_speed"));
            Assert.That(HistoricalItemIconCatalog.TryGetPath("passive.move_speed", out var walking), Is.True);
            Assert.That(walking, Does.EndWith("Jipsin"));
            Assert.That(HistoricalItemIconCatalog.TryGetPath("passive.move_speed.mounted", out var mounted), Is.True);
            Assert.That(mounted, Does.EndWith("Horse"));
            Assert.That(PrototypeItemIcons.Get("passive.move_speed"), Is.Not.SameAs(PrototypeItemIcons.Get("passive.move_speed.mounted")));
            Assert.That(HistoricalItemIconCatalog.Entries.Single(entry => entry.Id == "passive.duration").Meaning, Does.Contain("해시계"));
            Assert.That(HistoricalItemIconCatalog.Entries.Single(entry => entry.Id == "passive.defense").Meaning, Does.Contain("흉갑"));
            Assert.That(HistoricalItemIconCatalog.Entries.Single(entry => entry.Id == "passive.experience_gain").Meaning, Does.Contain("서책"));
        }

        [Test] public void RejectedOrAmbiguousMotifsAreNotRegisteredAsCurrentPassiveArt()
        {
            var expected = new Dictionary<string, string> {
                { "passive.area", "Area_Mokcheok_v3" },
                { "passive.luck", "Luck_Gwijumeoni_v3" },
                { "passive.currency_gain", "Currency_Sangpyeong_v3" },
                { "passive.experience_gain", "Experience_Seonjang_v3" }
            };
            foreach (var pair in expected)
            {
                var entry = HistoricalItemIconCatalog.Entries.Single(item => item.Id == pair.Key);
                Assert.That(entry.FileName, Is.EqualTo(pair.Value));
                Assert.That(Resources.Load<Texture2D>(entry.ResourcePath), Is.Not.Null);
            }
            Assert.That(HistoricalItemIconCatalog.Entries.Single(item => item.Id == "passive.luck").Meaning, Does.Contain("귀주머니"));
            Assert.That(HistoricalItemIconCatalog.Entries.Single(item => item.Id == "passive.area").Meaning, Does.Contain("목척"));
            Assert.That(HistoricalItemIconCatalog.Entries.Single(item => item.Id == "passive.experience_gain").Meaning, Does.Contain("오른쪽 다섯 구멍"));
        }

        [Test] public void KoreanArtReviewPolicyAndPostGenerationReviewAreSaved()
        {
            Assert.That(File.Exists("ArtDirection/KoreanVisualReview.json"), Is.True);
            Assert.That(File.Exists("Reports/Korean_Item_Art_Review_v3.json"), Is.True);
            var policy = File.ReadAllText("ArtDirection/KoreanVisualReview.json");
            Assert.That(policy, Does.Contain("preGenerationReferenceCheck"));
            Assert.That(policy, Does.Contain("postGenerationVisualComparison"));
            Assert.That(policy, Does.Contain("rejectAndRegenerate"));
        }

        [Test] public void UIAliasesShareRevisedIconsButDifferentEvolutionItemsDoNot()
        {
            Assert.That(PrototypeItemIcons.Get("weapon.sword.saingeom"), Is.SameAs(PrototypeItemIcons.Get("weapon.sword.evolved")));
            Assert.That(PrototypeItemIcons.Get("weapon.shield.dokkaebi"), Is.SameAs(PrototypeItemIcons.Get("weapon.shield.evolved")));
            Assert.That(PrototypeItemIcons.Get("weapon.bow"), Is.Not.SameAs(PrototypeItemIcons.Get("weapon.bow.evolved")));
            Assert.That(PrototypeItemIcons.Get("weapon.fire"), Is.Not.SameAs(PrototypeItemIcons.Get("weapon.fire.evolved")));
            Assert.That(PrototypeItemIcons.Get("weapon.coins"), Is.Not.SameAs(PrototypeItemIcons.Get("weapon.coins.evolved")));
            Assert.That(Resources.Load<Texture2D>("PrototypeArt/Weapon_Saingeom_v1"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("PrototypeArt/Weapon_Ssangryonggeom_Single_v1"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("PrototypeArt/Weapon_DokkaebiShield_v1"), Is.Not.Null);
        }
    }
}
