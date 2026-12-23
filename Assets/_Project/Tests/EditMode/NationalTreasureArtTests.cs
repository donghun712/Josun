using System.Collections.Generic;
using Joseon.Gameplay.Persistence;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;
using Joseon.Gameplay.Prototype;

namespace Joseon.Core.Tests
{
    public sealed class NationalTreasureArtTests
    {
        [Test] public void BothLocalesContainCollectionArtLabelsWithoutRewritingOtherContent()
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(PrototypeLocalization.TableName);
            foreach (var language in new[] { SystemLanguage.Korean, SystemLanguage.English })
            {
                var locale = LocalizationEditorSettings.GetLocale(language);
                var table = collection.GetTable(locale.Identifier) as StringTable;
                foreach (var key in new[] { "frontend.collection_art_header", "frontend.collection_art_detail", "frontend.art_pending", "frontend.art_credit", "frontend.art_source", "frontend.art_substitute", "frontend.art_factual_source" })
                    Assert.That(table.GetEntry(key)?.Value, Is.Not.Null.And.Not.Empty, language + ": " + key);
            }
        }
        [TestCase("A", true)] [TestCase("E", true)] [TestCase("A/F", true)] [TestCase("E/F", true)] [TestCase("PD-Art", true)]
        [TestCase("B", false)] [TestCase("C", false)] [TestCase("D", false)] [TestCase("F", false)]
        [TestCase("B/F", false)] [TestCase("", false)] [TestCase(null, false)]
        public void OnlyCommercialDerivativeCompatibleReferencesAreAccepted(string code, bool accepted)
            => Assert.That(NationalTreasureArtCatalog.IsAllowedLicense(code), Is.EqualTo(accepted));

        [Test] public void IndependentlyCreatedSubstituteRequiresExplicitApprovalAndNoPhotoInput()
        {
            var art = new NationalTreasureArtDefinition {
                licenseCode = "ORIGINAL", artKind = "feature-based-substitute", userAuthorizedSubstitute = true,
                independentCreationConfirmed = true, sourcePage = "https://www.heritage.go.kr/", photoDescription = "유물 특징 기반 도트"
            };
            Assert.That(NationalTreasureArtCatalog.IsAllowedLicense("ORIGINAL"), Is.False, "A generated-art marker cannot license a photo.");
            Assert.That(NationalTreasureArtCatalog.IsAllowedSource(art), Is.True);
            art.userAuthorizedSubstitute = false;
            Assert.That(NationalTreasureArtCatalog.IsAllowedSource(art), Is.False);
            art.userAuthorizedSubstitute = true; art.independentCreationConfirmed = false;
            Assert.That(NationalTreasureArtCatalog.IsAllowedSource(art), Is.False);
            art.independentCreationConfirmed = true; art.imageUrl = "https://example.com/restricted.jpg";
            Assert.That(NationalTreasureArtCatalog.IsAllowedSource(art), Is.False);
            art.imageUrl = ""; art.photoSourcePage = "https://example.com/photo";
            Assert.That(NationalTreasureArtCatalog.IsAllowedSource(art), Is.False);
            art.photoSourcePage = ""; art.artKind = "reference-faithful";
            Assert.That(NationalTreasureArtCatalog.IsAllowedSource(art), Is.False);
        }

        [Test] public void ReviewedArtHasUniqueStableIdentityLicensedSourceAndUsableTransparentAsset()
        {
            var seen = new HashSet<string>(); var count = 0;
            for (var i = 0; i < NationalTreasureCatalog.Count; i++)
            {
                var baseEntry = NationalTreasureCatalog.Get(i); var art = NationalTreasureArtCatalog.Get(baseEntry.id);
                if (art == null) continue;
                count++; Assert.That(seen.Add(art.id), Is.True);
                Assert.That(art.officialName, Is.EqualTo(baseEntry.officialName));
                Assert.That(art.sourcePage, Is.EqualTo(baseEntry.sourceUrl));
                if (art.IsFeatureBasedSubstitute)
                {
                    Assert.That(art.licenseCode, Is.EqualTo("ORIGINAL"));
                    Assert.That(art.imageUrl, Is.Null.Or.Empty);
                    Assert.That(art.photoSourcePage, Is.Null.Or.Empty);
                    Assert.That(art.photoDescription, Does.Contain("대체 도트"));
                    Assert.That(art.userAuthorizedSubstitute && art.independentCreationConfirmed, Is.True);
                    Assert.That(art.provider, Is.EqualTo("유물 특징 기반 독립 생성"));
                }
                else
                {
                    var photoUri = new System.Uri(art.imageUrl);
                    Assert.That(photoUri.Scheme, Is.EqualTo("https"));
                    if (art.provider == "국가유산청") Assert.That(photoUri.Host, Is.EqualTo("www.khs.go.kr"));
                    else if (art.provider == "Wikimedia Commons")
                    {
                        Assert.That(art.licenseCode, Is.EqualTo("PD-Art"));
                        Assert.That(photoUri.Host, Is.EqualTo("upload.wikimedia.org"));
                        Assert.That(art.photoSourcePage, Does.StartWith("https://commons.wikimedia.org/wiki/File:"));
                        Assert.That(art.copyrightHolder, Is.Not.Null.And.Not.Empty);
                    }
                    else
                    {
                        Assert.That(art.provider, Is.EqualTo("한국학중앙연구원 한국민족문화대백과사전"));
                        Assert.That(photoUri.Host, Is.EqualTo("devin.aks.ac.kr"));
                        Assert.That(art.photoSourcePage, Does.StartWith("https://encykorea.aks.ac.kr/Article/E"));
                        Assert.That(art.copyrightHolder, Is.Not.Null.And.Not.Empty);
                    }
                    Assert.That(NationalTreasureArtCatalog.IsAllowedLicense(art.licenseCode), Is.True);
                }
                Assert.That(NationalTreasureArtCatalog.IsAllowedSource(art), Is.True);
                Assert.That(art.resourcePath, Does.Contain(art.id));
                var texture = NationalTreasureArtCatalog.LoadTexture(art.id); Assert.That(texture, Is.Not.Null);
                Assert.That(texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(texture.width, Is.LessThanOrEqualTo(512)); Assert.That(texture.height, Is.LessThanOrEqualTo(512));
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
                Assert.That(importer.alphaIsTransparency, Is.True); Assert.That(importer.mipmapEnabled, Is.False);
                Assert.That(importer.isReadable, Is.False);
            }
            Assert.That(count, Is.GreaterThanOrEqualTo(4)); Assert.That(count, Is.EqualTo(NationalTreasureArtCatalog.AvailableCount));
            Assert.That(NationalTreasureCatalog.Count, Is.EqualTo(353));
            NationalTreasureArtCatalog.ReleaseTextures();
        }
        [Test] public void EveryTreasureHasAnApprovedImageWithoutChangingTheTextOnlySaveCatalog()
        {
            Assert.That(NationalTreasureArtCatalog.AvailableCount, Is.EqualTo(NationalTreasureCatalog.Count));
            Assert.That(NationalTreasureCatalog.Count, Is.EqualTo(353));
            var catalog = Resources.Load<TextAsset>("Collectibles/NationalTreasureCatalog");
            Assert.That(catalog.text, Does.Contain("\"includesImages\": false"));
            for (var index = 0; index < NationalTreasureCatalog.Count; index++)
                Assert.That(NationalTreasureArtCatalog.Get(NationalTreasureCatalog.Get(index).id), Is.Not.Null);
        }
        [Test] public void UnknownArtDoesNotSubstituteAnUnrelatedImage()
        {
            Assert.That(NationalTreasureArtCatalog.Get("unknown"), Is.Null);
            Assert.That(NationalTreasureArtCatalog.LoadTexture("unknown"), Is.Null);
            Assert.That(NationalTreasureArtCatalog.LoadTexture(null), Is.Null);
            var firstId = NationalTreasureCatalog.Get(0).id;
            var first = NationalTreasureArtCatalog.LoadTexture(firstId);
            Assert.That(NationalTreasureArtCatalog.LoadTexture(firstId), Is.SameAs(first));
            NationalTreasureArtCatalog.ReleaseTextures();
            Assert.That(NationalTreasureArtCatalog.LoadTexture(firstId), Is.Not.Null);
            NationalTreasureArtCatalog.ReleaseTextures();
        }
        [Test] public void LargeCollectionKeepsTextureCacheBoundedAndCanReloadEvictedFirstItem()
        {
            NationalTreasureArtCatalog.ReleaseTextures();
            var seenPaths = new HashSet<string>();
            var loadedCount = 0; string firstId = null;
            for (var index = 0; index < NationalTreasureCatalog.Count; index++)
            {
                var id = NationalTreasureCatalog.Get(index).id;
                var art = NationalTreasureArtCatalog.Get(id);
                if (art == null) continue;
                Assert.That(seenPaths.Add(art.resourcePath), Is.True, "Each treasure must have its own image.");
                firstId ??= id;
                Assert.That(NationalTreasureArtCatalog.LoadTexture(id), Is.Not.Null);
                loadedCount++;
                Assert.That(NationalTreasureArtCatalog.CachedTextureCount,
                    Is.LessThanOrEqualTo(NationalTreasureArtCatalog.MaximumCachedTextures));
            }
            Assert.That(loadedCount, Is.GreaterThan(NationalTreasureArtCatalog.MaximumCachedTextures));
            Assert.That(NationalTreasureArtCatalog.LoadTexture(firstId), Is.Not.Null);
            Assert.That(NationalTreasureArtCatalog.CachedTextureCount,
                Is.EqualTo(NationalTreasureArtCatalog.MaximumCachedTextures));
            NationalTreasureArtCatalog.ReleaseTextures();
            Assert.That(NationalTreasureArtCatalog.CachedTextureCount, Is.Zero);
        }
    }
}
