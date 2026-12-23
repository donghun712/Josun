using System.Collections;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Joseon.Core.Tests
{
    public sealed class FusionRevisionPlayModeTests
    {
        private GameObject owner;
        private EnemyData enemyData;
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (owner != null) Object.Destroy(owner);
            if (enemyData != null) Object.Destroy(enemyData);
            Time.timeScale = 1f;
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Frontend_Prototype");
        }
        private static PrototypeStageData Stage()
        {
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true); controller.enabled = false;
            return (PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controller);
        }
        private static void Choose(PlayerProgression progression, string id)
        {
            progression.AddExperience(progression.RequiredExperience);
            var index = System.Array.FindIndex(progression.Choices, c => !c.IsEvolution && c.Definition.Id.Value == id);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), id); progression.Choose(index);
        }
        [UnityTest] public IEnumerator RealSelectionFusesBowConsumesFireAndLeavesDamagingStationaryTrails()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Sandbox_Combat"); var stage = Stage();
            var fusion = stage.EvolutionPool.Single(r => r.Id.Value == "evolution.jujakung");
            var ordinary = stage.EvolutionPool.Single(r => r.Id.Value == "evolution.bow.attack_speed");
            owner = new GameObject("Fusion integration"); owner.transform.position = new Vector3(10000, 10000, 0);
            var motor = owner.AddComponent<PlayerMotor>(); motor.enabled = false; owner.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            owner.GetComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var health = owner.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 100f);
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(fusion.SourceWeapon, new[] { fusion.ConsumedWeapon }, new[] { ordinary, fusion });
            owner.GetComponent<BowProjectileWeapon>().enabled = false;
            var progression = owner.AddComponent<PlayerProgression>();
            progression.Initialize(motor, arsenal, health, new ExperienceCurve(new[] { 10 }), fusion.SourceWeapon, new[] { fusion.ConsumedWeapon },
                new[] { fusion.RequiredPassive }, new[] { ordinary, fusion });
            // At most three catalog entries; each requested ordinary choice is guaranteed to be among them.
            for (var i = 0; i < 4; i++) Choose(progression, fusion.SourceWeapon.Id.Value);
            for (var i = 0; i < 5; i++) Choose(progression, fusion.ConsumedWeapon.Id.Value);
            var fire = owner.GetComponent<AreaWeapon>(); fire.enabled = false; var existingArea = fire.FireImmediate();
            for (var i = 0; i < 3; i++) Choose(progression, fusion.RequiredPassive.Id.Value);
            progression.AddExperience(progression.RequiredExperience);
            Assert.That(progression.Choices.Any(c => c.IsEvolution && c.Evolution.Id == ordinary.Id), Is.True);
            progression.Choose(System.Array.FindIndex(progression.Choices, c => c.IsEvolution && c.Evolution.Id == fusion.Id));
            Assert.That(progression.Loadout.GetLevel(fusion.ConsumedWeapon.Id), Is.Zero);
            Assert.That(progression.Loadout.Weapons.Count, Is.EqualTo(1)); Assert.That(existingArea.IsActiveEffect, Is.False);
            Assert.That(arsenal.HasWeapon(fusion.ConsumedWeapon.Id), Is.False);
            var bow = owner.GetComponents<BowProjectileWeapon>().Single(w => w.TelemetryId == "weapon.jujakung"); bow.enabled = false;
            Assert.That(bow.Cooldown, Is.EqualTo(.84f / 1.3f).Within(.001f));
            Assert.That(bow.AttackInterval, Is.EqualTo(2f * (.42f / 1.3f + .12f)).Within(.001f));
            // Exercise the real post-fusion level-up screen, not just the filter in isolation.
            progression.AddExperience(progression.RequiredExperience);
            Assert.That(progression.Choices.All(c => c.Definition.Id != fusion.SourceWeapon.Id && c.Definition.Id != fusion.ConsumedWeapon.Id), Is.True);
            Assert.That(progression.Choices.Length, Is.EqualTo(1));
            progression.Choose(0);
            Assert.That(arsenal.AcquireOrUpgrade(fusion.SourceWeapon.Id, true), Is.False);
            Assert.That(arsenal.AcquireOrUpgrade(fusion.ConsumedWeapon.Id, true), Is.False);
            Assert.That(bow.ProjectileCount, Is.EqualTo(3)); Assert.That(bow.FireTrailDuration, Is.EqualTo(1.5f)); var arrow = bow.Fire();
            var targets = new Health[3];
            for (var i = 0; i < targets.Length; i++)
            {
                var actor = new GameObject("Fire path enemy " + i); actor.transform.SetParent(owner.transform, false);
                actor.transform.localPosition = Vector3.right * (i == 2 ? 9f : i + 2f);
                actor.AddComponent<CircleCollider2D>().radius = .08f; targets[i] = actor.AddComponent<Health>(); targets[i].Initialize(CombatTeam.Enemy, 1000f);
            }
            // The returned shot is the -10 degree edge of the three-arrow fan; use the central shot.
            var center = arrow.transform.parent.GetComponentsInChildren<ArrowProjectile>().Single(a => Mathf.Abs(a.transform.right.y) < .001f);
            Physics2D.SyncTransforms(); center.Advance(.8f);
            Assert.That(targets[0].CurrentHealth, Is.EqualTo(966f)); Assert.That(targets[1].CurrentHealth, Is.EqualTo(966f)); Assert.That(targets[2].CurrentHealth, Is.EqualTo(1000f));
            var trail = Object.FindObjectsByType<FireTrailField>(FindObjectsSortMode.None).Single(t => t.Start.x == 10000f &&
                Mathf.Abs(t.End.y - t.Start.y) < .001f && Vector2.Distance(t.Start, t.End) > 1f);
            var end = trail.End; owner.transform.position += Vector3.up * 3f;
            for (var i = 0; i < targets.Length; i++) targets[i].transform.position = new Vector3(10000f + (i == 2 ? 9f : i + 2f), 10000f, 0f);
            Physics2D.SyncTransforms(); trail.Advance(.1f);
            Assert.That(trail.End, Is.EqualTo(end)); Assert.That(targets[0].CurrentHealth, Is.EqualTo(954f));
            Time.timeScale = 0f; var pulses = trail.DamagePulses; yield return null; yield return null;
            Assert.That(trail.DamagePulses, Is.EqualTo(pulses));
            bow.CancelAllShots(); typeof(BowProjectileWeapon).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(bow, null);
            Assert.That(bow.ActiveFireTrails, Is.Zero); Assert.That(bow.ActiveProjectiles, Is.Zero);
        }

        [UnityTest] public IEnumerator EvolvedSpearPushesFixedDistanceAndRespectsArenaBoundary()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Sandbox_Combat"); var stage = Stage();
            var data = stage.EvolutionPool.Single(r => r.SourceWeapon.Id.Value == "weapon.spear").EvolvedWeapon;
            owner = new GameObject("Knockback owner"); owner.transform.position = new Vector3(10000, 10000, 0);
            owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right); owner.AddComponent<Health>().Initialize(CombatTeam.Player, 1000f);
            var spear = owner.AddComponent<LinearMeleeWeapon>(); spear.Initialize(data.Damage, data.Cooldown, data.Range, data.SecondarySize);
            spear.SetKnockback(data.KnockbackDistance); spear.enabled = false;
            var actor = new GameObject("Knockback enemy"); actor.transform.SetParent(owner.transform, false); actor.transform.localPosition = Vector3.right;
            actor.AddComponent<CircleCollider2D>().radius = .1f; var body = actor.AddComponent<Rigidbody2D>(); body.bodyType = RigidbodyType2D.Kinematic;
            var enemy = actor.AddComponent<EnemyActor>(); enemyData = ScriptableObject.CreateInstance<EnemyData>();
            typeof(Joseon.Core.Content.ContentDefinition).GetField("id", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(enemyData, "enemy.qa.knockback");
            enemy.Initialize(owner.transform, enemyData, 100f, 0f, 0f, 1f, false, false, null);
            enemy.SetArenaBounds(new Rect(9999f, 9999f, 3f, 2f)); Physics2D.SyncTransforms(); spear.Attack();
            Assert.That(enemy.KnockbackRemaining, Is.EqualTo(1.5f));
            Time.timeScale = 0f; yield return null; Assert.That(enemy.KnockbackRemaining, Is.EqualTo(1.5f));
            Time.timeScale = 1f;
            yield return new WaitForFixedUpdate(); yield return new WaitForSeconds(.24f);
            Assert.That(enemy.KnockbackRemaining, Is.Zero); Assert.That(body.position.x, Is.EqualTo(10002f).Within(.02f), "Boundary must stop the intended 1.5-unit push.");
        }
    }
}
