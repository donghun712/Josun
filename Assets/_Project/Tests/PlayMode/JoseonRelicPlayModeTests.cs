using System.Collections;
using System.Linq;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class JoseonRelicPlayModeTests
    {
        private GameObject owner, enemy;
        [SetUp] public void Setup()
        {
            BalanceTestSession.End(); Time.timeScale = 1;
            owner = new GameObject("Relic QA player"); owner.transform.position = new Vector3(11000, 11000);
            owner.AddComponent<PlayerFacing>(); owner.AddComponent<Health>().Initialize(CombatTeam.Player, 100);
            enemy = new GameObject("Relic QA target"); enemy.transform.position = owner.transform.position + Vector3.right * 2;
            enemy.AddComponent<Health>().Initialize(CombatTeam.Enemy, 10000);
            enemy.AddComponent<CircleCollider2D>().radius = .15f;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        { Time.timeScale = 1; Object.Destroy(owner); Object.Destroy(enemy); yield return null; BalanceTestSession.End(); }
        [UnityTest] public IEnumerator RocketTravelsHitsOncePausesAndPoolIsBounded()
        {
            var data = BalanceTestSession.Stage.WeaponPool.Single(w => w.Id.Value == "weapon.singijeon");
            var weapon = owner.AddComponent<JoseonRelicWeapon>(); weapon.Initialize(data); weapon.enabled = false;
            Physics2D.SyncTransforms(); weapon.Advance(.02f);
            Assert.That(enemy.GetComponent<Health>().CurrentHealth, Is.EqualTo(10000), "Travel must precede impact.");
            var active = weapon.ActiveEffects; weapon.Advance(0); Assert.That(weapon.ActiveEffects, Is.EqualTo(active));
            for (var i = 0; i < 40; i++) weapon.Advance(.02f);
            Assert.That(enemy.GetComponent<Health>().CurrentHealth, Is.EqualTo(10000 - data.Damage).Within(.01f));
            Assert.That(weapon.Impacts, Is.EqualTo(1));
            for (var i = 0; i < 100; i++) weapon.FireImmediate(); Assert.That(weapon.ActiveEffects, Is.EqualTo(JoseonRelicWeapon.Capacity));
            weapon.CancelAllEffects(); Assert.That(weapon.ActiveEffects, Is.Zero);
            yield return null;
        }
        [UnityTest] public IEnumerator SealDelaysDamageAndBossSlowIsCapped()
        {
            var actor = enemy.AddComponent<EnemyActor>();
            actor.Initialize(owner.transform, BalanceTestSession.Stage.Infantry, 100, 1, 1, 1, true, false, null); actor.enabled = false;
            var data = BalanceTestSession.Stage.EvolutionPool.Single(r => r.EvolvedWeapon.Id.Value == "weapon.eobo.evolved").EvolvedWeapon;
            var health = enemy.GetComponent<Health>(); var original = health.CurrentHealth;
            var weapon = owner.AddComponent<JoseonRelicWeapon>(); weapon.Initialize(data); weapon.enabled = false;
            Physics2D.SyncTransforms(); weapon.Advance(.3f); Assert.That(health.CurrentHealth, Is.EqualTo(original));
            weapon.Advance(.36f); Assert.That(health.CurrentHealth, Is.EqualTo(original - data.Damage).Within(.01f));
            Assert.That(actor.SlowMultiplier, Is.EqualTo(.85f).Within(.001f));
            weapon.Advance(.2f); Assert.That(health.CurrentHealth, Is.EqualTo(original - data.Damage).Within(.01f));
            yield return null;
        }
        [UnityTest] public IEnumerator MapaeCarriesAcrossAcquisitionAndEvolutionWithoutChangingReach()
        {
            var stage = BalanceTestSession.Stage;
            var data = stage.WeaponPool.Single(w => w.Id.Value == "weapon.singijeon");
            var recipe = stage.EvolutionPool.Single(r => r.SourceWeapon.Id == data.Id);
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(data, stage.WeaponPool, stage.EvolutionPool);
            arsenal.MultiplyAllProjectileSpeed(1.3f);
            var initial = owner.GetComponent<JoseonRelicWeapon>(); Assert.That(initial.ProjectileSpeed, Is.EqualTo(data.ProjectileSpeed * 1.3f));
            for (var i = 0; i < 4; i++) arsenal.AcquireOrUpgrade(data.Id, false);
            Assert.That(arsenal.Evolve(data.Id, recipe.EvolvedWeapon.Id), Is.True); yield return null;
            var evolved = owner.GetComponent<JoseonRelicWeapon>();
            Assert.That(evolved.ProjectileSpeed, Is.EqualTo(recipe.EvolvedWeapon.ProjectileSpeed * 1.3f));
            Assert.That(evolved.Range, Is.EqualTo(recipe.EvolvedWeapon.Range));
        }
        [UnityTest] public IEnumerator RealTimePauseFreezesRegenerationAndWeaponEffects()
        {
            var hp = owner.GetComponent<Health>(); hp.AddRegeneration(1); hp.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 40, "qa"));
            var data = BalanceTestSession.Stage.WeaponPool.Single(w => w.Id.Value == "weapon.eobo");
            var weapon = owner.AddComponent<JoseonRelicWeapon>(); weapon.Initialize(data);
            Time.timeScale = 0; var before = hp.CurrentHealth; yield return new WaitForSecondsRealtime(.1f);
            Assert.That(hp.CurrentHealth, Is.EqualTo(before)); Assert.That(weapon.Impacts, Is.Zero);
        }
        [UnityTest] public IEnumerator DestroyedEffectRootBeforeOwnerIsSafeDuringSceneExit()
        {
            var data = BalanceTestSession.Stage.WeaponPool.Single(w => w.Id.Value == "weapon.singijeon");
            var weapon = owner.AddComponent<JoseonRelicWeapon>(); weapon.Initialize(data); weapon.enabled = false; weapon.FireImmediate();
            var root = (GameObject)typeof(JoseonRelicWeapon).GetField("root", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(weapon);
            Object.Destroy(root); yield return null;
            weapon.CancelAllEffects(); Object.Destroy(owner); yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
