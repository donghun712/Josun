using System.Collections;
using System.IO;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class RoyalDignityDamageNumberPlayModeTests
    {
        private string previousPath, fixturePath;
        private GameObject owner, enemyObject;
        [SetUp] public void Setup()
        {
            previousPath = ProfileSaveService.EditorTestSavePath;
            fixturePath = Path.Combine(Path.GetTempPath(), "JoseonRoyalDignityQA", System.Guid.NewGuid().ToString("N"), "profile.json");
            ProfileSaveService.EditorTestSavePath = fixturePath; ProfileSaveService.CreateDefault().Save(new ProfileSaveData());
            BalanceTestSession.End();
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (owner != null) Object.Destroy(owner); if (enemyObject != null) Object.Destroy(enemyObject);
            Time.timeScale = 1; BalanceTestSession.End(); yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            ProfileSaveService.EditorTestSavePath = previousPath;
        }
        [UnityTest] public IEnumerator RealSceneDisplaysEveryWeaponThroughOneDamagePipelineAndPausesNumbers()
        {
            BalanceTestSession.Begin(0); yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var numbers = Object.FindFirstObjectByType<CombatDamageNumbers>(); Assert.That(numbers, Is.Not.Null);
            enemyObject = new GameObject("Damage number target QA"); enemyObject.transform.position = Vector3.one * 10000;
            var hp = enemyObject.AddComponent<Health>(); hp.Initialize(CombatTeam.Enemy, 100000);
            var ids = new[] { "weapon.sword", "weapon.sword.long", "weapon.sword.evolved", "weapon.spear", "weapon.spear.evolved", "weapon.bow", "weapon.bow.evolved", "weapon.jujakung", "weapon.matchlock", "weapon.matchlock.evolved", "weapon.coins", "weapon.coins.evolved", "weapon.fire", "weapon.fire.evolved", "weapon.explosive", "weapon.explosive.evolved", "weapon.gonryongpo", "weapon.gonryongpo.evolved", "weapon.naval.cannon", "weapon.naval.archers", "weapon.naval.scatter", "weapon.naval.flame" };
            var before = numbers.DisplayedHits;
            foreach (var id in ids)
            {
                var result = hp.TakeDamage(new DamageRequest(null, CombatTeam.Player, 100, id)); Assert.That(result.Applied, Is.True);
                Assert.That(numbers.LastNumber.DisplayText, Is.EqualTo("100")); Assert.That(numbers.LastNumber.DisplayColor, Is.EqualTo(FloatingDamageNumber.Purple));
            }
            Assert.That(numbers.DisplayedHits - before, Is.EqualTo(ids.Length));
            before = numbers.DisplayedHits; hp.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 10)); hp.TakeEnvironmentalDamage(10, "environment.qa");
            Assert.That(numbers.DisplayedHits, Is.EqualTo(before));
            var position = numbers.LastNumber.transform.position; Assert.That(Time.timeScale, Is.Zero);
            yield return new WaitForSecondsRealtime(.1f); Assert.That(numbers.LastNumber.transform.position, Is.EqualTo(position));
            numbers.enabled = false; hp.TakeDamage(new DamageRequest(null, CombatTeam.Player, 50)); Assert.That(numbers.DisplayedHits, Is.EqualTo(before));
            numbers.enabled = true; hp.TakeDamage(new DamageRequest(null, CombatTeam.Player, 50)); Assert.That(numbers.DisplayedHits, Is.EqualTo(before + 1));
            Assert.That(numbers.LastNumber.DisplayColor, Is.EqualTo(Color.red));
        }
        [UnityTest] public IEnumerator RepulsionMovesEnemySlightlyRespectsBoundsAndFreezeStopsItsTimer()
        {
            owner = new GameObject("Royal dignity owner QA"); owner.transform.position = new Vector3(10000, 10000); owner.AddComponent<Health>().Initialize(CombatTeam.Player, 1000);
            enemyObject = new GameObject("Royal dignity enemy QA"); enemyObject.transform.position = owner.transform.position + Vector3.right * .8f;
            var body = enemyObject.AddComponent<Rigidbody2D>(); body.bodyType = RigidbodyType2D.Kinematic;
            enemyObject.AddComponent<CircleCollider2D>().radius = .05f; enemyObject.AddComponent<BoxCollider2D>().size = Vector2.one * .05f;
            var enemy = enemyObject.AddComponent<EnemyActor>(); enemy.Initialize(owner.transform, BalanceTestSession.Stage.Infantry, 100, 0, 0, 1, false, false, null);
            enemy.SetArenaBounds(new Rect(9999, 9999, 3, 2));
            var aura = owner.AddComponent<RoyalAuraWeapon>();
            var recipe = System.Array.Find(BalanceTestSession.Stage.EvolutionPool, r => r.EvolvedWeapon.RawId == "weapon.gonryongpo.evolved"); aura.Initialize(recipe.EvolvedWeapon);
            Time.timeScale = 0; yield return new WaitForSecondsRealtime(.1f); Assert.That(aura.SecondsToRepulsion, Is.EqualTo(4));
            Physics2D.SyncTransforms(); aura.Advance(4); Assert.That(aura.LastRepelledEnemyCount, Is.EqualTo(1));
            var start = body.position; Assert.That(enemy.KnockbackRemaining, Is.EqualTo(RoyalAuraWeapon.RepulsionDistance));
            Time.timeScale = 1; yield return new WaitForFixedUpdate(); yield return new WaitForSeconds(.3f);
            Assert.That(body.position.x - start.x, Is.EqualTo(RoyalAuraWeapon.RepulsionDistance).Within(.03f));
            Assert.That(body.position.x, Is.LessThanOrEqualTo(10002)); Assert.That(aura.RepulsionPulses, Is.EqualTo(1));
        }
    }
}
