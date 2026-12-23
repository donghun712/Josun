using System.Collections;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class StandardCampaignBalancePlayModeTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private string previousPath;
        [SetUp] public void IsolateSave()
        {
            previousPath = ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "JoseonOneHitTest", System.Guid.NewGuid().ToString("N"), "profile.json");
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = 1; yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            ProfileSaveService.EditorTestSavePath = previousPath;
        }
        private static void Select(int character)
        {
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":11,\"selectedStageIndex\":2,\"selectedCharacterIndex\":" + character + ",\"unlockedCharacterMask\":5}");
            ProfileSaveService.CreateDefault().Save(profile);
        }
        private static PrototypeStageData Freeze(CombatPrototypeController controller)
        {
            controller.DismissStageIntro(); controller.SetPaused(true);
            foreach (var weapon in controller.PlayerArsenal.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            controller.PlayerProgression.GetComponent<PlayerMotor>().enabled = false;
            foreach (var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)) enemy.gameObject.SetActive(false);
            return (PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", Private).GetValue(controller);
        }
        private static EnemyActor Spawn(CombatPrototypeController controller, PrototypeStageData stage, int minute, EnemyData data)
        {
            typeof(CombatPrototypeController).GetMethod("SpawnEnemy", Private).Invoke(controller, new object[] { 0f, 10f, stage.Wave.Segments[minute], data });
            var target = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Single(e => e.gameObject.activeInHierarchy);
            target.enabled = false;
            var position = controller.PlayerHealth.transform.position + Vector3.right * 1.05f;
            target.GetComponent<Rigidbody2D>().position = position; target.transform.position = position;
            controller.PlayerProgression.GetComponent<PlayerFacing>().SetFromMovement(Vector2.right); Physics2D.SyncTransforms();
            return target;
        }
        [UnityTest] public IEnumerator ActualStartingSwordAndOneArrowEachKillOpeningInfantryInExactlyOneDamageEvent()
        {
            foreach (var character in new[] { 0, 2 })
            {
                Select(character); yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
                var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); var stage = Freeze(controller);
                Assert.That(controller.SelectedCharacterIndex, Is.EqualTo(character)); Assert.That(controller.PlayerProgression.Level, Is.EqualTo(1));
                var target = Spawn(controller, stage, 0, stage.Infantry); var targetHealth = target.Health; var events = 0;
                System.Action<Health, DamageRequest, DamageResult> handler = (h, _, r) => { if (h == targetHealth && r.Applied) events++; };
                Health.AnyDamaged += handler;
                try
                {
                    Assert.That(targetHealth.MaxHealth, Is.EqualTo(17.952f).Within(.001f));
                    if (character == 0) Assert.That(controller.PlayerArsenal.GetComponent<MeleeArcWeapon>().Attack(), Is.EqualTo(1));
                    else
                    {
                        var bow = controller.PlayerArsenal.GetComponent<BowProjectileWeapon>(); Assert.That(bow.ProjectileCount, Is.EqualTo(1));
                        var arrow = bow.Fire(); arrow.Advance(.2f); Assert.That(arrow.IsActiveShot, Is.False);
                    }
                    Assert.That(events, Is.EqualTo(1)); Assert.That(targetHealth.IsAlive, Is.False);
                }
                finally { Health.AnyDamaged -= handler; }
            }
        }
        [UnityTest] public IEnumerator ArcherNeedsTwoArrowsForOpeningSpearmanAndMoreForLateInfantry()
        {
            Select(2); yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); var stage = Freeze(controller);
            var bow = controller.PlayerArsenal.GetComponent<BowProjectileWeapon>();
            var spear = stage.EnemyPool.Single(e => e.Behaviour == EnemyBehaviourType.SpearThrust);
            var target = Spawn(controller, stage, 0, spear);
            bow.Fire().Advance(.2f); Assert.That(target.Health.IsAlive, Is.True);
            bow.Fire().Advance(.2f); Assert.That(target.Health.IsAlive, Is.False);
            target = Spawn(controller, stage, 9, stage.Infantry);
            bow.Fire().Advance(.2f); Assert.That(target.Health.IsAlive, Is.True);
            Assert.That(target.Health.MaxHealth, Is.EqualTo(68.544f).Within(.001f));
            Assert.That(bow.ProjectileCount, Is.EqualTo(1));
        }
    }
}
