using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class UpgradeCardPresentationPlayModeTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private string previousPath;
        [SetUp] public void IsolateSave()
        {
            previousPath = ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath = Path.Combine(Path.GetTempPath(), "JoseonChoiceCards", System.Guid.NewGuid().ToString("N"), "profile.json");
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            BalanceTestSession.End(); Time.timeScale = 1;
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            ProfileSaveService.EditorTestSavePath = previousPath;
        }
        [UnityTest] public IEnumerator ActualSelectionUsesConciseNumbersAndLiveEvolutionRecipes()
        {
            BalanceTestSession.Begin(0); yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var progression = Object.FindFirstObjectByType<CombatPrototypeController>().PlayerProgression;
            Assert.That(progression.HasSelectableChoices, Is.True);
            var catalog = (UpgradeDefinition[])typeof(PlayerProgression).GetField("upgradeCatalog", Private).GetValue(progression);
            var sword = catalog.Single(d => d.Id.Value == "weapon.sword");
            Assert.That(progression.DescribeChoice(new UpgradeChoice(sword, 1)).Hints.Count, Is.EqualTo(2));
            var power = catalog.Single(d => d.Id.Value == "passive.attack_power");
            Assert.That(progression.DescribeChoice(new UpgradeChoice(power, 1)).Description, Is.EqualTo("+15% → +30%"));
            var choices = progression.Choices; var selected = progression.SelectedChoiceIndex;
            foreach (var choice in choices) progression.DescribeChoice(choice);
            Assert.That(progression.Choices, Is.SameAs(choices)); Assert.That(progression.SelectedChoiceIndex, Is.EqualTo(selected));
            Assert.That(progression.PendingLevelUps, Is.EqualTo(29));
        }
        [UnityTest] public IEnumerator NativeCaptureSelectionCardsInKoreanEnglishAndSixEvolutionLayout()
        {
            if (Application.isBatchMode) Assert.Ignore("Controlled native OnGUI capture requires a graphics window.");
            BalanceTestSession.Begin(0); yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.DismissStageIntro();
            var progression = controller.PlayerProgression;
            var catalog = (UpgradeDefinition[])typeof(PlayerProgression).GetField("upgradeCatalog", Private).GetValue(progression);
            var recipes = (EvolutionDefinition[])typeof(PlayerProgression).GetField("evolutionCatalog", Private).GetValue(progression);
            var sample = new[] { new UpgradeChoice(catalog.Single(d => d.Id.Value == "weapon.sword"), 1),
                new UpgradeChoice(catalog.Single(d => d.Id.Value == "weapon.bow"), 2),
                new UpgradeChoice(catalog.Single(d => d.Id.Value == "passive.attack_power"), 1) };
            var six = recipes.Where(e => e.EvolvedWeapon.Category == LoadoutCategory.Weapon).Take(6).Select(e => new UpgradeChoice(e)).ToArray();
            var branches = recipes.Where(e=>e.EvolvedWeapon.Category==LoadoutCategory.Weapon)
                .OrderByDescending(e=>e.EvolvedWeapon.Id.Value=="weapon.jujakung" || e.EvolvedWeapon.Id.Value=="weapon.bow.evolved")
                .Take(8).Select(e=>new UpgradeChoice(e)).ToArray();
            Assert.AreEqual(8,branches.Length);
            Directory.CreateDirectory("Reports");
            foreach (var size in new[] { new Vector2Int(1280,720), new Vector2Int(960,540) })
            {
                SetCaptureResolution(size.x, size.y); for (var i = 0; i < 8; i++) yield return null;
                Assert.That(Screen.width, Is.EqualTo(size.x)); Assert.That(Screen.height, Is.EqualTo(size.y));
                foreach (var entry in new[] { ("Normal", sample), ("Evolution", six), ("Branches", branches) })
                {
                    typeof(PlayerProgression).GetField("choices", Private).SetValue(progression, entry.Item2);
                    UpgradeCardView.ResetReviewMetrics(); yield return null; yield return new WaitForEndOfFrame();
                    Assert.That(UpgradeCardView.TextOverflowCount, Is.Zero, UpgradeCardView.LastOverflowText);
                    var texture = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes("Reports/Choice_Cards_" + entry.Item1 + "_" + size.x + ".png", texture.EncodeToPNG()); Object.Destroy(texture);
                }
            }
            new PrototypeSettingsService(ProfileSaveService.CreateDefault()).SetLanguage(1);
            BalanceTestSession.Begin(0); yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.DismissStageIntro(); progression = controller.PlayerProgression;
            SetCaptureResolution(960, 540); for (var i = 0; i < 8; i++) yield return null;
            catalog = (UpgradeDefinition[])typeof(PlayerProgression).GetField("upgradeCatalog", Private).GetValue(progression);
            sample = new[] { new UpgradeChoice(catalog.Single(d => d.Id.Value == "weapon.sword"), 1),
                new UpgradeChoice(catalog.Single(d => d.Id.Value == "weapon.bow"), 2),
                new UpgradeChoice(catalog.Single(d => d.Id.Value == "passive.attack_power"), 1) };
            typeof(PlayerProgression).GetField("choices", Private).SetValue(progression, sample);
            UpgradeCardView.ResetReviewMetrics(); yield return null; yield return new WaitForEndOfFrame();
            Assert.That(UpgradeCardView.TextOverflowCount, Is.Zero, UpgradeCardView.LastOverflowText);
            var englishTexture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes("Reports/Choice_Cards_English_960.png", englishTexture.EncodeToPNG()); Object.Destroy(englishTexture);
            new PrototypeSettingsService(ProfileSaveService.CreateDefault()).SetLanguage(0);
        }
        private static void SetCaptureResolution(int width, int height)
        {
#if UNITY_EDITOR
            var assembly = typeof(UnityEditor.Editor).Assembly;
            var sizesType = assembly.GetType("UnityEditor.GameViewSizes");
            var singleton = typeof(UnityEditor.ScriptableSingleton<>).MakeGenericType(sizesType);
            var sizes = singleton.GetProperty("instance").GetValue(null);
            var groupType = assembly.GetType("UnityEditor.GameViewSizeGroupType");
            var group = sizesType.GetMethod("GetGroup").Invoke(sizes, new[] { System.Enum.Parse(groupType, "Standalone") });
            var sizeType = assembly.GetType("UnityEditor.GameViewSize");
            var kindType = assembly.GetType("UnityEditor.GameViewSizeType");
            var fixedSize = System.Activator.CreateInstance(sizeType, System.Enum.Parse(kindType, "FixedResolution"), width, height, "Choice QA " + width);
            group.GetType().GetMethod("AddCustomSize").Invoke(group, new[] { fixedSize });
            var builtIn = (int)group.GetType().GetMethod("GetBuiltinCount").Invoke(group, null);
            var custom = (int)group.GetType().GetMethod("GetCustomCount").Invoke(group, null);
            var viewType = assembly.GetType("UnityEditor.GameView");
            var view = UnityEditor.EditorWindow.GetWindow(viewType);
            viewType.GetProperty("selectedSizeIndex", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(view, builtIn + custom - 1);
            view.Repaint();
#else
            Screen.SetResolution(width, height, false);
#endif
        }
    }
}
