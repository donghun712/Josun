using System.Collections;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class MountedRevisionPlayModeTests
    {
        private string directory;
        private GameObject actor;
        private Keyboard keyboard;
        private InputSettings.BackgroundBehavior previousBackground;
        private InputSettings.EditorInputBehaviorInPlayMode previousEditorInput;
        [SetUp] public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "MountedJoseonTests", System.Guid.NewGuid().ToString("N"));
            ProfileSaveService.EditorTestSavePath = Path.Combine(directory, "profile.json");
            previousBackground = InputSystem.settings.backgroundBehavior;
            previousEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (actor != null) Object.Destroy(actor); if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = previousBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorInput;
            Time.timeScale = 1f; yield return SceneManager.LoadSceneAsync("Frontend_Prototype");
            ProfileSaveService.EditorTestSavePath = null; if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
        [UnityTest] public IEnumerator RealHorseEvolutionChoicesMountAllClassesAndInputPauseAttackAndNewRunWork()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true); controller.enabled = false;
            var stage = (PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(controller);
            var speed = stage.PassivePool.Single(p => p.Id.Value == "passive.move_speed");
            controller.PlayerProgression.gameObject.SetActive(false);
            foreach (var enemy in Object.FindObjectsByType<Joseon.Gameplay.Enemies.EnemyActor>(FindObjectsSortMode.None)) enemy.gameObject.SetActive(false);
            keyboard = InputSystem.AddDevice<Keyboard>(); InputSystem.EnableDevice(keyboard);
            for (var character = 0; character < 4; character++)
            {
                Time.timeScale = 0f;
                var definition = TemporaryCharacterCatalog.Get(character);
                actor = new GameObject("Mounted integration " + character); actor.transform.position = new Vector3(10000, 10000, 0);
                actor.AddComponent<SpriteRenderer>(); actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
                var motor = actor.AddComponent<PlayerMotor>(); motor.Initialize(5); var body = actor.GetComponent<Rigidbody2D>(); body.gravityScale = 0; body.freezeRotation = true;
                var collider = actor.AddComponent<CircleCollider2D>(); collider.radius = .45f / actor.transform.lossyScale.x;
                var visual = actor.AddComponent<PlayerSpriteFacingVisual>(); visual.InitializeForCharacter(definition); actor.AddComponent<PlayerAttackVisual>();
                var health = actor.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 100);
                var start = stage.StartingWeapon.Id.Value == definition.StartingWeaponId ? stage.StartingWeapon : stage.WeaponPool.Single(w => w.Id.Value == definition.StartingWeaponId);
                var arsenal = actor.AddComponent<PlayerArsenal>(); arsenal.Initialize(start, new WeaponData[0], new WeaponEvolutionData[0]);
                var progression = actor.AddComponent<PlayerProgression>();
                progression.Initialize(motor, arsenal, health, new ExperienceCurve(new[] { 10 }), start, new WeaponData[0], new[] { speed }, new WeaponEvolutionData[0]);
                foreach (var weapon in actor.GetComponents<MonoBehaviour>().Where(c => c is IWeaponRuntime)) weapon.enabled = false;
                Assert.That(visual.IsMounted, Is.False, "Fresh run must start on foot.");
                for (var level = 1; level <= 5; level++)
                {
                    progression.AddExperience(progression.RequiredExperience);
                    progression.Choose(System.Array.FindIndex(progression.Choices, c => c.Definition.Id == speed.Id));
                    Assert.That(visual.IsMounted, Is.False, "The maximum passive upgrade must not automatically mount.");
                }
                progression.AddExperience(progression.RequiredExperience);
                Assert.That(progression.Choices[0].IsEvolution, Is.True);
                Assert.That(progression.Choices[0].Evolution.Id.Value, Is.EqualTo(PassiveEvolutionCatalog.HorseEvolutionId));
                Assert.That(visual.IsMounted, Is.False); progression.Choose(0);
                Assert.That(progression.IsMounted, Is.True); Assert.That(motor.MoveSpeed, Is.EqualTo(7.5f).Within(.001f));
                Assert.That(progression.Loadout.Passives[0].IsEvolved, Is.True);
                progression.AddExperience(progression.RequiredExperience);
                Assert.That(progression.Choices.Any(c => c.IsEvolution && c.Evolution.Id.Value == PassiveEvolutionCatalog.HorseEvolutionId), Is.False);
                progression.Choose(0);
                Assert.That(motor.MoveSpeed, Is.EqualTo(7.5f).Within(.001f));
                var scale = actor.transform.localScale; var radius = collider.radius;
                Time.timeScale = 1f; InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow)); yield return null;
                var before = body.position; yield return new WaitForSeconds(.18f);
                Assert.That(actor.GetComponent<PlayerInputReader>().Move, Is.EqualTo(Vector2.right));
                Assert.That(body.position.x, Is.GreaterThan(before.x + .5f)); Assert.That(visual.MountedVisual.Phase, Is.GreaterThan(0));
                var feedback = actor.GetComponent<PlayerAttackVisual>().FeedbackCount;
                WeaponAttackFeedback.Report(actor, (WeaponBehaviourType)((character + 1) % 4), Vector2.right);
                Assert.That(actor.GetComponent<PlayerAttackVisual>().FeedbackCount, Is.EqualTo(feedback));
                WeaponAttackFeedback.Prepare(actor, (WeaponBehaviourType)character, Vector2.right, .12f); yield return new WaitForSeconds(.04f);
                Assert.That(visual.IsPreparingAttack, Is.True);
                WeaponAttackFeedback.Report(actor, (WeaponBehaviourType)character, Vector2.right); yield return new WaitForSeconds(.04f);
                Assert.That(visual.IsSpriteAttacking, Is.True); Assert.That(visual.MountedVisual.HorseFrameName, Does.StartWith("walkside_"));
                Time.timeScale = 0; yield return null;
                var phase = visual.MountedVisual.Phase; var frame = visual.MountedVisual.AttackFrame; var position = body.position;
                yield return null; yield return null;
                Assert.That(visual.MountedVisual.Phase, Is.EqualTo(phase)); Assert.That(visual.MountedVisual.AttackFrame, Is.EqualTo(frame)); Assert.That(body.position, Is.EqualTo(position));
                Time.timeScale = 1; InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return new WaitForSeconds(.4f);
                Assert.That(visual.IsSpriteAttacking, Is.False); Assert.That(visual.MountedVisual.WalkFrame, Is.Zero);
                Assert.That(actor.transform.localScale, Is.EqualTo(scale)); Assert.That(collider.radius, Is.EqualTo(radius));
                Object.Destroy(actor); actor = null; yield return null;
            }
        }
    }
}
