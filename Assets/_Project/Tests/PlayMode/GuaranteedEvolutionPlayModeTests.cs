using System.Collections;
using System.Linq;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class GuaranteedEvolutionPlayModeTests
    {
        private GameObject owner;
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (owner != null) Object.Destroy(owner);
            Time.timeScale = 1f;
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Frontend_Prototype");
        }
        [UnityTest] public IEnumerator FifthWeaponUpgradeOffersEvolutionImmediatelyOnceThenDeclinedEvolutionRemainsInRandomPool()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Sandbox_Combat");
            var controller = Object.FindFirstObjectByType<Joseon.Gameplay.Prototype.CombatPrototypeController>();
            controller.SetPaused(true); controller.enabled = false;
            var stage = (PrototypeStageData)typeof(Joseon.Gameplay.Prototype.CombatPrototypeController)
                .GetField("stageData", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(controller);
            owner = new GameObject("Guaranteed Evolution Player");
            var recipe = stage.EvolutionPool.Single(r => r.EvolvedWeapon.Id.Value == "weapon.sword.evolved");
            var sword = recipe.SourceWeapon; var passive = recipe.RequiredPassive;
            var motor = owner.AddComponent<PlayerMotor>(); motor.enabled = false;
            var health = owner.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 100f);
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(sword, new WeaponData[0], new[] { recipe });
            foreach (var component in owner.GetComponents<MonoBehaviour>()) if (component is IWeaponRuntime) component.enabled = false;
            var progression = owner.AddComponent<PlayerProgression>();
            progression.Initialize(motor, arsenal, health, new ExperienceCurve(new[] { 10, 10, 10, 10 }), sword, new WeaponData[0], new[] { passive }, new[] { recipe });
            for (var level = 2; level <= 4; level++) { progression.Loadout.TryApply(sword.ToUpgradeDefinition(), out _); arsenal.AcquireOrUpgrade(sword.Id, false); }
            for (var level = 1; level <= 3; level++) progression.Loadout.TryApply(passive.ToUpgradeDefinition(), out _);
            for (var level = 1; level <= recipe.AdditionalRequiredPassiveLevel; level++) progression.Loadout.TryApply(recipe.AdditionalRequiredPassive.ToUpgradeDefinition(), out _);
            progression.AddExperience(20);
            Assert.That(progression.PendingLevelUps, Is.EqualTo(2));
            Assert.That(progression.Choices.Any(c => c.IsEvolution), Is.False);
            progression.Choose(System.Array.FindIndex(progression.Choices, c => c.Definition.Id == sword.Id));
            Assert.That(progression.Loadout.GetLevel(sword.Id), Is.EqualTo(5));
            Assert.That(progression.PendingLevelUps, Is.EqualTo(1));
            Assert.That(progression.Choices[0].IsEvolution, Is.True, "The immediately next queued selection must contain the evolution.");
            Assert.That(Time.timeScale, Is.Zero);
            progression.Choose(System.Array.FindIndex(progression.Choices, c => !c.IsEvolution));
            progression.AddExperience(progression.RequiredExperience);
            Assert.That(progression.Loadout.WasEvolutionGuaranteed(recipe.Id), Is.True);
            Assert.That(progression.Choices.Any(c => c.IsEvolution), Is.True, "This small pool still includes evolution naturally, but no longer forces its position.");
            progression.Choose(System.Array.FindIndex(progression.Choices, c => c.IsEvolution));
            Assert.That(progression.Loadout.GetLevel(sword.Id), Is.Zero);
            Assert.That(progression.Loadout.GetLevel(recipe.EvolvedWeapon.Id), Is.EqualTo(1));
            Assert.That(progression.Loadout.Weapons.Count, Is.EqualTo(1));
            Assert.That(arsenal.HasWeapon(recipe.EvolvedWeapon.Id), Is.True);
            yield return null;
        }
    }
}
