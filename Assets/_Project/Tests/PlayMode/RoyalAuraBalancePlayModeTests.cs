using System.Collections;
using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class RoyalAuraBalancePlayModeTests
    {
        private GameObject owner, target;
        private static PrototypeStageData Stage => BalanceTestSession.Stage;
        private static WeaponData Robe => Stage.WeaponPool.Single(w => w.Id.Value == "weapon.gonryongpo");
        private static WeaponEvolutionData Recipe => Stage.EvolutionPool.Single(r => r.EvolvedWeapon.Id.Value == "weapon.gonryongpo.evolved");

        [SetUp] public void Setup()
        {
            BalanceTestSession.End(); Time.timeScale = 1;
            owner = new GameObject("Royal aura QA owner"); owner.transform.position = new Vector3(10000, 10000);
            owner.AddComponent<Health>().Initialize(CombatTeam.Player, 100);
            owner.AddComponent<CircleCollider2D>().radius = .45f;
            target = new GameObject("Royal aura QA enemy"); target.transform.position = owner.transform.position;
            target.AddComponent<Health>().Initialize(CombatTeam.Enemy, 10000);
            target.AddComponent<CircleCollider2D>().radius = .1f;
            target.AddComponent<BoxCollider2D>().size = Vector2.one * .1f;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        { Time.timeScale = 1; Object.Destroy(owner); Object.Destroy(target); yield return null; BalanceTestSession.End(); }

        [UnityTest] public IEnumerator AuraTicksPauseFollowAndDeathRespectPlayerLifecycle()
        {
            var aura = owner.AddComponent<RoyalAuraWeapon>(); aura.Initialize(Robe);
            Physics2D.SyncTransforms(); yield return null;
            Assert.That(aura.DamagePulses, Is.EqualTo(1));
            Assert.That(target.GetComponent<Health>().CurrentHealth, Is.EqualTo(10000 - Robe.Damage));
            Time.timeScale = 0; var pulses = aura.DamagePulses;
            yield return new WaitForSecondsRealtime(.08f);
            Assert.That(aura.DamagePulses, Is.EqualTo(pulses));
            owner.transform.position += Vector3.right * 10; owner.transform.localScale = Vector3.one * 2;
            yield return null;
            Assert.That(aura.VisualRoot.transform.position, Is.EqualTo(owner.transform.position));
            Assert.That(aura.VisualRoot.transform.lossyScale.x, Is.EqualTo(1).Within(.001f));
            Assert.That(owner.GetComponent<CircleCollider2D>().radius, Is.EqualTo(.45f));
            owner.GetComponent<Health>().TakeEnvironmentalDamage(1000, "test.aura.death");
            yield return null; Assert.That(aura.VisualRoot.activeSelf, Is.False);
        }

        [UnityTest] public IEnumerator EvolutionReplacesAuraWithoutDuplicateTicksAndRetainsGlobalBonuses()
        {
            // Start with the existing weapon runtime disabled to isolate aura damage.
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(Stage.StartingWeapon, Stage.WeaponPool, Stage.EvolutionPool);
            foreach (var weapon in owner.GetComponents<MonoBehaviour>().Where(w => w is IWeaponRuntime)) weapon.enabled = false;
            arsenal.MultiplyAllDamage(1.4f);
            Assert.That(arsenal.AcquireOrUpgrade(Robe.Id, true), Is.True);
            for (var i = 0; i < 4; i++) Assert.That(arsenal.AcquireOrUpgrade(Robe.Id, false), Is.True);
            var source = owner.GetComponent<RoyalAuraWeapon>();
            Assert.That(source.Damage, Is.EqualTo(Robe.Damage * 1.4f * 1.4f).Within(.001f));
            Assert.That(arsenal.Evolve(Robe.Id, Recipe.EvolvedWeapon.Id), Is.True);
            Assert.That(source.enabled, Is.False); Assert.That(source.VisualRoot.activeSelf, Is.False);
            Assert.That(arsenal.AcquireOrUpgrade(Robe.Id, true), Is.False);
            Physics2D.SyncTransforms(); yield return null;
            var evolved = owner.GetComponents<RoyalAuraWeapon>(); Assert.That(evolved.Length, Is.EqualTo(1));
            Assert.That(evolved[0].TelemetryId, Is.EqualTo("weapon.gonryongpo.evolved"));
            Assert.That(evolved[0].Damage, Is.EqualTo(Recipe.EvolvedWeapon.Damage * 1.4f).Within(.001f));
            Assert.That(target.GetComponent<Health>().CurrentHealth, Is.EqualTo(10000 - evolved[0].Damage).Within(.001f));
            Assert.That(evolved[0].VisualRoot.GetComponentsInChildren<SpriteRenderer>().Length, Is.EqualTo(2));
            var health = target.GetComponent<Health>().CurrentHealth;
            Object.Destroy(owner); owner = null; yield return null;
            yield return new WaitForSeconds(.1f);
            Assert.That(target.GetComponent<Health>().CurrentHealth, Is.EqualTo(health));
        }

        [UnityTest] public IEnumerator FireEvolutionClearsOldPatchesAndGarlicUsesIndependentStacking()
        {
            Time.timeScale = 0;
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(Stage.StartingWeapon, Stage.WeaponPool, Stage.EvolutionPool);
            var fire = Stage.WeaponPool.Single(w => w.Id.Value == "weapon.fire");
            var garlic = Stage.EvolutionPool.Single(r => r.SourceWeapon.Id == fire.Id).EvolvedWeapon;
            Assert.That(arsenal.AcquireOrUpgrade(fire.Id, true), Is.True);
            var baseArea = owner.GetComponent<AreaWeapon>(); var first = baseArea.FireImmediate(); var second = baseArea.FireImmediate();
            target.transform.position = first.transform.position; Physics2D.SyncTransforms(); first.Advance(.01f); second.Advance(.01f);
            Assert.That(target.GetComponent<Health>().CurrentHealth, Is.EqualTo(10000 - fire.Damage));
            Assert.That(arsenal.Evolve(fire.Id, garlic.Id), Is.True);
            Assert.That(baseArea.ActiveEffects, Is.Zero);
            yield return null;
            var evolved = owner.GetComponent<AreaWeapon>(); first = evolved.FireImmediate(); second = evolved.FireImmediate();
            target.transform.position = first.transform.position; Physics2D.SyncTransforms(); first.Advance(.01f); second.Advance(.01f);
            Assert.That(target.GetComponent<Health>().CurrentHealth, Is.EqualTo(10000 - fire.Damage - garlic.Damage * 2));
        }
    }
}
