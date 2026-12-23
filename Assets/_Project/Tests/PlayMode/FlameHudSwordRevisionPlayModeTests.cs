using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class FlameHudSwordRevisionPlayModeTests
    {
        private string previousPath, fixturePath;
        private byte[] profileBytes;
        private GameObject flameFixture;
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        [SetUp] public void IsolateSave()
        {
            BalanceTestSession.End();
            previousPath = ProfileSaveService.EditorTestSavePath;
            fixturePath = Path.Combine(Path.GetTempPath(), "JoseonFlameHudQA", System.Guid.NewGuid().ToString("N"), "profile.json");
            ProfileSaveService.EditorTestSavePath = fixturePath;
            ProfileSaveService.CreateDefault().Save(new ProfileSaveData());
            profileBytes = File.ReadAllBytes(fixturePath);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (flameFixture != null) Object.Destroy(flameFixture);
            Time.timeScale = 1; BalanceTestSession.End();
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            Assert.That(File.ReadAllBytes(fixturePath), Is.EqualTo(profileBytes));
            ProfileSaveService.EditorTestSavePath = previousPath;
        }

        private static IEnumerator StartNavalTest()
        {
            BalanceTestSession.Begin(0, true); Time.timeScale = 1;
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
        }
        private static void PrepareEvolution(PlayerProgression p)
        {
            foreach (var passive in BalanceTestSession.Stage.PassivePool)
                while (p.Loadout.GetLevel(passive.Id) < 3) Assert.That(p.Loadout.TryApply(passive.ToUpgradeDefinition(), out _), Is.True);
            typeof(PlayerProgression).GetMethod("PopulateChoicesOrApplyFallback", Private).Invoke(p, null);
            Assert.That(p.Choices[0].IsEvolution, Is.True);
            Assert.That(p.Choices[0].Evolution.Id.Value, Is.EqualTo(NavalEvolutionRules.EvolutionId));
        }

        [UnityTest] public IEnumerator RefitWithQueuedChoicesHasSafeTransientUiAndResumesSelectionWithoutLosingLevels()
        {
            yield return StartNavalTest();
            var c = Object.FindFirstObjectByType<CombatPrototypeController>(); var p = c.PlayerProgression;
            PrepareEvolution(p); var pending = p.PendingLevelUps; var level = p.Level;
            p.Choose(0);
            Assert.That(p.IsNavalRefitting, Is.True);
            Assert.That(p.IsSelecting, Is.True);
            Assert.That(p.Choices, Is.Null);
            Assert.That(p.HasSelectableChoices, Is.False);
            Assert.That(p.PendingLevelUps, Is.EqualTo(pending - 1));
            Assert.That(Time.timeScale, Is.Zero);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(p.IsNavalRefitting, Is.False);
            Assert.That(p.IsSelecting, Is.True);
            Assert.That(p.HasSelectableChoices, Is.True);
            Assert.That(p.Choices, Is.Not.Empty);
            Assert.That(p.Level, Is.EqualTo(level));
            Assert.That(p.PendingLevelUps, Is.EqualTo(pending - 1));
            Assert.That(c.StageElapsedSeconds, Is.Zero);
            Assert.That(p.GetComponent<PlayerArsenal>().HasWeapon(BalanceTestSession.Stage.ShipInnateWeapon.Id), Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest] public IEnumerator RefitOnFinalQueuedChoiceResumesCombatAndDoesNotLeaveAnEmptySelectionOpen()
        {
            yield return StartNavalTest();
            var c = Object.FindFirstObjectByType<CombatPrototypeController>(); var p = c.PlayerProgression;
            var xp = (ExperienceProgression)typeof(PlayerProgression).GetField("progression", Private).GetValue(p);
            while (xp.PendingLevelUps > 1) xp.TryConsumePendingLevelUp();
            PrepareEvolution(p); p.Choose(0);
            Assert.That(p.PendingLevelUps, Is.Zero);
            Assert.That(p.IsNavalRefitting, Is.True); Assert.That(p.HasSelectableChoices, Is.False);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(p.IsNavalRefitting, Is.False);
            Assert.That(p.IsSelecting, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(p.GetComponents<NavalWeapon>().Count(w => w.TelemetryId == "weapon.naval.flame"), Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest] public IEnumerator ActualFlameUpdateBreathesWithoutEnemiesAndFreezesDuringPause()
        {
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            Time.timeScale = 1;
            flameFixture = new GameObject("No-target flame runtime fixture");
            flameFixture.transform.position = new Vector3(10000, 10000, 0);
            flameFixture.AddComponent<SpriteRenderer>();
            flameFixture.AddComponent<Health>().Initialize(CombatTeam.Player, 250);
            var ship = flameFixture.AddComponent<NavalShipVisual>(); ship.Configure(); ship.SetTurtle();
            var fire = flameFixture.AddComponent<NavalWeapon>(); fire.Initialize(BalanceTestSession.StageFor(true).ShipInnateWeapon);
            yield return null; yield return null;
            Assert.That(fire.IsFlaming, Is.True);
            Assert.That(fire.FlameTicks, Is.GreaterThanOrEqualTo(1));
            Time.timeScale = 0; var ticks = fire.FlameTicks;
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(fire.IsFlaming, Is.True);
            Assert.That(fire.FlameTicks, Is.EqualTo(ticks));
            Time.timeScale = 1; yield return new WaitForSeconds(.3f);
            Assert.That(fire.FlameTicks, Is.GreaterThan(ticks));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
