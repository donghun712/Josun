using System;
using System.Collections;
using System.IO;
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
using Object = UnityEngine.Object;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class MotionSoundPolishPlayModeTests
    {
        private string previousProfile;
        private bool isolatedProfile;

        [UnityTearDown]
        public IEnumerator RestoreCombatFixture()
        {
            if (!isolatedProfile) yield break;
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype");
            ProfileSaveService.EditorTestSavePath = previousProfile;
            isolatedProfile = false;
        }

        [UnityTest] public IEnumerator MixerHasBoundedVoicesCriticalReserveAndPauseResume()
        {
            Time.timeScale = 1; var root = new GameObject("Sound saturation test"); var bus = root.AddComponent<CombatSoundBus>();
            try
            {
                foreach (CombatSoundCue cue in Enum.GetValues(typeof(CombatSoundCue)))
                    if (CombatSoundBus.Priority(cue) < 2) bus.TryPlay(cue, Vector3.zero);
                Assert.That(bus.ActiveVoiceCount, Is.LessThanOrEqualTo(9));
                Assert.That(bus.TryPlay(CombatSoundCue.PlayerHit, Vector3.zero), Is.True);
                Assert.That(bus.TryPlay(CombatSoundCue.Evolution, Vector3.zero), Is.True);
                Assert.That(bus.TryPlay(CombatSoundCue.MainBoss, Vector3.zero), Is.True);
                Assert.That(bus.ActiveVoiceCount, Is.LessThanOrEqualTo(CombatSoundBus.VoiceCapacity));
                Time.timeScale = 0; yield return null;
                Assert.That(bus.IsCombatPaused, Is.True); Assert.That(bus.TryPlay(CombatSoundCue.Sword, Vector3.zero), Is.False);
                Time.timeScale = 1; yield return null; Assert.That(bus.IsCombatPaused, Is.False);
            }
            finally { Time.timeScale = 1; Object.Destroy(root); }
            yield return null; Assert.That(CombatSoundBus.Current, Is.Null);
        }
        [UnityTest] public IEnumerator FeedbackBurstRemainsBoundedAndFrozenWhilePaused()
        {
            Time.timeScale = 1; var root = new GameObject("Feedback crowd test"); var feedback = root.AddComponent<PrototypeFeedbackController>();
            var targets = new GameObject[130];
            try
            {
                for (var i = 0; i < targets.Length; i++)
                {
                    targets[i] = new GameObject("Damage target " + i); var health = targets[i].AddComponent<Health>(); health.Initialize(CombatTeam.Enemy, 100);
                    var contact = new DamageContact(ImpactKind.Sword, Vector2.zero, Vector2.right);
                    health.TakeDamage(new DamageRequest(root, CombatTeam.Player, 1, "test", contact), 0);
                }
                Assert.That(feedback.EffectsCreated, Is.LessThan(PrototypeFeedbackController.EffectCapacity));
                var player = root.AddComponent<Health>(); player.Initialize(CombatTeam.Player, 100);
                var playerImpact = new DamageContact(ImpactKind.Arrow, Vector2.zero, Vector2.right);
                var crowd = feedback.ActiveEffects;
                player.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 10, "test.arrow", playerImpact));
                Assert.That(feedback.ActiveEffects, Is.EqualTo(crowd + 1), "Enemy impacts leave room for the player hit effect.");
                var active = feedback.ActiveEffects; Assert.That(active, Is.GreaterThan(0));
                Time.timeScale = 0; yield return new WaitForSecondsRealtime(.25f); Assert.That(feedback.ActiveEffects, Is.EqualTo(active));
                Time.timeScale = 1; yield return new WaitForSeconds(.25f); Assert.That(feedback.ActiveEffects, Is.Zero);
            }
            finally { Time.timeScale = 1; foreach (var target in targets) if (target != null) Object.Destroy(target); Object.Destroy(root); }
        }

        [UnityTest] public IEnumerator FirstStageSwordAndEnemyArrowUseActualContactAndDistinctPlayerFeedback()
        {
            previousProfile = ProfileSaveService.EditorTestSavePath;
            isolatedProfile = true;
            ProfileSaveService.EditorTestSavePath = Path.Combine(Path.GetTempPath(), "JoseonImpactQA", Guid.NewGuid().ToString("N"), "profile.json");
            GameObject arrowObject = null;
            try
            {
                ProfileSaveService.CreateDefault().Save(JsonUtility.FromJson<ProfileSaveData>(
                    "{\"schemaVersion\":11,\"selectedStageIndex\":2,\"selectedCharacterIndex\":0,\"fullScreen\":false}"));
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat");
                yield return null;
                var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
                Assert.That(controller.SelectedStageIndex, Is.EqualTo(2));
                controller.DismissStageIntro();
                controller.enabled = false;
                var player = controller.PlayerHealth;
                player.GetComponent<PlayerMotor>().enabled = false;
                var sword = player.GetComponent<MeleeArcWeapon>();
                sword.enabled = false;
                var feedback = controller.GetComponent<PrototypeFeedbackController>();
                var enemies = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None);
                var enemy = enemies.First(e => e.Behaviour == EnemyBehaviourType.InfantryContact);
                foreach (var actor in enemies) actor.enabled = false;
                enemy.Health.Initialize(CombatTeam.Enemy, sword.Damage * 2f);
                var origin = (Vector2)player.transform.position;
                enemy.transform.position = origin + Vector2.right;
                var enemyBody = enemy.GetComponent<Rigidbody2D>();
                enemyBody.position = enemy.transform.position;
                player.GetComponent<PlayerFacing>().SetFromMovement(Vector2.right);
                var pose = enemy.GetComponent<EnemySpriteAnimation>();
                var mesh = pose.GetComponentInChildren<MeshRenderer>().transform;
                var before = mesh.localPosition;
                Physics2D.SyncTransforms();
                Assert.That(sword.Attack(), Is.GreaterThanOrEqualTo(1));
                Assert.That(enemy.Health.CurrentHealth, Is.EqualTo(sword.Damage).Within(.001f));
                Assert.That(ImpactAt(feedback, origin + Vector2.right * .65f), Is.True);
                pose.Apply();
                Assert.That(mesh.localPosition.x, Is.GreaterThan(before.x));
                Assert.That(enemyBody.position, Is.EqualTo(origin + Vector2.right));
                Assert.That(enemy.GetComponent<CircleCollider2D>().bounds.center.x, Is.EqualTo(origin.x + 1f).Within(.001f));

                var capture = !Application.isBatchMode && Environment.GetCommandLineArgs().Contains("--combat-impact-capture");
                if (capture)
                {
                    Time.timeScale = 0f;
                    yield return new WaitForEndOfFrame();
                    Capture("HwandoContact");
                    Time.timeScale = 1f;
                }

                arrowObject = new GameObject("QA hostile arrow");
                var arrow = arrowObject.AddComponent<EnemyProjectile>();
                var hp = player.CurrentHealth;
                Shoot(arrow, origin);
                Assert.That(player.CurrentHealth, Is.EqualTo(hp - 10f));
                Assert.That(player.IsInvulnerable, Is.True);
                Assert.That(ImpactAt(feedback, origin + Vector2.left * .45f), Is.True);
                Assert.That(Direction(feedback, player), Is.EqualTo(Vector2.left));
                Assert.That(Trail(feedback, player, out var frost), Is.GreaterThan(player.NormalizedHealth));
                Assert.That(frost, Is.False);
                var active = feedback.ActiveEffects;
                Shoot(arrow, origin);
                Assert.That(player.CurrentHealth, Is.EqualTo(hp - 10f));
                Assert.That(feedback.ActiveEffects, Is.EqualTo(active));
                arrowObject.SetActive(false);
                if (capture)
                {
                    Time.timeScale = 0f;
                    yield return new WaitForEndOfFrame();
                    Capture("ArrowHurt");
                    Time.timeScale = 1f;
                }

                yield return new WaitForSeconds(.46f);
                Assert.That(player.IsInvulnerable, Is.False);
                Assert.That(Trail(feedback, player, out _), Is.EqualTo(player.NormalizedHealth).Within(.001f));
                Assert.That(mesh.localPosition.x, Is.EqualTo(before.x).Within(.001f));
                var shield = player.gameObject.AddComponent<RegeneratingShieldWeapon>();
                shield.Initialize(10f);
                arrowObject.SetActive(true);
                Shoot(arrow, origin);
                Assert.That(shield.BlockCount, Is.EqualTo(1));
                Assert.That(player.CurrentHealth, Is.EqualTo(hp - 10f));
                Assert.That(ImpactAt(feedback, origin + Vector2.left * .63f), Is.True);
                Assert.That(Trail(feedback, player, out _), Is.EqualTo(player.NormalizedHealth).Within(.001f));
                player.TakeEnvironmentalDamage(4f, PrototypeColdExposure.DamageSourceId);
                Assert.That(player.CurrentHealth, Is.EqualTo(hp - 14f));
                Assert.That(Trail(feedback, player, out frost), Is.GreaterThan(player.NormalizedHealth));
                Assert.That(frost, Is.True);
                Assert.That(shield.BlockCount, Is.EqualTo(1));
            }
            finally
            {
                Time.timeScale = 1f;
                Object.Destroy(arrowObject);
            }
        }

        private static void Shoot(EnemyProjectile arrow, Vector2 origin)
        {
            arrow.Launch(origin + Vector2.left * 1.2f, Vector2.right, 10f, 20f, 1f, .06f, _ => { });
            arrow.Advance(.065f);
        }

        private static bool ImpactAt(PrototypeFeedbackController feedback, Vector2 contact)
            => feedback.GetComponentsInChildren<PrototypeFeedbackEffect>().Any(
                effect => Vector2.Distance(effect.transform.position, contact) < .075f &&
                          effect.GetComponentsInChildren<SpriteRenderer>().Any(r => r.name == "Impact fragment" && r.enabled));

        private static Vector2 Direction(PrototypeFeedbackController feedback, Health target)
        {
            var args = new object[] { target, Vector2.zero, Color.clear };
            var method = typeof(PrototypeFeedbackController).GetMethod("TryGetPlayerHitDirection", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method.Invoke(feedback, args), Is.True);
            return (Vector2)args[1];
        }

        private static float Trail(PrototypeFeedbackController feedback, Health target, out bool frost)
        {
            var args = new object[] { target, false };
            var method = typeof(PrototypeFeedbackController).GetMethod("PlayerHealthTrail", BindingFlags.Instance | BindingFlags.NonPublic);
            var trail = (float)method.Invoke(feedback, args);
            frost = (bool)args[1];
            return trail;
        }

        private static void Capture(string name)
        {
            const string directory = "Reports/CombatImpact_20261112";
            Directory.CreateDirectory(directory);
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
            Object.Destroy(image);
        }
        [UnityTest] public IEnumerator EnemyActualMovementSwitchesWalkToWindupAndFreezesAtPause()
        {
            var actor = new GameObject("Runtime enemy gait"); actor.AddComponent<SpriteRenderer>(); var motion = actor.AddComponent<EnemySpriteAnimation>();
            try
            {
                motion.Configure(EnemyBehaviourType.InfantryContact, false, ProductionArtCatalog.Enemy(EnemyBehaviourType.InfantryContact, false), "EnemyMotion/Enemy_Joseon_Infantry_v1");
                yield return null; actor.transform.position += Vector3.right * .15f; yield return null;
                Assert.That(motion.IsWalking, Is.True); Assert.That(actor.GetComponent<SpriteRenderer>().sprite.name, Does.StartWith("walk"));
                motion.Prepare(Vector2.right, .4f); yield return null;
                Assert.That(actor.GetComponent<SpriteRenderer>().sprite.name, Does.StartWith("attack"));
                Time.timeScale = 0; var frame = motion.CurrentFrame; var phase = motion.GaitPhase;
                yield return new WaitForSecondsRealtime(.15f); Assert.That(motion.CurrentFrame, Is.EqualTo(frame)); Assert.That(motion.GaitPhase, Is.EqualTo(phase));
            }
            finally { Time.timeScale = 1; Object.Destroy(actor); }
        }
    }
}
