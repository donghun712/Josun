using System.Collections;
using System.Linq;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Joseon.Core.Tests
{
    public sealed class SaingeomAlternatingStrikePlayModeTests
    {
        private GameObject owner;
        [UnityTearDown] public IEnumerator Cleanup()
        { Time.timeScale = 1; if (owner != null) Object.Destroy(owner); yield return null; }

        [UnityTest] public IEnumerator WaveAndLightningFreezeDuringPauseResumeAndCleanUpOnDisable()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Frontend_Prototype");
            owner = new GameObject("Saingeom integration");
            var waveActor = new GameObject("Wave"); waveActor.transform.SetParent(owner.transform);
            var lightningActor = new GameObject("Lightning"); lightningActor.transform.SetParent(owner.transform);
            var wave = waveActor.AddComponent<SaingeomSpecialStrike>(); var lightning = lightningActor.AddComponent<SaingeomSpecialStrike>();
            var origin = new Vector2(10000, 10000);
            wave.Launch(owner, SaingeomStrikeKind.BladeWave, origin, Vector2.right, 85, 2.8f);
            lightning.Launch(owner, SaingeomStrikeKind.Lightning, origin + Vector2.up * 5, Vector2.right, 85, 2.8f);
            var target = new GameObject("Enemy"); target.transform.SetParent(owner.transform); target.transform.position = lightning.LightningPoint(1);
            target.AddComponent<CircleCollider2D>().radius = .1f;
            var health = target.AddComponent<Health>(); health.Initialize(CombatTeam.Enemy, 1000); Physics2D.SyncTransforms();
            Time.timeScale = 0; yield return null; yield return null;
            Assert.That(wave.Position, Is.EqualTo(origin)); Assert.That(health.CurrentHealth, Is.EqualTo(1000));
            Time.timeScale = 1; yield return new WaitForSeconds(.43f);
            Assert.That(wave.Position.x, Is.GreaterThan(origin.x)); Assert.That(health.CurrentHealth, Is.EqualTo(915));
            var stopped = wave.Position; Time.timeScale = 0; yield return null; yield return null;
            Assert.That(wave.Position, Is.EqualTo(stopped)); Assert.That(health.CurrentHealth, Is.EqualTo(915));
            var sword = owner.AddComponent<MeleeArcWeapon>(); sword.Initialize(10, 100, 2, 90); sword.SetAlternatingStrikes(true);
            sword.Attack(); sword.Attack(); var attachedStrike = sword.LastSpecialStrike;
            Assert.That(attachedStrike.IsActive, Is.True); sword.enabled = false;
            Assert.That(attachedStrike.IsActive, Is.False); Assert.That(sword.SpecialAttackStep, Is.Zero);
            owner.SetActive(false);
            Assert.That(wave.IsActive || lightning.IsActive, Is.False);
            Assert.That(owner.GetComponentsInChildren<LineRenderer>(true).All(line => !line.enabled), Is.True);
        }

        [UnityTest] public IEnumerator AutomaticFourthAttackReusesWaveObjectForVisibleNearToFarLightning()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Frontend_Prototype");
            Time.timeScale = 1;
            owner = new GameObject("Automatic sword effect integration"); owner.transform.localScale = Vector3.one * .35f;
            owner.AddComponent<SpriteRenderer>(); owner.AddComponent<Joseon.Gameplay.Player.PlayerFacing>().SetFromMovement(Vector2.right);
            owner.AddComponent<Joseon.Gameplay.Player.PlayerAttackVisual>();
            var sword = owner.AddComponent<MeleeArcWeapon>(); sword.Initialize(10, .65f, 2.1f, 90);
            sword.SetSaingeom(true); sword.SetAlternatingStrikes(true);
            var attackCount = 0; sword.Attacked += () => attackCount++;
            var deadline = Time.realtimeSinceStartup + 5;
            while (attackCount < 2 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(attackCount, Is.EqualTo(2)); var recycled = sword.LastSpecialStrike;
            Assert.That(recycled.Kind, Is.EqualTo(SaingeomStrikeKind.BladeWave));
            var initialPosition = recycled.Position; yield return new WaitForSeconds(.08f);
            Assert.That(Vector2.Distance(initialPosition, recycled.Position), Is.GreaterThan(.1f), "The blade wave must travel forward rather than stay on the sword.");
            while (attackCount < 4 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(attackCount, Is.EqualTo(4)); var lightning = sword.LastSpecialStrike;
            Assert.That(lightning, Is.SameAs(recycled), "An inactive pooled wave can be safely reused as lightning.");
            Assert.That(lightning.Kind, Is.EqualTo(SaingeomStrikeKind.Lightning));
            Assert.That(owner.GetComponent<Joseon.Gameplay.Prototype.SpriteAttackMotion>().IsTrailVisible, Is.False);
            for (var index = 0; index < SaingeomSpecialStrike.LightningCount; index++)
            {
                while (lightning.LightningImpacts < index + 1 && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(lightning.LightningImpacts, Is.EqualTo(index + 1));
                Assert.That(lightning.IsLightningVisible(index), Is.True, "Every landing has a visible sky bolt.");
                if (index < SaingeomSpecialStrike.LightningCount - 1) Assert.That(lightning.IsLightningVisible(index + 1), Is.False);
            }
        }
    }
}
