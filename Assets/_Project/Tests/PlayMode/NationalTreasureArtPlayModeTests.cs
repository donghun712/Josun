using System.Collections;
using System.IO;
using System.Reflection;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class NationalTreasureArtPlayModeTests
    {
        private string directory;
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        [SetUp] public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "JoseonTreasureArtTests", System.Guid.NewGuid().ToString("N"));
            ProfileSaveService.EditorTestSavePath = Path.Combine(directory, "profile.json");
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = 1;
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype");
            NationalTreasureArtCatalog.ReleaseTextures();
            ProfileSaveService.EditorTestSavePath = null;
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
        [UnityTest] public IEnumerator RealFrontendCollectionPagingPreservesSaveIdentityAndLoadsOnlyReviewedArt()
        {
            var service = ProfileSaveService.CreateDefault();
            var profile = new ProfileSaveData(); profile.TryAwardCollectible(0); service.Save(profile);
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            var frontend = Object.FindFirstObjectByType<PrototypeFrontendController>(); Assert.That(frontend, Is.Not.Null);
            Assert.That(frontend.Profile.HasCollectible(0), Is.True);
            var type = typeof(PrototypeFrontendController);
            var page = type.GetField("page", PrivateInstance);
            page.SetValue(frontend, System.Enum.Parse(page.FieldType, "Collection"));
            var changePage = type.GetMethod("ChangeCollectionPage", PrivateInstance);
            changePage.Invoke(frontend, new object[] { 0 });
            // Invoke the real page controller without depending on batch-mode GUI repaint timing.
            for (var index = 0; index < CollectiblePageLayout.PageCount(NationalTreasureCatalog.Count); index++)
            {
                yield return null;
                var current = (int)type.GetField("collectionPage", PrivateInstance).GetValue(frontend);
                var selected = (int)type.GetField("selectedCollectibleIndex", PrivateInstance).GetValue(frontend);
                Assert.That(current, Is.EqualTo(index)); Assert.That(selected, Is.EqualTo(index * CollectiblePageLayout.PageSize));
                var entry = NationalTreasureCatalog.Get(selected); var art = NationalTreasureArtCatalog.Get(entry.id);
                var texture = NationalTreasureArtCatalog.LoadTexture(entry.id);
                Assert.That(texture == null, Is.EqualTo(art == null));
                if (texture != null) Assert.That(texture.filterMode, Is.EqualTo(FilterMode.Point));
                changePage.Invoke(frontend, new object[] { 1 });
            }
            Assert.That(frontend.Profile.CollectibleCount, Is.EqualTo(1));
            Assert.That(service.Load().HasCollectible(0), Is.True); Assert.That(service.Load().SchemaVersion, Is.EqualTo(ProfileSaveData.CurrentSchemaVersion));
            var cached = NationalTreasureArtCatalog.LoadTexture(NationalTreasureCatalog.Get(0).id);
            Assert.That(cached, Is.Not.Null);
            Assert.That(NationalTreasureArtCatalog.CachedTextureCount, Is.GreaterThan(0));
            Object.Destroy(frontend.gameObject); yield return null;
            // The Editor can keep the asset alive for import/inspection; assert our cache releases it.
            Assert.That(NationalTreasureArtCatalog.CachedTextureCount, Is.Zero, "Leaving the menu releases the collection texture cache.");
            Assert.That(NationalTreasureArtCatalog.LoadTexture(NationalTreasureCatalog.Get(0).id), Is.Not.Null);
        }
        [UnityTest] public IEnumerator All353ImagesLoadInTheRealCollectionIncludingLabelledSubstitutes()
        {
            var service = ProfileSaveService.CreateDefault(); service.Save(new ProfileSaveData());
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            var frontend = Object.FindFirstObjectByType<PrototypeFrontendController>();
            Assert.That(frontend, Is.Not.Null);
            var page = typeof(PrototypeFrontendController).GetField("page", PrivateInstance);
            page.SetValue(frontend, System.Enum.Parse(page.FieldType, "Collection"));
            var sourceBased = 0; var substitutes = 0;
            for (var index = 0; index < NationalTreasureCatalog.Count; index++)
            {
                var entry = NationalTreasureCatalog.Get(index);
                var art = NationalTreasureArtCatalog.Get(entry.id);
                Assert.That(art, Is.Not.Null, entry.DisplayName);
                Assert.That(NationalTreasureArtCatalog.LoadTexture(entry.id), Is.Not.Null, entry.DisplayName);
                if (art.IsFeatureBasedSubstitute)
                {
                    substitutes++;
                    Assert.That(art.photoDescription, Does.Contain("대체 도트"));
                    Assert.That(art.imageUrl, Is.Null.Or.Empty);
                    Assert.That(art.sourcePage, Is.EqualTo(entry.sourceUrl));
                }
                else sourceBased++;
                Assert.That(NationalTreasureArtCatalog.CachedTextureCount, Is.LessThanOrEqualTo(24));
                if (index % 24 == 0) yield return null;
            }
            Assert.That(sourceBased + substitutes, Is.EqualTo(353));
            Assert.That(sourceBased, Is.GreaterThan(0));
            Assert.That(frontend.Profile.CollectibleCount, Is.Zero, "Looking at art must not award collectibles.");
            Assert.That(service.Load().CollectibleCount, Is.Zero);
        }
    }
}
