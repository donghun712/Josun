using System.Collections;
using System.IO;
using System.Reflection;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class PlayerAppearanceAuditPlayModeTests
    {
        private string previousPath;
        [SetUp] public void IsolateSave()
        {
            BalanceTestSession.End(); previousPath = ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath = Path.Combine(Path.GetTempPath(), "JoseonPlayerAppearanceQA", System.Guid.NewGuid().ToString("N"), "profile.json");
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":11,\"selectedStageIndex\":2,\"unlockedCharacterMask\":15,\"fullScreen\":false,\"resolutionIndex\":0,\"masterVolumeStep\":0}");
            ProfileSaveService.CreateDefault().Save(profile);
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = 1; BalanceTestSession.End();
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            PlayerPortraitCatalog.Clear(); ProfileSaveService.EditorTestSavePath = previousPath;
        }
        [UnityTest] public IEnumerator NativeCharacterAndSkinSelectionPortraitsRenderWithoutMutatingTheProfile()
        {
            if (Application.isBatchMode) Assert.Ignore("Native character/skin UI capture is exercised separately with graphics.");
            var original = File.ReadAllBytes(ProfileSaveService.EditorTestSavePath);
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            typeof(UpgradeCardPresentationPlayModeTests).GetMethod("SetCaptureResolution", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { 1280,720 });
            for (var i = 0; i < 8; i++) yield return null;
            var frontend = Object.FindFirstObjectByType<PrototypeFrontendController>();
            var page = typeof(PrototypeFrontendController).GetField("page", BindingFlags.Instance | BindingFlags.NonPublic);
            page.SetValue(frontend, System.Enum.Parse(page.FieldType, "Character"));
            yield return null; yield return new WaitForEndOfFrame(); Capture("Native_CharacterSelection");
            frontend.ShowSkins(); yield return null; yield return new WaitForEndOfFrame(); Capture("Native_SkinSelection");
            Assert.That(File.ReadAllBytes(ProfileSaveService.EditorTestSavePath), Is.EqualTo(original));
            var hero = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":11,\"selectedStageIndex\":1,\"fullScreen\":false,\"masterVolumeStep\":0}");
            typeof(PrototypeFrontendController).GetField("profile", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(frontend, hero);
            page.SetValue(frontend, System.Enum.Parse(page.FieldType, "Character"));
            yield return null; yield return new WaitForEndOfFrame(); Capture("Native_HeroSelection");
            Assert.That(File.ReadAllBytes(ProfileSaveService.EditorTestSavePath), Is.EqualTo(original));
            LogAssert.NoUnexpectedReceived();
        }
        private static void Capture(string name)
        {
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                Assert.That(texture.width, Is.EqualTo(1280)); Assert.That(texture.height, Is.EqualTo(720));
                Directory.CreateDirectory("Reports/PlayerAppearance_20261023/After");
                File.WriteAllBytes("Reports/PlayerAppearance_20261023/After/"+name+".png", texture.EncodeToPNG());
            }
            finally { Object.Destroy(texture); }
        }
    }
}
