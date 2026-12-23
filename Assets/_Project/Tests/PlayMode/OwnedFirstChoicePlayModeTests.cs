using System.Collections;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Joseon.Core.Tests
{
    public sealed class OwnedFirstChoicePlayModeTests
    {
        private GameObject owner;
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (owner != null) Object.Destroy(owner); Time.timeScale = 1f;
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Frontend_Prototype");
        }
        [UnityTest] public IEnumerator QueuedSelectionsAcceptAnyWeightedCardThenGuaranteeNewlyReadyEvolution()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Sandbox_Combat");
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true); controller.enabled = false;
            var stage = (PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controller);
            var recipe = stage.EvolutionPool.Single(r => r.EvolvedWeapon.Id.Value == "weapon.sword.evolved"); var sword = recipe.SourceWeapon;
            owner = new GameObject("Owned first card integration"); var motor = owner.AddComponent<PlayerMotor>(); motor.enabled = false;
            var health = owner.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 100f);
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(sword, stage.WeaponPool, new[] { recipe });
            foreach (var component in owner.GetComponents<MonoBehaviour>()) if (component is IWeaponRuntime) component.enabled = false;
            var progression = owner.AddComponent<PlayerProgression>();
            progression.Initialize(motor, arsenal, health, new ExperienceCurve(new[] { 10, 10, 10, 10 }), sword, stage.WeaponPool, stage.PassivePool, new[] { recipe });
            // The first slot is random; selecting a valid owned card is optional.
            progression.AddExperience(30); Assert.That(progression.PendingLevelUps, Is.EqualTo(3));
            for (var i = 0; i < 3; i++)
            {
                Assert.That(progression.Choices.All(c => progression.Loadout.CanApply(c.Definition)), Is.True);
                var index = System.Array.FindIndex(progression.Choices, c => c.Definition.Id == sword.Id);
                progression.Choose(index < 0 ? 0 : index);
            }
            while (progression.Loadout.GetLevel(recipe.RequiredPassive.Id) < 3)
                Assert.That(progression.Loadout.TryApply(recipe.RequiredPassive.ToUpgradeDefinition(), out _), Is.True);
            while (progression.Loadout.GetLevel(sword.Id) < 5)
                Assert.That(progression.Loadout.TryApply(sword.ToUpgradeDefinition(), out _), Is.True);
            while (progression.Loadout.GetLevel(recipe.AdditionalRequiredPassive.Id) < recipe.AdditionalRequiredPassiveLevel)
                Assert.That(progression.Loadout.TryApply(recipe.AdditionalRequiredPassive.ToUpgradeDefinition(), out _), Is.True);
            Assert.That(progression.Loadout.GetLevel(sword.Id), Is.EqualTo(5));
            progression.AddExperience(progression.RequiredExperience);
            Assert.That(progression.Choices[0].IsEvolution, Is.True); Assert.That(progression.Choices[0].Evolution.Id, Is.EqualTo(recipe.Id));
        }
    }
}
