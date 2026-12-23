using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class JoseonRelicVisualPlayModeTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private string previousPath;
        [SetUp] public void Isolate()
        {
            previousPath = ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath = Path.Combine(Path.GetTempPath(), "JoseonRelicVisualQA", System.Guid.NewGuid().ToString("N"), "profile.json");
            ProfileSaveService.CreateDefault().Save(JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":11,\"fullScreen\":false,\"masterVolumeStep\":0}"));
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            BalanceTestSession.End(); Time.timeScale = 1;
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            ProfileSaveService.EditorTestSavePath = previousPath;
        }
        [UnityTest] public IEnumerator NativeRelicCardsAndEffectsVisualSmoke()
        {
            if (Application.isBatchMode) Assert.Ignore("Native card layout requires a graphics window.");
            BalanceTestSession.Begin(0); yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.DismissStageIntro();
            var progression = controller.PlayerProgression;
            var catalog = (UpgradeDefinition[])typeof(PlayerProgression).GetField("upgradeCatalog", Private).GetValue(progression);
            var recipes = (EvolutionDefinition[])typeof(PlayerProgression).GetField("evolutionCatalog", Private).GetValue(progression);
            var passives = new[] { "passive.projectile_speed", "passive.phoenix", "passive.regeneration" }.Select(id => new UpgradeChoice(catalog.Single(d => d.Id.Value == id), 0)).ToArray();
            var weapons = new[] { new UpgradeChoice(catalog.Single(d => d.Id.Value == "weapon.singijeon"), 0), new UpgradeChoice(catalog.Single(d => d.Id.Value == "weapon.eobo"), 0),
                new UpgradeChoice(recipes.Single(r => r.EvolvedWeapon.Id.Value == "weapon.singijeon.evolved")) };
            foreach (var width in new[] { 960, 1280 })
            {
                typeof(UpgradeCardPresentationPlayModeTests).GetMethod("SetCaptureResolution", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { width, width * 9 / 16 });
                for (var i = 0; i < 8; i++) yield return null;
                foreach (var sample in new[] { ("Passives", passives), ("Weapons", weapons) })
                {
                    typeof(PlayerProgression).GetField("choices", Private).SetValue(progression, sample.Item2);
                    UpgradeCardView.ResetReviewMetrics(); yield return null; yield return new WaitForEndOfFrame();
                    Assert.That(UpgradeCardView.TextOverflowCount, Is.Zero, UpgradeCardView.LastOverflowText);
                    Capture(sample.Item1 + "_" + width);
                }
            }
            // Actual pooled combat renderers, not a painted representation of the effects.
            var data = BalanceTestSession.Stage.WeaponPool.Single(w => w.Id.Value == "weapon.eobo");
            var relic = controller.PlayerArsenal.gameObject.AddComponent<JoseonRelicWeapon>(); relic.Initialize(data); relic.enabled = false;
            relic.Advance(.4f);
            var combatCamera = Camera.main; Assert.That(combatCamera, Is.Not.Null);
            var target = RenderTexture.GetTemporary(1280, 720, 24); var previous = combatCamera.targetTexture; var active = RenderTexture.active;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                combatCamera.targetTexture = target; combatCamera.Render(); RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
                File.WriteAllBytes("Reports/JoseonRelics_20261023/Seal_Combat.png", image.EncodeToPNG());
            }
            finally { combatCamera.targetTexture = previous; RenderTexture.active = active; RenderTexture.ReleaseTemporary(target); Object.Destroy(image); Object.Destroy(relic); }
            LogAssert.NoUnexpectedReceived();
        }
        private static void Capture(string name)
        {
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try { Directory.CreateDirectory("Reports/JoseonRelics_20261023"); File.WriteAllBytes("Reports/JoseonRelics_20261023/" + name + ".png", image.EncodeToPNG()); }
            finally { Object.Destroy(image); }
        }
    }
}
