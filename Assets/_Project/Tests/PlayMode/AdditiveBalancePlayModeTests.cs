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
    public sealed class AdditiveBalancePlayModeTests
    {
        private GameObject owner;
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (owner != null) Object.Destroy(owner);
            Time.timeScale = 1f;
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Frontend_Prototype");
        }

        [UnityTest] public IEnumerator LevelUpChoicesUpgradeMatchlockAndMoveSpeedThenEvolveAndHitFiveEnemies()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Sandbox_Combat");
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            controller.SetPaused(true); controller.enabled = false;
            var stage = (PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controller);
            var recipe = stage.EvolutionPool.Single(r => r.SourceWeapon.Id.Value == "weapon.matchlock");
            var data = recipe.SourceWeapon; var passive = recipe.RequiredPassive;
            owner = new GameObject("Additive balance integration"); owner.transform.position = new Vector3(10000f, 10000f, 0f);
            var motor = owner.AddComponent<PlayerMotor>(); motor.enabled = false;
            owner.GetComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var health = owner.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 100f);
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(data, new WeaponData[0], new[] { recipe });
            owner.GetComponent<MatchlockWeapon>().enabled = false;
            var progression = owner.AddComponent<PlayerProgression>();
            progression.Initialize(motor, arsenal, health, new ExperienceCurve(new[] { 10 }), data,
                new WeaponData[0], new[] { passive }, new[] { recipe });
            for (var level = 2; level <= 5; level++)
            {
                progression.AddExperience(progression.RequiredExperience);
                progression.Choose(System.Array.FindIndex(progression.Choices, c => !c.IsEvolution && c.Definition.Id == data.Id));
                var gun = owner.GetComponent<MatchlockWeapon>();
                Assert.That(gun.Damage, Is.EqualTo(72f * (1f + (level - 1) * .1f)).Within(.001f));
                Assert.That(gun.TargetCount, Is.EqualTo(level));
            }
            for (var level = 1; level <= 3; level++)
            {
                progression.AddExperience(progression.RequiredExperience);
                progression.Choose(System.Array.FindIndex(progression.Choices, c => !c.IsEvolution && c.Definition.Id == passive.Id));
                Assert.That(motor.MoveSpeed, Is.EqualTo(5f * (1f + level * .1f)).Within(.001f));
            }
            progression.AddExperience(progression.RequiredExperience);
            Assert.That(progression.Choices[0].IsEvolution, Is.True); progression.Choose(0);
            var evolved = owner.GetComponents<MatchlockWeapon>().Single(gun => gun.TelemetryId == recipe.EvolvedWeapon.Id.Value);
            evolved.enabled = false;
            Assert.That(evolved.TargetCount, Is.EqualTo(5)); Assert.That(evolved.Range, Is.EqualTo(11f));
            var enemies = new Health[6];
            for (var i = 0; i < enemies.Length; i++)
            {
                var target = new GameObject("Penetration enemy " + i); target.transform.SetParent(owner.transform, false);
                target.transform.localPosition = Vector3.right * (i + 1);
                target.AddComponent<CircleCollider2D>().radius = .1f;
                enemies[i] = target.AddComponent<Health>(); enemies[i].Initialize(CombatTeam.Enemy, 1000f);
            }
            Physics2D.SyncTransforms(); Assert.That(evolved.FireImmediate(), Is.SameAs(enemies[0]));
            for (var i = 0; i < enemies.Length; i++)
                Assert.That(enemies[i].CurrentHealth, Is.EqualTo(i < 5 ? 890f : 1000f).Within(.001f));
            yield return null;
        }
    }
}
