using System.Collections;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Joseon.Core.Tests
{
    public sealed class MeleeReachPlayModeTests
    {
        private EnemyActor infantry;
        private CombatPrototypeController controller;
        private GameObject player;
        private EnemyData data;
        private string priorPath;
        private Vector2 origin;
        [SetUp] public void IsolateSave()
        {
            priorPath = ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "JoseonMeleeReach", System.Guid.NewGuid().ToString("N"), "profile.json");
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = 1;
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            ProfileSaveService.EditorTestSavePath = priorPath;
        }
        private IEnumerator Setup()
        {
            Time.timeScale = 1; yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.DismissStageIntro(); controller.SetPaused(true); controller.enabled = false;
            player = controller.PlayerProgression.gameObject;
            foreach (var weapon in player.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            player.GetComponent<PlayerMotor>().enabled = false; player.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            controller.PlayerHealth.Initialize(Joseon.Gameplay.Combat.CombatTeam.Player, 1000);
            var enemies = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None);
            infantry = enemies.First(enemy => enemy.Behaviour == EnemyBehaviourType.InfantryContact && !enemy.IsMiniBoss);
            foreach (var enemy in enemies) enemy.gameObject.SetActive(false);
            data = Resources.FindObjectsOfTypeAll<EnemyData>().Single(item => item.Id.Value == "enemy.infantry.prototype");
            var open = false;
            for (var i = 0; i < 256; i++)
            {
                var point = new Vector2(10000 + i % 16 * 4, 10000 + i / 16 * 4);
                if (!controller.World.Traversal.IsWalkable(point, .6f) || !controller.World.Traversal.HasClearLine(point, point + Vector2.right * 2, .6f)) continue;
                origin = point; open = true; break;
            }
            Assert.That(open, Is.True); player.transform.position = origin; player.GetComponent<Rigidbody2D>().position = origin;
            ResetInfantry(); Physics2D.SyncTransforms();
        }
        private void ResetInfantry()
        {
            infantry.gameObject.SetActive(true); infantry.transform.position = origin + Vector2.right * .81f;
            infantry.GetComponent<Rigidbody2D>().position = infantry.transform.position;
            infantry.Initialize(player.transform, data, 1, 1, 1, 1, false, false, null); infantry.SetWorld(controller.World);
        }

        [UnityTest] public IEnumerator ActualSolidBodyInfantryPreparesStrikesAndDamagesAtReachableContactDistance()
        {
            yield return Setup();
            Assert.That(Vector2.Distance(player.transform.position, infantry.Position), Is.GreaterThan(data.AttackRange));
            Assert.That(infantry.ContactAttackReach, Is.EqualTo(.92f).Within(.001f));
            Time.timeScale = 1; yield return new WaitForFixedUpdate(); yield return null;
            var animation = infantry.GetComponent<EnemySpriteAnimation>(); var motion = infantry.GetComponent<SpriteAttackMotion>();
            Assert.That(animation.HasFrames && animation.IsPreparing && infantry.IsWindingUp, Is.True);
            var warning = infantry.GetComponentInChildren<Joseon.Gameplay.Prototype.PrototypeAttackTelegraph>();
            Assert.That(warning.Style, Is.EqualTo(Joseon.Gameplay.Prototype.AttackTelegraphStyle.ContactRing));
            Assert.That(warning.IsVisible, Is.True);
            Assert.That(warning.WorldLength, Is.EqualTo(infantry.ContactAttackReach).Within(.001f));
            Assert.That(controller.PlayerHealth.CurrentHealth, Is.EqualTo(1000));
            Time.timeScale = 0; var frame = animation.CurrentFrame;
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(animation.CurrentFrame, Is.EqualTo(frame)); Assert.That(controller.PlayerHealth.CurrentHealth, Is.EqualTo(1000));
            Time.timeScale = 1; var deadline = Time.realtimeSinceStartup + 2;
            while (motion.AttackCount == 0 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(motion.AttackCount, Is.EqualTo(1)); Assert.That(animation.IsAttacking, Is.True); Assert.That(animation.CurrentFrame, Is.GreaterThanOrEqualTo(3));
            Assert.That(controller.PlayerHealth.CurrentHealth, Is.EqualTo(1000 - data.ContactDamage));
            Assert.That(warning.IsVisible, Is.False);
            Assert.That(motion.IsTrailVisible, Is.True, "Actual enemy sword stroke accompanies the authored impact frames.");
            deadline = Time.realtimeSinceStartup + 2;
            while (motion.AttackCount < 2 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(motion.AttackCount, Is.EqualTo(2)); Assert.That(controller.PlayerHealth.CurrentHealth, Is.EqualTo(1000 - data.ContactDamage * 2));
        }

        [UnityTest] public IEnumerator InfantryMissesWhenTargetLeavesDuringPreparationAndPoolReuseResetsAttack()
        {
            yield return Setup(); Time.timeScale = 1; yield return new WaitForFixedUpdate(); yield return null;
            Assert.That(infantry.IsWindingUp, Is.True);
            player.transform.position = origin + Vector2.left * 2; player.GetComponent<Rigidbody2D>().position = player.transform.position;
            yield return new WaitForSeconds(.24f);
            Assert.That(infantry.GetComponent<SpriteAttackMotion>().AttackCount, Is.EqualTo(1));
            Assert.That(controller.PlayerHealth.CurrentHealth, Is.EqualTo(1000));
            Time.timeScale = 0; infantry.gameObject.SetActive(false);
            Assert.That(infantry.IsWindingUp || infantry.GetComponent<EnemySpriteAnimation>().IsAttacking, Is.False);
            player.transform.position = origin; player.GetComponent<Rigidbody2D>().position = origin; ResetInfantry(); Physics2D.SyncTransforms();
            Assert.That(infantry.GetComponent<EnemySpriteAnimation>().CurrentFrame, Is.Zero);
            Time.timeScale = 1; yield return new WaitForSeconds(.24f);
            Assert.That(controller.PlayerHealth.CurrentHealth, Is.EqualTo(1000 - data.ContactDamage));
        }
    }
}
