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
    public sealed class FrontendPortraitPlayModeTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string Root = "Reports/FrontendPortraits_20261103";
        private string previous;
        [SetUp] public void Isolate()
        {
            previous = ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath = Path.Combine(Path.GetTempPath(), "JoseonPortraitQA", System.Guid.NewGuid().ToString("N"), "profile.json");
            ProfileSaveService.CreateDefault().Save(Fixture(2));
        }
        private static ProfileSaveData Fixture(int stage, int character = 0) => JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":11,\"selectedStageIndex\":" + stage + ",\"selectedCharacterIndex\":" + character + ",\"unlockedCharacterMask\":15,\"fullScreen\":false,\"masterVolumeStep\":0}");
        [UnityTearDown] public IEnumerator Cleanup()
        {
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            ProfileSaveService.EditorTestSavePath = previous;
        }
        [UnityTest] public IEnumerator NativeNewSelectionIllustrationsFitCardsHeroesDeploymentAndAppearance()
        {
            if (Application.isBatchMode) Assert.Ignore("Portrait screenshot review needs a native Game view.");
            Directory.CreateDirectory(Root);
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            var controller = Object.FindFirstObjectByType<PrototypeFrontendController>();
            var original = File.ReadAllBytes(ProfileSaveService.EditorTestSavePath);
            foreach (var width in new[] { 960, 1280, 1920 })
            {
                SetResolution(width, width * 9 / 16); for (var i = 0; i < 6; i++) yield return null;
                foreach (var stage in new[] { 2, 1, 21 })
                {
                    typeof(PrototypeFrontendController).GetField("profile", Private).SetValue(controller, Fixture(stage));
                    foreach (var page in new[] { "Deploy", "Character" })
                    {
                        var field = typeof(PrototypeFrontendController).GetField("page", Private);
                        field.SetValue(controller, System.Enum.Parse(field.FieldType, page));
                        yield return null; yield return new WaitForEndOfFrame(); Capture(page + "_" + stage + "_" + width);
                    }
                }
            }
            SetResolution(1280, 720); for (var i = 0; i < 6; i++) yield return null;
            typeof(PrototypeFrontendController).GetField("profile", Private).SetValue(controller, Fixture(2));
            controller.ShowSkins();
            for (var group = 0; group < 6; group++)
            {
                typeof(PrototypeFrontendController).GetField("skinGroupIndex", Private).SetValue(controller, group);
                yield return null; yield return new WaitForEndOfFrame(); Capture("Appearance_" + group);
            }
            Assert.That(File.ReadAllBytes(ProfileSaveService.EditorTestSavePath), Is.EqualTo(original));
            LogAssert.NoUnexpectedReceived();
        }
        private static void Capture(string name)
        {
            Assert.That(FrontendTheme.TextOverflowCount, Is.Zero, FrontendTheme.LastOverflow);
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Root + "/" + name + ".png", image.EncodeToPNG()); }
            finally { Object.Destroy(image); }
        }
        private static void SetResolution(int width, int height) => typeof(UpgradeCardPresentationPlayModeTests)
            .GetMethod("SetCaptureResolution", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { width, height });
    }
}
