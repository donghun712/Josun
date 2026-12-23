using System.Collections;
using Joseon.Core.Content;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class SpiritFlamePlayModeTests
    {
        string previousPath;
        [SetUp] public void IsolateCollection()
        {
            previousPath=ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"JoseonFlameTests",System.Guid.NewGuid().ToString("N"),"profile.json");
        }
        [TearDown] public void RestorePath() => ProfileSaveService.EditorTestSavePath=previousPath;
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype", LoadSceneMode.Single);
        }
        [UnityTest] public IEnumerator RealRunFlamesPauseInterceptAfterEvolutionAndCleanUpAfterSceneChange()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single);
            yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            controller.SetPaused(true); controller.enabled = false;
            foreach (var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)) enemy.gameObject.SetActive(false);
            foreach (var weapon in controller.PlayerArsenal.GetComponents<MonoBehaviour>())
                if (weapon is IWeaponRuntime) weapon.enabled = false;
            var arsenal = controller.PlayerArsenal; var id = new ContentId("weapon.coins");
            Assert.That(arsenal.AcquireOrUpgrade(id, true), Is.True);
            var flames = arsenal.GetComponent<OrbitCoinWeapon>();
            for (var level = 2; level <= 5; level++) arsenal.AcquireOrUpgrade(id, false);
            Assert.That(flames.CanCancelProjectiles, Is.False);
            Assert.That(arsenal.Evolve(id, new ContentId("weapon.coins.evolved")), Is.True);
            yield return null;
            flames = arsenal.GetComponent<OrbitCoinWeapon>();
            flames.PulseImmediate();
            var root = flames.VisualRoot; var flamePosition = root.GetChild(0).position;
            var health = controller.PlayerHealth; var originalHealth = health.CurrentHealth;
            var shotObject = new GameObject("Interception Integration Bullet"); var shot = shotObject.AddComponent<EnemyProjectile>();
            var released = 0;
            shot.Launch(health.transform.position + Vector3.right * 4f, Vector2.left, 30f, 100f, 10f, .05f, _ => released++);
            yield return null; yield return null;
            Assert.That(shot.IsActiveShot, Is.True); Assert.That(root.GetChild(0).position, Is.EqualTo(flamePosition));
            Assert.That(root.GetChild(0).GetComponent<SpriteRenderer>().bounds.size.y, Is.GreaterThan(.6f));
            Time.timeScale = 1f;
            yield return new WaitForSeconds(.15f);
            Assert.That(shot.IsActiveShot, Is.False); Assert.That(released, Is.EqualTo(1));
            Assert.That(health.CurrentHealth, Is.EqualTo(originalHealth));
            Assert.That(flames.CanCancelProjectiles, Is.True);
            Object.Destroy(shotObject);
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype", LoadSceneMode.Single);
            yield return null;
            Assert.That(root == null, Is.True, "Owned world-space flame root must not survive scene changes.");
        }
    }
}
