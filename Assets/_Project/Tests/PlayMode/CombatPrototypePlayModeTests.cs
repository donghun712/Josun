using System.Collections;
using System.Linq;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Pickups;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using Joseon.Core.Content;
using Joseon.Core.Flow;
using Joseon.Gameplay.Run;
using Joseon.Gameplay.Persistence;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Joseon.Gameplay.PlayModeTests
{
    public sealed class CombatPrototypePlayModeTests
    {
        private string testSaveDirectory;
        private static void UnlockImjinWeaponsForFixture()
        {
            var cleared = string.Join(",", Enumerable.Range(2, 15).Select(index => "\"" + TemporaryStageCatalog.Id(index) + "\""));
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":8,\"clearedStageIds\":[" + cleared + "]}");
            ProfileSaveService.CreateDefault().Save(profile);
        }

        [SetUp]
        public void SetUp()
        {
            testSaveDirectory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "JoseonPlayMode", System.Guid.NewGuid().ToString("N"));
            ProfileSaveService.EditorTestSavePath = System.IO.Path.Combine(testSaveDirectory, "profile.json");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype", LoadSceneMode.Single);
            ProfileSaveService.EditorTestSavePath = null;
            if (System.IO.Directory.Exists(testSaveDirectory)) System.IO.Directory.Delete(testSaveDirectory, true);
        }

        [UnityTest]
        public IEnumerator CompleteCollectionAppliesDefenseExperienceAndLuckToActualCombatPlayer()
        {
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":8,\"temporaryCurrency\":1000}");
            for (var i = 0; i < NationalTreasureCatalog.Count; i++) profile.TryAwardCollectible(i);
            var save = ProfileSaveService.CreateDefault(); save.Save(profile);
            var upgrades = new AccountUpgradeService(save);
            foreach (var type in new[] { AccountUpgradeType.Defense, AccountUpgradeType.ExperienceGain, AccountUpgradeType.Luck })
                Assert.That(upgrades.Purchase(type).Succeeded, Is.True);
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true);
            Assert.That(controller.PlayerHealth.DamageTakenMultiplier, Is.EqualTo(.98f * .931f).Within(.00001f));
            Assert.That(controller.PlayerProgression.ExperienceGainMultiplier, Is.EqualTo(1.03f * 1.1f).Within(.00001f));
            // Unlocked sword character now also owns its +1% luck weapon collection entry.
            Assert.That(controller.PlayerProgression.LuckMultiplier, Is.EqualTo(1.03f * 1.078f).Within(.00001f));
            var damage = controller.PlayerHealth.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 10f), 100f);
            Assert.That(damage.Applied, Is.True);
            Assert.That(damage.Damage, Is.EqualTo(10f * .98f * .931f).Within(.0001f));
            Assert.That(save.Load().CollectibleCount, Is.EqualTo(353));
        }

        [UnityTest]
        public IEnumerator FreshProfile_HistoricalWeaponsAreNotInUpgradeCatalogButShieldIs()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true);
            var progression = controller.PlayerProgression;
            var catalog = (Joseon.Gameplay.Progression.UpgradeDefinition[])typeof(Joseon.Gameplay.Progression.PlayerProgression)
                .GetField("upgradeCatalog", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(progression);
            Assert.That(catalog.Any(c => c.Id.Value == "weapon.matchlock" || c.Id.Value == "weapon.explosive"), Is.False);
            Assert.That(catalog.Any(c => c.Id.Value == "weapon.shield"), Is.True);
            Assert.That(catalog.Any(c => c.Id.Value == "weapon.bow"), Is.True);
        }
        [UnityTest]
        public IEnumerator ImjinUnlockedProfile_BothHistoricalWeaponsEnterUpgradeCatalog()
        {
            UnlockImjinWeaponsForFixture();
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true);
            var catalog = (Joseon.Gameplay.Progression.UpgradeDefinition[])typeof(Joseon.Gameplay.Progression.PlayerProgression)
                .GetField("upgradeCatalog", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(controller.PlayerProgression);
            Assert.That(catalog.Count(c => c.Id.Value == "weapon.matchlock"), Is.EqualTo(1));
            Assert.That(catalog.Count(c => c.Id.Value == "weapon.explosive"), Is.EqualTo(1));
            Assert.That(controller.PlayerArsenal.AcquireOrUpgrade(new ContentId("weapon.matchlock"), true), Is.True);
            Assert.That(controller.PlayerArsenal.AcquireOrUpgrade(new ContentId("weapon.explosive"), true), Is.True);
        }
        [UnityTest]
        public IEnumerator ShieldAndSaingeom_AreConnectedToActualPlayerAndFreezeOnPause()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true);
            var actor = controller.PlayerProgression.gameObject; var arsenal = actor.GetComponent<PlayerArsenal>();
            Assert.That(arsenal.AcquireOrUpgrade(new ContentId("weapon.shield"), true), Is.True);
            var shield = actor.GetComponent<RegeneratingShieldWeapon>();
            for (var i = 0; i < 4; i++) Assert.That(arsenal.AcquireOrUpgrade(new ContentId("weapon.sword"), false), Is.True);
            Assert.That(actor.GetComponent<MeleeArcWeapon>().IsSaingeom, Is.False, "Maximum Hwando level is not Saingeom evolution.");
            Assert.That(arsenal.Evolve(new ContentId("weapon.sword"), new ContentId("weapon.sword.evolved")), Is.True);
            yield return null;
            var visual = actor.GetComponent<PlayerSpriteFacingVisual>(); Assert.That(visual.UsesSaingeom, Is.True);
            Assert.That(visual.HeldSaingeom.enabled, Is.True);
            var sword = actor.GetComponent<MeleeArcWeapon>(); sword.Attack(); Assert.That(sword.IsSaingeom, Is.True);
            Assert.That(sword.EffectVisual.IsVisible, Is.True);
            var health = actor.GetComponent<Health>(); var hp = health.CurrentHealth;
            Assert.That(health.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 10)).Applied, Is.False);
            Assert.That(health.CurrentHealth, Is.EqualTo(hp)); Assert.That(shield.IsReady, Is.False);
            var remaining = shield.RemainingSeconds; var pose = visual.HeldSaingeom.transform.localPosition;
            yield return null; yield return null;
            Assert.That(shield.RemainingSeconds, Is.EqualTo(remaining)); Assert.That(visual.HeldSaingeom.transform.localPosition, Is.EqualTo(pose));
            shield.Advance(12); Assert.That(shield.IsReady, Is.True); Assert.That(shield.RegenerationCount, Is.EqualTo(1));
            shield.Advance(120); Assert.That(shield.RegenerationCount, Is.EqualTo(1));
        }
        [UnityTest]
        public IEnumerator TerrainSeam_ReusesRootsAndSolidTreeCannotBeCrossed()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.enabled = false;
            foreach (var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)) enemy.gameObject.SetActive(false);
            foreach (var weapon in controller.PlayerProgression.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            var presentation = controller.GetComponent<PrototypeArenaPresentation>();
            var roots = presentation.EnvironmentRoot.Cast<Transform>().Select(t => t.GetInstanceID()).OrderBy(id => id).ToArray();
            var player = controller.PlayerProgression; var body = player.GetComponent<Rigidbody2D>();
            body.position = new Vector2(24.2f, 0f); player.transform.position = body.position;
            yield return null; yield return null;
            Assert.That(presentation.EnvironmentRoot.Cast<Transform>().Select(t => t.GetInstanceID()).OrderBy(id => id).ToArray(), Is.EqualTo(roots));
            Assert.That(presentation.EnvironmentRoot.GetComponentsInChildren<BoxCollider2D>().Any(c => c.bounds.center.x > 65f), Is.True);
            var tree = controller.World.Traversal.Obstacles.First(o => o.Kind == Joseon.Gameplay.Stage.StageObstacleKind.Tree).Footprint;
            body.position = tree.center + Vector2.left * 1.2f; player.transform.position = body.position;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var background = InputSystem.settings.backgroundBehavior; var editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; InputSystem.EnableDevice(keyboard);
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow));
                yield return new WaitForSeconds(.6f);
                Assert.That(body.position.x, Is.LessThan(tree.xMin));
                Assert.That(controller.World.Traversal.IsWalkable(body.position, .4f), Is.True);
            }
            finally { InputSystem.RemoveDevice(keyboard); InputSystem.settings.backgroundBehavior = background; InputSystem.settings.editorInputBehaviorInPlayMode = editorInput; }
        }

        [UnityTest]
        public IEnumerator DepthSorting_PlayerAndStructureHaveCorrectFrontBackOrder()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true);
            var building = controller.GetComponent<PrototypeArenaPresentation>().EnvironmentRoot.GetComponentsInChildren<SpriteDepthVisual>().First(v => v.name == "Generated Building");
            var player = controller.PlayerProgression; var body = player.GetComponent<Rigidbody2D>(); var depth = player.GetComponent<SpriteDepthVisual>();
            Assert.That(depth, Is.Not.Null);
            body.position = new Vector2(building.transform.position.x, building.FootY - 2f); player.transform.position = body.position;
            yield return null; depth.Refresh(); building.Refresh(); Assert.That(depth.DepthOrder, Is.GreaterThan(building.DepthOrder));
            body.position = new Vector2(building.transform.position.x, building.FootY + 4f); player.transform.position = body.position;
            yield return null; depth.Refresh(); building.Refresh(); Assert.That(depth.DepthOrder, Is.LessThan(building.DepthOrder));
        }

        [UnityTest]
        public IEnumerator RevisedHud_UsesInterpolatedPlayerAndLiveHealthAndLoadout()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            Assert.That(controller.PlayerProgression.GetComponent<Rigidbody2D>().interpolation, Is.EqualTo(RigidbodyInterpolation2D.Interpolate));
            Assert.That(controller.PlayerProgression.Loadout.Weapons.Count, Is.EqualTo(1));
            Assert.That(controller.PlayerProgression.Loadout.Passives.Count, Is.EqualTo(1));
            var before = controller.PlayerHealth.NormalizedHealth;
            controller.PlayerHealth.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 10f));
            Assert.That(controller.PlayerHealth.NormalizedHealth, Is.LessThan(before));
            Assert.That(controller.GetComponent<CombatPrototypeHud>(), Is.Not.Null);
            Assert.That(CombatPrototypeHud.LoadoutPanelRect(new Vector2(1280,720)).yMin, Is.GreaterThan(360f));
        }

        [UnityTest]
        public IEnumerator Spearman_WarningMatchesReducedRangeAndPersistsThroughStrike()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            foreach (var weapon in controller.PlayerProgression.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            var enemy = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).First(e => e.Behaviour == EnemyBehaviourType.SpearThrust);
            foreach (var other in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)) if (other != enemy) other.gameObject.SetActive(false);
            var player = controller.PlayerProgression.transform;
            enemy.GetComponent<Rigidbody2D>().position = (Vector2)player.position + Vector2.right;
            yield return new WaitForFixedUpdate(); yield return null;
            Assert.That(enemy.IsTelegraphVisible, Is.True);
            var warning = enemy.GetComponentInChildren<PrototypeAttackTelegraph>();
            Assert.That(warning.WorldLength, Is.EqualTo(1.35f).Within(.001f)); Assert.That(warning.WorldWidth, Is.EqualTo(.55f).Within(.001f));
            var healthBefore = controller.PlayerHealth.CurrentHealth;
            yield return new WaitForSeconds(.58f);
            Assert.That(controller.PlayerHealth.CurrentHealth, Is.LessThan(healthBefore));
            Assert.That(enemy.IsTelegraphVisible, Is.True);
            yield return new WaitForSeconds(.2f); Assert.That(enemy.IsTelegraphVisible, Is.False);
        }

        [UnityTest]
        public IEnumerator CosmeticMarkers_HaveStableWorldSizesBelowSpritesAndNoCollisionEffects()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true);
            var player = controller.PlayerProgression.gameObject;
            Assert.That(player.GetComponent<PrototypeGroundMarker>().MarkerColor, Is.EqualTo(PrototypeGroundMarker.PlayerColor));
            Assert.That(player.GetComponentsInChildren<Collider2D>().Length, Is.EqualTo(1));
            Assert.That(player.GetComponent<CircleCollider2D>().radius * player.transform.lossyScale.x, Is.EqualTo(.45f).Within(.001f));
            Assert.That(controller.TrySpawnMiniBoss(), Is.True);
            var boss = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).First(actor => actor.IsMiniBoss);
            Assert.That(boss.GetComponent<PrototypeGroundMarker>().WorldSize.x, Is.EqualTo(1.05f));
            Assert.That(boss.GetComponentsInChildren<Collider2D>().Length, Is.EqualTo(1));
            var renderer = boss.GetComponentsInChildren<SpriteRenderer>().First(r => r.gameObject.name == "Cosmetic Ground Marker");
            Assert.That(renderer.sortingOrder, Is.LessThan(boss.GetComponent<SpriteRenderer>().sortingOrder));
            Assert.That(renderer.bounds.size.x, Is.EqualTo(1.05f).Within(.001f));
            var color = renderer.color; var scale = renderer.transform.localScale;
            yield return null; yield return null;
            Assert.That(renderer.color, Is.EqualTo(color)); Assert.That(renderer.transform.localScale, Is.EqualTo(scale));
            Assert.That(Object.FindObjectsByType<ExperienceGem>(FindObjectsSortMode.None).All(gem => gem.GetComponent<PrototypeGroundMarker>() == null), Is.True);
        }

        [UnityTest]
        public IEnumerator PooledCollectibleMarker_ReusesOneChildAndKeepsSaveAndPauseBehaviour()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true);
            var first = controller.SpawnCollectiblePickup(Vector3.right * 20f, 20);
            var markerId = first.GetComponentsInChildren<SpriteRenderer>().First(r => r.gameObject.name == "Cosmetic Ground Marker").GetInstanceID();
            Assert.That(first.CollectNow(), Is.True); Assert.That(first.CollectNow(), Is.False);
            var second = controller.SpawnCollectiblePickup(Vector3.right * 20f, 21);
            Assert.That(second, Is.SameAs(first));
            Assert.That(second.GetComponentsInChildren<SpriteRenderer>().Single(r => r.gameObject.name == "Cosmetic Ground Marker").GetInstanceID(), Is.EqualTo(markerId));
            Assert.That(second.GetComponent<PrototypeGroundMarker>().MarkerColor, Is.EqualTo(PrototypeGroundMarker.PickupColor("Pickup_Collectible")));
            var position = second.transform.position;
            yield return null; yield return null;
            Assert.That(second.transform.position, Is.EqualTo(position));
            Assert.That(second.CollectNow(), Is.True);
            var saved = ProfileSaveService.CreateDefault().Load();
            Assert.That(saved.HasCollectible(20), Is.True); Assert.That(saved.HasCollectible(21), Is.True);
        }

        [UnityTest]
        public IEnumerator ArrowKeys_MovePhysicallyInAllDirectionsWithStablePlayerSize()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.enabled = false;
            foreach (var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)) enemy.gameObject.SetActive(false);
            foreach (var weapon in controller.PlayerProgression.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var background = InputSystem.settings.backgroundBehavior; var editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.EnableDevice(keyboard);
            try
            {
                var keys = new[] { Key.RightArrow, Key.LeftArrow, Key.UpArrow, Key.DownArrow };
                var directions = new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down };
                var actor = controller.PlayerProgression; var body = actor.GetComponent<Rigidbody2D>();
                for (var i = 0; i < keys.Length; i++)
                {
                    body.position = Vector2.zero; actor.transform.position = Vector2.zero;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys[i]));
                    yield return new WaitForSeconds(.12f);
                    Assert.That(Vector2.Dot(body.position, directions[i]), Is.GreaterThan(.1f));
                    Assert.That(actor.GetComponent<PlayerInputReader>().Move, Is.EqualTo(directions[i]));
                    // An overhead weapon enlarges the frame rectangle, not the player's normalized body.
                    Assert.That(actor.GetComponent<PlayerSpriteFacingVisual>().RenderedBodyHeight, Is.EqualTo(1.15f).Within(.001f));
                    Assert.That(actor.GetComponent<CircleCollider2D>().radius * actor.transform.lossyScale.x, Is.EqualTo(.45f).Within(.001f));
                }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
            }
            finally { InputSystem.RemoveDevice(keyboard); InputSystem.settings.backgroundBehavior = background; InputSystem.settings.editorInputBehaviorInPlayMode = editorInput; }
        }

        [UnityTest]
        public IEnumerator PlayerAndEnemyAttackEvents_AnimatePauseAndReturnWithoutMovingColliders()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            foreach (var weapon in controller.PlayerProgression.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            var actor = controller.PlayerProgression; var motion = actor.GetComponent<SpriteAttackMotion>();
            motion.Advance(1f); var scale = actor.transform.localScale;
            actor.GetComponent<MeleeArcWeapon>().Attack(); yield return new WaitForSeconds(.07f);
            Assert.That(motion.IsAnimating, Is.True);
            Assert.That(motion.CurrentPose, Is.EqualTo(Vector4.zero), "Authored attack frames must not receive a second whole-body deformation.");
            Assert.That(actor.GetComponent<PlayerSpriteFacingVisual>().IsSpriteAttacking, Is.True);
            Assert.That(motion.IsTrailVisible, Is.False, "Player body animation must not add a duplicate weapon stroke."); Assert.That(actor.transform.localScale, Is.EqualTo(scale));
            controller.SetPaused(true); var pose = motion.CurrentPose; yield return null; yield return null;
            Assert.That(motion.CurrentPose, Is.EqualTo(pose)); controller.SetPaused(false);
            yield return new WaitForSeconds(.3f); Assert.That(motion.CurrentPose, Is.EqualTo(Vector4.zero));
            var enemy = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).First(e => e.Behaviour == EnemyBehaviourType.InfantryContact);
            enemy.GetComponent<Rigidbody2D>().position = actor.transform.position + Vector3.right * .81f;
            enemy.transform.position = enemy.GetComponent<Rigidbody2D>().position; Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate(); yield return null;
            // Infantry now visibly prepares before the strike, without overlapping solid bodies.
            var strikeDeadline = Time.realtimeSinceStartup + 2f;
            while (enemy.GetComponent<SpriteAttackMotion>().AttackCount == 0 && Time.realtimeSinceStartup < strikeDeadline) yield return null;
            Assert.That(enemy.GetComponent<SpriteAttackMotion>().AttackCount, Is.GreaterThan(0));
            Assert.That(enemy.GetComponent<EnemySpriteAnimation>().RenderedBodyHeight, Is.EqualTo(1f).Within(.001f));
        }

        [UnityTest]
        public IEnumerator GeneratedArt_IsUsedByActorsAndPickupsWithUnchangedCollisionRadii()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true);
            foreach (var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None))
            {
                Assert.That(EnemyAnimationCatalog.Sources(enemy.Behaviour).Any(s => s.name == enemy.GetComponent<SpriteRenderer>().sprite.name), Is.True);
                Assert.That(enemy.GetComponent<EnemySpriteAnimation>().HasFrames, Is.True);
                Assert.That(enemy.GetComponent<CircleCollider2D>().radius * enemy.transform.lossyScale.x, Is.EqualTo(0.35f).Within(0.001f));
            }
            var collectible = controller.SpawnCollectiblePickup(new Vector3(4f, 0f, 0f), 0);
            Assert.That(collectible.GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo("Pickup_Collectible"));
            Assert.That(controller.TrySpawnMiniBoss(), Is.True);
            var boss = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).First(enemy => enemy.IsMiniBoss);
            Assert.That(boss.GetComponent<SpriteRenderer>().sprite.texture.name, Is.EqualTo("Enemy_Commander_Attack_v6"));
            Assert.That(boss.GetComponent<CircleCollider2D>().radius * boss.transform.lossyScale.x, Is.EqualTo(0.72f).Within(0.001f));
            boss.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 999999f));
            Assert.That(controller.ActiveRewardChest.GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo("Pickup_Chest"));
            Assert.That(Object.FindObjectsByType<ExperienceGem>(FindObjectsSortMode.None).All(gem => gem.GetComponent<SpriteRenderer>().sprite.name == "Pickup_Experience"), Is.True);
            var pulse = collectible.GetComponent<PrototypePulseVisual>(); var brightness = pulse.CurrentBrightness;
            yield return null; yield return null;
            Assert.That(pulse.CurrentBrightness, Is.EqualTo(brightness)); controller.SetPaused(false);
        }

        [UnityTest]
        public IEnumerator SuppliedPlayerAndPassives_StayConnectedAfterGeneratedEnemyReplacement()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            var player = controller.PlayerProgression.GetComponent<SpriteRenderer>();
            var definition = TemporaryCharacterCatalog.Get(controller.SelectedCharacterIndex);
            var allowedTextures = PlayerAnimationCatalog.Walk(definition.Index)
                .Concat(Resources.LoadAll<Sprite>(definition.WalkSheetResourcePath))
                .Concat(string.IsNullOrEmpty(definition.SideWalkResourcePath) ? System.Array.Empty<Sprite>() : Resources.LoadAll<Sprite>(definition.SideWalkResourcePath))
                .Concat(System.Enum.GetValues(typeof(WeaponBehaviourType)).Cast<WeaponBehaviourType>().SelectMany(PlayerAnimationCatalog.Attack))
                .Select(sprite => sprite.texture).ToArray();
            Assert.That(allowedTextures, Does.Contain(player.sprite.texture), "The supplied-identity walk or weapon-specific attack art must remain active.");
            Assert.That(Resources.Load<Sprite>("PrototypeArt/Passive_MaxHealth"), Is.Not.Null);
            Assert.That(Resources.Load<Sprite>("PrototypeArt/Passive_AttackPower"), Is.Not.Null);
            var map = Object.FindFirstObjectByType<PrototypeArenaPresentation>();
            Assert.That(map.ChunkCount, Is.EqualTo(9)); Assert.That(controller.Environment.IsRepeating, Is.True);
            Assert.That(controller.World.Traversal.Obstacles.Length, Is.EqualTo(Joseon.Gameplay.Stage.StageObstacleLayout.Create(controller.Environment).Length));
        }

        [UnityTest]
        public IEnumerator CrowdSpacing_SeparatesActualCoincidentActorsPausesAndUnregistersReusedActors()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.enabled = false;
            foreach (var weapon in controller.PlayerProgression.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            var enemies = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None);
            foreach (var enemy in enemies.Skip(2)) enemy.gameObject.SetActive(false);
            var data = Resources.FindObjectsOfTypeAll<EnemyData>().First(item => item.Behaviour == EnemyBehaviourType.InfantryContact);
            foreach (var enemy in enemies.Take(2))
            {
                enemy.Initialize(controller.PlayerProgression.transform, data, 1f, 1f, 1f, 1f, false, false, null);
                enemy.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
                enemy.GetComponent<Rigidbody2D>().position = new Vector2(-3f, 0f); enemy.transform.position = new Vector2(-3f, 0f);
                enemy.SetWorld(controller.World); enemy.SetWorld(controller.World);
            }
            Assert.That(controller.World.RegisteredEnemyCount, Is.EqualTo(2));
            for (var step = 0; step < 30; step++) yield return new WaitForFixedUpdate();
            var positions = enemies.Take(2).Select(enemy => enemy.Position).ToArray();
            Assert.That(Vector2.Distance(positions[0], positions[1]), Is.GreaterThan(0.1f));
            foreach (var position in positions) Assert.That(position.magnitude, Is.LessThan(3f));
            controller.SetPaused(true); var queries = controller.World.Crowd.QueryCount;
            yield return null; yield return null;
            Assert.That(enemies[0].Position, Is.EqualTo(positions[0])); Assert.That(controller.World.Crowd.QueryCount, Is.EqualTo(queries));
            enemies[0].enabled = false; Assert.That(controller.World.RegisteredEnemyCount, Is.EqualTo(1));
            enemies[0].enabled = true; Assert.That(controller.World.RegisteredEnemyCount, Is.EqualTo(2));
            enemies[0].Initialize(controller.PlayerProgression.transform, data, 1f, 1f, 1f, 1f, false, false, null);
            Assert.That(controller.World.RegisteredEnemyCount, Is.EqualTo(1));
            enemies[0].SetWorld(controller.World); Assert.That(controller.World.RegisteredEnemyCount, Is.EqualTo(2));
            controller.SetPaused(false);
        }

        [UnityTest]
        public IEnumerator Telemetry_ExcludesPauseFramesAndIncludesCrowdCounters()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            var telemetry = Object.FindFirstObjectByType<PrototypeRunTelemetry>();
            yield return new WaitForFixedUpdate(); yield return null;
            Assert.That(telemetry.CreateSnapshot().peakCrowdSamples, Is.GreaterThan(0));
            controller.SetPaused(true); yield return null;
            var before = telemetry.CreateSnapshot(); yield return null; yield return null; yield return null;
            var paused = telemetry.CreateSnapshot();
            Assert.That(paused.sampledFrames, Is.EqualTo(before.sampledFrames));
            Assert.That(paused.excludedNonPlayingFrames, Is.GreaterThan(before.excludedNonPlayingFrames));
            Assert.That(paused.mainThreadGcAllocatedBytes, Is.EqualTo(before.mainThreadGcAllocatedBytes));
            Assert.That(paused.crowdQueries, Is.EqualTo(before.crowdQueries));
            controller.SetPaused(false); yield return new WaitForSeconds(0.1f);
            var after = telemetry.CreateSnapshot(); Assert.That(after.sampledFrames, Is.GreaterThan(before.sampledFrames));
            Assert.That(after.crowdQueries, Is.GreaterThan(before.crowdQueries));
            Assert.That(after.navigationRebuilds, Is.GreaterThan(0));
        }

        [UnityTest]
        public IEnumerator AllThirtyTwoStages_LoadAndClearForcedEndingWithoutLeakingCrowdRegistration()
        {
            for (var index = 0; index < 32; index++)
            {
                var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":8,\"selectedStageIndex\":" + index + ",\"clearedStageIds\":[" +
                    string.Join(",", Enumerable.Range(2, 30).Select(stage => "\"" + TemporaryStageCatalog.Id(stage) + "\"")) + "]}");
                ProfileSaveService.CreateDefault().Save(profile); Time.timeScale = 1f;
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
                var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
                Assert.That(controller.SelectedStageIndex, Is.EqualTo(index)); controller.DismissStageIntro(); controller.SetPaused(true);
                Assert.That(controller.World.RegisteredEnemyCount, Is.EqualTo(controller.EnemyCount));
                if (index == 1)
                {
                    Assert.That(controller.TryBeginMainBossPhase(), Is.False, "Tutorial ends after 100 Goryeo kills, not a boss.");
                    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    var timeline = (Joseon.Gameplay.Stage.WaveTimeline)typeof(CombatPrototypeController).GetField("waveTimeline", flags).GetValue(controller);
                    timeline.Advance(120);
                    controller.TutorialProgress.Advance(120);
                    typeof(CombatPrototypeController).GetMethod("BeginHistoricalBlockerPhase", flags).Invoke(controller, null);
                    for (var i = 0; i < 100; i++) controller.TutorialProgress.RecordBlockerKill();
                    controller.SetPaused(false);
                    Assert.That(controller.TryCompleteHistoricalTutorial(), Is.True);
                    Assert.That(controller.IsStageComplete, Is.True);
                    continue;
                }
                Assert.That(controller.TryBeginMainBossPhase(), Is.True, "Stage " + index);
                Assert.That(controller.World.RegisteredEnemyCount, Is.EqualTo(1));
                Assert.That(controller.TryBeginMainBossPhase(), Is.False);
                var boss = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Single(enemy => enemy.IsMainBoss);
                boss.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 999999f));
                Assert.That(controller.Result.Outcome, Is.EqualTo(RunOutcome.Cleared));
                Assert.That(controller.World.RegisteredEnemyCount, Is.Zero);
                Assert.That(ProfileSaveService.CreateDefault().Load().TotalRuns, Is.EqualTo(1));
            }
            // A forced phase transition checks cleanup/rewards, not ten-minute survival.
        }
        [UnityTest]
        public IEnumerator RepeatingWorld_StreamsFarCoordinatesRecyclesCrowdAndPreservesBoss()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            var map = Object.FindFirstObjectByType<PrototypeArenaPresentation>();
            var player = controller.PlayerProgression; var body = player.GetComponent<Rigidbody2D>();
            foreach (var weapon in player.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            Assert.That(controller.Environment.IsRepeating, Is.True);
            var roots = map.EnvironmentRoot.Cast<Transform>().Select(root => root.GetInstanceID()).OrderBy(id => id).ToArray();
            var initialKills = controller.Kills;
            foreach (var x in new[] { 96f, -720f, 960f })
            {
                body.position = new Vector2(x, 0f); player.transform.position = body.position;
                yield return new WaitForFixedUpdate(); yield return null;
                Assert.That(body.position.x, Is.EqualTo(x).Within(0.1f));
                Assert.That(Camera.main.transform.position.x, Is.EqualTo(x).Within(0.1f));
                Assert.That(map.ChunkCount, Is.EqualTo(9));
                Assert.That(map.EnvironmentRoot.Cast<Transform>().Select(root => root.GetInstanceID()).OrderBy(id => id).ToArray(), Is.EqualTo(roots));
            }
            Assert.That(controller.Kills, Is.EqualTo(initialKills));
            Assert.That(controller.EnemyCount, Is.Zero);
            Assert.That(controller.TryBeginMainBossPhase(), Is.True);
            var boss = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Single(enemy => enemy.IsMainBoss);
            boss.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 10f));
            var health = boss.Health.CurrentHealth; var cinematic = Object.FindFirstObjectByType<PrototypeStageCinematics>(); var cueCount = cinematic.CueCount;
            body.position = new Vector2(1440f, 0f); player.transform.position = body.position;
            yield return null; yield return new WaitForFixedUpdate(); yield return null;
            Assert.That(Vector2.Distance(boss.transform.position, body.position), Is.LessThan(18f));
            Assert.That(boss.Health.CurrentHealth, Is.EqualTo(health));
            Assert.That(controller.Kills, Is.EqualTo(initialKills));
            Assert.That(cinematic.CueCount, Is.EqualTo(cueCount));
            Assert.That(controller.World.Traversal.IsWalkable(boss.transform.position, 0.5f), Is.True);
        }

        [UnityTest]
        public IEnumerator SolidBuildings_BlockPlayerInputAndAllowWallSliding()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.enabled = false;
            foreach (var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)) enemy.gameObject.SetActive(false);
            foreach (var weapon in controller.PlayerProgression.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            var rect = controller.World.Traversal.Obstacles[0].Footprint;
            var player = controller.PlayerProgression; var body = player.GetComponent<Rigidbody2D>();
            body.position = new Vector2(rect.xMin - 1.2f, rect.center.y); player.transform.position = body.position;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var previousBackground = InputSystem.settings.backgroundBehavior;
            var previousEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.EnableDevice(keyboard);
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                yield return new WaitForSeconds(0.5f);
                Assert.That(body.position.x, Is.LessThan(rect.xMin - 0.1f));
                var stopped = body.position;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D, Key.W));
                yield return new WaitForSeconds(0.5f);
                Assert.That(body.position.y, Is.GreaterThan(stopped.y + 0.8f));
                Assert.That(controller.World.Traversal.IsWalkable(body.position, 0.3f), Is.True);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.backgroundBehavior = previousBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorInput;
            }
        }

        [UnityTest]
        public IEnumerator EnemyNavigation_DetoursAroundActualSolidBuilding()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.enabled = false;
            foreach (var weapon in controller.PlayerProgression.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            var enemies = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None);
            var enemy = enemies[0]; foreach (var other in enemies.Skip(1)) other.gameObject.SetActive(false);
            var rect = controller.World.Traversal.Obstacles[0].Footprint;
            var player = controller.PlayerProgression; var playerBody = player.GetComponent<Rigidbody2D>();
            playerBody.position = rect.center + Vector2.right * 6f; player.transform.position = playerBody.position;
            var data = Resources.FindObjectsOfTypeAll<EnemyData>().First(item => item.Behaviour == EnemyBehaviourType.InfantryContact);
            enemy.Initialize(player.transform, data, 1f, 4f, 1f, 1f, false, false, null); enemy.SetWorld(controller.World);
            var body = enemy.GetComponent<Rigidbody2D>(); body.bodyType = RigidbodyType2D.Kinematic;
            body.position = rect.center + Vector2.left * 6f; enemy.transform.position = body.position;
            for (var i = 0; i < 240 && Vector2.Distance(body.position, playerBody.position) > 1.3f; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.That(controller.World.Traversal.IsWalkable(body.position, 0.2f), Is.True,
                    "Enemy entered obstacle at " + body.position + "; scale=" + enemy.transform.lossyScale + "; target=" + playerBody.position);
            }
            Assert.That(Vector2.Distance(body.position, playerBody.position), Is.LessThan(1.3f));
        }

        [UnityTest]
        public IEnumerator SolidBuildings_StopPlayerAndHostileProjectilesBeforeOppositeSide()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true);
            foreach (var weapon in controller.PlayerProgression.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            foreach (var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)) enemy.gameObject.SetActive(false);
            var rect = controller.World.Traversal.Obstacles[0].Footprint;
            var origin = rect.center + Vector2.left * 6f;
            var arrowObject = new GameObject("Wall Test Arrow"); var hostileObject = new GameObject("Wall Test Hostile");
            try
            {
                var arrowReturned = false; var hostileReturned = false;
                var arrow = arrowObject.AddComponent<ArrowProjectile>();
                arrow.Launch(origin, Vector2.right, 10f, 1000f, 5f, 0.1f, "test.arrow", _ => arrowReturned = true);
                var hostile = hostileObject.AddComponent<EnemyProjectile>();
                hostile.Launch(origin, Vector2.right, 10f, 1000f, 5f, 0.1f, _ => hostileReturned = true);
                yield return null; Assert.That(arrowReturned || hostileReturned, Is.False);
                controller.SetPaused(false); yield return new WaitForSeconds(0.1f);
                Assert.That(arrowReturned && hostileReturned, Is.True);
                Assert.That(arrow.transform.position.x, Is.LessThan(rect.xMin));
                Assert.That(hostile.transform.position.x, Is.LessThan(rect.xMin));
            }
            finally { Object.Destroy(arrowObject); Object.Destroy(hostileObject); }
        }

        [UnityTest]
        public IEnumerator ChapterMaps_BuildTheirThemesWithoutTrappingOrChangingRunState()
        {
            for (var chapter = 0; chapter < 6; chapter++)
            {
                var index = 2 + chapter * 5;
                var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":8,\"selectedStageIndex\":" + index + ",\"clearedStageIds\":[" + string.Join(",", Enumerable.Range(2, index - 2).Select(stage => "\"" + TemporaryStageCatalog.Id(stage) + "\"")) + "]}");
                ProfileSaveService.CreateDefault().Save(profile); Time.timeScale = 1f;
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
                var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
                var map = Object.FindFirstObjectByType<PrototypeArenaPresentation>();
                var cinematic = Object.FindFirstObjectByType<PrototypeStageCinematics>();
                Assert.That((int)map.Environment.Theme, Is.EqualTo(chapter));
                Assert.That(map.SceneryCount, Is.GreaterThan(100));
                Assert.That(controller.CurrentFlowState, Is.EqualTo(GameFlowState.LoadingRun));
                Assert.That(cinematic.CueCount, Is.EqualTo(1));
                Assert.That(controller.StageElapsedSeconds, Is.Zero);
                controller.DismissStageIntro();
                Assert.That(controller.CurrentFlowState, Is.EqualTo(GameFlowState.Playing));
                controller.SetPaused(true);
                var cueCount = cinematic.CueCount;
                Assert.That(controller.TrySpawnMiniBoss(), Is.True); Assert.That(controller.TrySpawnMiniBoss(), Is.False);
                Assert.That(cinematic.CueCount, Is.EqualTo(cueCount + 1));
                Assert.That(controller.TryBeginMainBossPhase(), Is.True); Assert.That(controller.TryBeginMainBossPhase(), Is.False);
                Assert.That(cinematic.Banner.Cue, Is.EqualTo(StagePresentationCue.MainBoss));
                Assert.That(controller.IsPaused, Is.True);
            }
        }

        [UnityTest]
        public IEnumerator ArenaEdges_ClampPlayerCameraAndSpawnBossAtSafeDistance()
        {
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":8,\"selectedStageIndex\":6,\"clearedStageIds\":[" + string.Join(",", Enumerable.Range(2, 4).Select(stage => "\"" + TemporaryStageCatalog.Id(stage) + "\"")) + "]}");
            ProfileSaveService.CreateDefault().Save(profile);
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            controller.DismissStageIntro();
            var player = controller.PlayerProgression.gameObject; var body = player.GetComponent<Rigidbody2D>();
            body.position = Vector2.one * 27f; player.transform.position = Vector2.one * 27f;
            foreach (var weapon in player.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate(); yield return null;
            Assert.That(body.position.x, Is.LessThanOrEqualTo(19.401f)); Assert.That(body.position.y, Is.LessThanOrEqualTo(19.401f));
            Assert.That(Camera.main.transform.position.x, Is.LessThan(19.4f));
            Assert.That(controller.TryBeginMainBossPhase(), Is.True);
            var boss = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Single(enemy => enemy.IsMainBoss);
            Assert.That(Vector2.Distance(player.transform.position, boss.transform.position), Is.GreaterThanOrEqualTo(6f));
            Assert.That(boss.transform.position.x, Is.InRange(-20f, 20f)); Assert.That(boss.transform.position.y, Is.InRange(-20f, 20f));
        }

        [UnityTest]
        public IEnumerator ReducedEffects_HidesCinematicRingAndClearCuePreservesDurableResult()
        {
            var save = ProfileSaveService.CreateDefault(); new PrototypeSettingsService(save).SetReducedEffects(true);
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            var cinematic = Object.FindFirstObjectByType<PrototypeStageCinematics>();
            controller.SetPaused(true); controller.TryBeginMainBossPhase();
            Assert.That(cinematic.IsRingVisible, Is.False);
            Assert.That(cinematic.Banner.Cue, Is.EqualTo(StagePresentationCue.MainBoss));
            var remaining = cinematic.Banner.Remaining; yield return null; yield return null;
            Assert.That(cinematic.Banner.Remaining, Is.EqualTo(remaining));
            var boss = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Single(enemy => enemy.IsMainBoss);
            boss.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 999999f));
            Assert.That(cinematic.Banner.Cue, Is.EqualTo(StagePresentationCue.Cleared));
            Assert.That(controller.Result.Outcome, Is.EqualTo(RunOutcome.Cleared));
            Assert.That(save.Load().TotalRuns, Is.EqualTo(1));
            new PrototypeSettingsService(save).SetReducedEffects(false);
        }

        [UnityTest]
        public IEnumerator ExpandedWeapons_PauseEvolveAndCleanUpOwnedEffects()
        {
            UnlockImjinWeaponsForFixture();
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single);
            yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            controller.SetPaused(true);
            var arsenal = controller.PlayerArsenal;
            foreach (var id in new[] { "coins", "fire", "explosive" })
                Assert.That(arsenal.AcquireOrUpgrade(new ContentId("weapon." + id), true), Is.True);
            Assert.That(arsenal.ActiveWeaponCount, Is.EqualTo(4));
            var areas = arsenal.GetComponents<AreaWeapon>();
            var fire = areas[0].FireImmediate();
            var thrown = areas[1].FireImmediate();
            var originalThrownPosition = thrown.transform.position;
            yield return null; yield return null;
            Assert.That(thrown.transform.position, Is.EqualTo(originalThrownPosition));
            Assert.That(fire.DamagePulses, Is.Zero);
            foreach (var id in new[] { "coins", "fire", "explosive" })
                Assert.That(arsenal.Evolve(new ContentId("weapon." + id), new ContentId("weapon." + id + ".evolved")), Is.True);
            Assert.That(fire.IsActiveEffect, Is.False);
            Assert.That(thrown.IsActiveEffect, Is.False);
            yield return null;
            Assert.That(arsenal.GetComponent<OrbitCoinWeapon>().WispCount, Is.EqualTo(5));
            Assert.That(arsenal.ActiveWeaponCount, Is.EqualTo(4));
            controller.SetPaused(false);
            yield return new WaitForSeconds(0.12f);
            Assert.That(arsenal.GetComponents<AreaWeapon>().Sum(item => item.ActiveEffects), Is.GreaterThan(0));
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype", LoadSceneMode.Single);
            yield return null;
            Assert.That(Object.FindObjectsByType<TimedWeaponArea>(FindObjectsSortMode.None).Length, Is.Zero);
            Assert.That(Object.FindObjectsByType<ArrowProjectile>(FindObjectsSortMode.None).Length, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Tutorial_StrongBuildPreviewDoesNotPersistIntoNormalRun()
        {
            var save = ProfileSaveService.CreateDefault();
            new StageSelectionService(save).Select(1);
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single);
            yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            controller.SetPaused(true);
            var progression = controller.PlayerProgression;
            Assert.That(progression.IsTutorialPreview, Is.True);
            Assert.That(progression.Level, Is.EqualTo(1));
            Assert.That(progression.Loadout.Weapons.Count, Is.EqualTo(2));
            Assert.That(controller.StartingWeaponId, Is.EqualTo("weapon.sword.long"));
            Assert.That(progression.Loadout.GetLevel(new ContentId(controller.StartingWeaponId)), Is.EqualTo(1));
            Assert.That(progression.Loadout.GetLevel(new ContentId("weapon.bow")), Is.EqualTo(3));
            Assert.That(progression.Loadout.Passives.Count, Is.EqualTo(2));
            Assert.That(controller.PlayerHealth.MaxHealth, Is.EqualTo(250f));
            Assert.That(save.Load().TotalRuns, Is.Zero);
            new StageSelectionService(save).Select(0);
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single);
            yield return null;
            controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            Assert.That(controller.PlayerProgression.IsTutorialPreview, Is.False);
            Assert.That(controller.PlayerProgression.Loadout.Weapons.Count, Is.EqualTo(1));
            Assert.That(controller.PlayerProgression.Loadout.Passives.Count, Is.EqualTo(1));
            Assert.That(controller.PlayerHealth.MaxHealth, Is.EqualTo(100f));
            Assert.That(save.Load().TemporaryCurrency, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Bow_SweptProjectileHitsWithoutAutoAimOrFriendlyDamage()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single);
            yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            controller.SetPaused(true);
            var player = controller.PlayerProgression.gameObject;
            player.GetComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            controller.PlayerArsenal.AcquireOrUpgrade(new ContentId("weapon.bow"), true);
            var weapon = player.GetComponent<BowProjectileWeapon>();
            weapon.enabled = false;
            var target = new GameObject("Temporary Volley Test Target");
            target.transform.position = player.transform.position + Vector3.right * 0.8f;
            target.AddComponent<CircleCollider2D>().radius = 0.15f;
            var health = target.AddComponent<Health>(); health.Initialize(CombatTeam.Enemy, 1000f);
            var side = new GameObject("Temporary Side Target");
            side.transform.position = player.transform.position + Vector3.up;
            side.AddComponent<CircleCollider2D>().radius = 0.15f;
            var sideHealth = side.AddComponent<Health>(); sideHealth.Initialize(CombatTeam.Enemy, 1000f);
            foreach (var runtime in player.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)runtime).enabled = false;
            Physics2D.SyncTransforms();
            weapon.Fire();
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.2f);
            Assert.That(health.CurrentHealth, Is.LessThan(1000f));
            Assert.That(sideHealth.CurrentHealth, Is.EqualTo(1000f));
            Assert.That(controller.PlayerHealth.CurrentHealth, Is.EqualTo(controller.PlayerHealth.MaxHealth));
            Object.Destroy(target); Object.Destroy(side);
        }

        [UnityTest]
        public IEnumerator BowUpgrades_AddFiveRealArrowsWithoutDamageGrowthOrSecondaryBodyMotion()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true); controller.enabled = false;
            var player = controller.PlayerProgression.gameObject;
            foreach (var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)) enemy.gameObject.SetActive(false);
            foreach (var runtime in player.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)runtime).enabled = false;
            var arsenal = controller.PlayerArsenal; var id = new ContentId("weapon.bow");
            Assert.That(arsenal.AcquireOrUpgrade(id, true), Is.True);
            var bow = player.GetComponent<BowProjectileWeapon>();
            var initialDamage = bow.Damage; var initialCooldown = bow.Cooldown;
            for (var level = 2; level <= 5; level++) Assert.That(arsenal.AcquireOrUpgrade(id, false), Is.True);
            Assert.That(bow.ProjectileCount, Is.EqualTo(5)); Assert.That(bow.Damage, Is.EqualTo(initialDamage)); Assert.That(bow.Cooldown, Is.EqualTo(initialCooldown));
            var visual = player.GetComponent<PlayerSpriteFacingVisual>(); visual.CancelSpriteAttack();
            var motion = player.GetComponent<SpriteAttackMotion>(); motion.Advance(1f);
            var feedback = player.GetComponent<PlayerAttackVisual>(); var feedbackCount = feedback.FeedbackCount; var attackCount = motion.AttackCount;
            player.GetComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var targets = new GameObject[5]; var fanHealth = new Health[5];
            for (var i = 0; i < 5; i++)
            {
                targets[i] = new GameObject("Fan Arrow Test Target " + i);
                var direction = Quaternion.Euler(0f, 0f, (i - 2) * BowProjectileWeapon.FanStepDegrees) * Vector3.right;
                targets[i].transform.position = player.transform.position + direction * 4f;
                targets[i].AddComponent<CircleCollider2D>().radius = .15f;
                fanHealth[i] = targets[i].AddComponent<Health>(); fanHealth[i].Initialize(CombatTeam.Enemy, 1000f);
            }
            var health = fanHealth[2];
            Physics2D.SyncTransforms(); bow.Fire();
            yield return null; yield return null;
            Assert.That(bow.ActiveProjectiles, Is.EqualTo(5));
            Assert.That(health.CurrentHealth, Is.EqualTo(1000f)); Assert.That(visual.IsSpriteAttacking, Is.False);
            player.GetComponent<PlayerFacing>().SetFromMovement(Vector2.up); // A volley keeps its original aim.
            Time.timeScale = 1f; yield return new WaitForSeconds(.70f);
            Assert.That(health.CurrentHealth, Is.EqualTo(1000f - initialDamage).Within(.01f));
            foreach (var enemyHealth in fanHealth)
                Assert.That(enemyHealth.CurrentHealth, Is.EqualTo(1000f - initialDamage).Within(.01f), "Every fan direction must hit its own target once.");
            Assert.That(bow.ProjectilesCreated, Is.EqualTo(5));
            Assert.That(feedback.FeedbackCount, Is.EqualTo(feedbackCount)); Assert.That(motion.AttackCount, Is.EqualTo(attackCount));
            Assert.That(visual.PrimaryAttackStyle, Is.EqualTo(WeaponBehaviourType.SwordArc));
            Time.timeScale = 0f; bow.Fire(); Assert.That(bow.ActiveProjectiles, Is.EqualTo(5));
            Assert.That(arsenal.Evolve(id, new ContentId("weapon.bow.evolved")), Is.True);
            yield return null;
            var evolved = player.GetComponent<BowProjectileWeapon>(); Assert.That(evolved.ProjectileCount, Is.EqualTo(3));
            Assert.That(evolved.PiercesToMaximumRange, Is.True);
            Assert.That(Object.FindObjectsByType<ArrowProjectile>(FindObjectsSortMode.None).Length, Is.Zero, "Evolution cancels old volley and owned arrows.");
            evolved.Fire(); Assert.That(evolved.ActiveProjectiles, Is.EqualTo(3));
            foreach (var target in targets) Object.Destroy(target);
            Time.timeScale = 1f; yield return SceneManager.LoadSceneAsync("Frontend_Prototype", LoadSceneMode.Single); yield return null;
            Assert.That(Object.FindObjectsByType<ArrowProjectile>(FindObjectsSortMode.None).Length, Is.Zero);
        }

        [UnityTest]
        public IEnumerator QuitPreparation_SavesCurrentRunExactlyOnce()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            Assert.That(controller.GetComponent<PrototypeExitDialog>(), Is.Not.Null);
            Assert.That(controller.PrepareForQuit(), Is.True);
            Assert.That(controller.HasRunResult, Is.True);
            Assert.That(controller.Result.IsClear, Is.False);
            var saved = ProfileSaveService.CreateDefault().Load(); var count=saved.TotalRuns; var currency=saved.TemporaryCurrency;
            Assert.That(count, Is.EqualTo(1));
            Assert.That(controller.PrepareForQuit(), Is.True);
            saved = ProfileSaveService.CreateDefault().Load();
            Assert.That(saved.TotalRuns, Is.EqualTo(count)); Assert.That(saved.TemporaryCurrency, Is.EqualTo(currency));
        }

        [UnityTest]
        public IEnumerator QuitModal_BlocksLevelUpInputAndCancelPreservesSelection()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller=Object.FindFirstObjectByType<CombatPrototypeController>(); var progression=controller.PlayerProgression;
            progression.AddExperience(6); Assert.That(progression.IsSelecting, Is.True);
            var dialog=controller.GetComponent<PrototypeExitDialog>(); dialog.Open(()=>false,true);
            Assert.That(PrototypeExitDialog.IsOpen, Is.True, "Dialog opened");
            try
            {
                progression.Choose(0); yield return null;
                Assert.That(progression.IsSelecting, Is.True, "Selection API must ignore stale clicks behind modal");
                Assert.That(PrototypeExitDialog.IsOpen, Is.True);
                dialog.Cancel();
                Assert.That(PrototypeExitDialog.IsOpen, Is.False); Assert.That(progression.IsSelecting, Is.True); Assert.That(Time.timeScale, Is.Zero);
                progression.Choose(0); Assert.That(progression.IsSelecting, Is.True, "Cancel frame must not also accept a choice");
                yield return null; progression.Choose(0); Assert.That(progression.IsSelecting, Is.False);
            }
            finally { if(PrototypeExitDialog.IsOpen) dialog.Cancel(); }
        }

        [UnityTest]
        public IEnumerator EnemyRealAttackStatesAndPlayerMovingLegsRemainPauseAndPoolSafe()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.DismissStageIntro();
            controller.enabled = false;
            foreach (var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)) enemy.gameObject.SetActive(false);
            var player = controller.PlayerProgression.gameObject;
            foreach (var weapon in player.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            Time.timeScale = 1f;
            foreach (EnemyBehaviourType type in System.Enum.GetValues(typeof(EnemyBehaviourType)))
            {
                var data = ScriptableObject.CreateInstance<EnemyData>();
                var fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(ContentDefinition).GetField("id", fields).SetValue(data, "enemy.qa.motion." + (int)type);
                typeof(EnemyData).GetField("behaviour", fields).SetValue(data, type);
                typeof(EnemyData).GetField("moveSpeed", fields).SetValue(data, 0f);
                typeof(EnemyData).GetField("attackRange", fields).SetValue(data, 3f);
                typeof(EnemyData).GetField("attackWindup", fields).SetValue(data, .2f);
                typeof(EnemyData).GetField("attackCooldown", fields).SetValue(data, 2f);
                typeof(EnemyData).GetField("contactDamage", fields).SetValue(data, 0f);
                var actor = new GameObject("Actual Enemy Motion Integration"); actor.AddComponent<SpriteRenderer>();
                actor.AddComponent<PrototypeVisual>().Initialize(ProductionArtCatalog.Enemy(type, false), Color.white, 1f, 5);
                var body = actor.AddComponent<Rigidbody2D>(); body.gravityScale = 0; body.freezeRotation = true;
                actor.AddComponent<Health>(); var enemy = actor.AddComponent<EnemyActor>();
                var shots = 0;
                try
                {
                    body.position = (Vector2)player.transform.position + Vector2.right * 2f; actor.transform.position = body.position;
                    enemy.Initialize(player.transform, data, 1, 1, 1, 1, false, false, (a,b,c,d,e,f) => shots++);
                    var visual = actor.GetComponent<EnemySpriteAnimation>();
                    yield return new WaitForFixedUpdate(); yield return null;
                    Assert.That(visual.HasFrames, Is.True);
                    if (type != EnemyBehaviourType.InfantryContact)
                    {
                        Assert.That(enemy.IsWindingUp, Is.True); Assert.That(visual.IsPreparing, Is.True); Assert.That(shots, Is.Zero);
                    }
                    Time.timeScale = 0; var frame = visual.CurrentFrame; yield return null; yield return null;
                    Assert.That(visual.CurrentFrame, Is.EqualTo(frame));
                    Time.timeScale = 1; yield return new WaitForSeconds(.23f);
                    Assert.That(enemy.GetComponent<SpriteAttackMotion>().AttackCount, Is.GreaterThan(0));
                    if (type == EnemyBehaviourType.ArcherProjectile || type == EnemyBehaviourType.BurstArcher || type == EnemyBehaviourType.BossCommander)
                        Assert.That(shots, Is.GreaterThan(0));
                    Assert.That(visual.RenderedBodyHeight, Is.EqualTo(1f).Within(.001f));
                    actor.SetActive(false); Assert.That(visual.IsAttacking, Is.False);
                    actor.SetActive(true); enemy.Initialize(player.transform, data, 1, 1, 1, 1, false, false, null);
                    Assert.That(visual.CurrentFrame, Is.Zero); Assert.That(visual.IsPreparing, Is.False);
                }
                finally { Time.timeScale = 1; Object.Destroy(actor); Object.Destroy(data); }
                yield return null;
            }
            Time.timeScale = 0;
            var playerVisual = player.GetComponent<PlayerSpriteFacingVisual>(); playerVisual.CancelSpriteAttack();
            playerVisual.AdvanceGait(.4f, .1f); playerVisual.CommitSpriteAttack(WeaponBehaviourType.SwordArc, Vector2.right);
            Assert.That(playerVisual.UsesMovingAttackLegs, Is.True); var legs = playerVisual.MovingLegFrameName;
            yield return null; yield return null; Assert.That(playerVisual.MovingLegFrameName, Is.EqualTo(legs));
            playerVisual.AdvanceGait(.4f, .1f); playerVisual.ApplyFacing(); Assert.That(playerVisual.MovingLegFrameName, Is.Not.EqualTo(legs));
            playerVisual.AdvanceGait(0, .2f); playerVisual.ApplyFacing(); Assert.That(playerVisual.UsesMovingAttackLegs, Is.False);
        }

        [UnityTest]
        public IEnumerator FullPlayerMotion_OnlyStartingWeaponAnimatesAndFreezesOnPause()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true);
            var actor = controller.PlayerProgression.gameObject;
            var visual = actor.GetComponent<PlayerSpriteFacingVisual>(); var renderer = actor.GetComponent<SpriteRenderer>();
            Assert.That(visual.HasFrontBackWalk, Is.True);
            foreach (WeaponBehaviourType style in System.Enum.GetValues(typeof(WeaponBehaviourType)))
            {
                visual.CancelSpriteAttack();
                if (style != WeaponBehaviourType.SwordArc)
                {
                    var attacks = actor.GetComponent<SpriteAttackMotion>().AttackCount;
                    WeaponAttackFeedback.Prepare(actor, style, Vector2.down, .15f);
                    WeaponAttackFeedback.Report(actor, style, Vector2.left);
                    Assert.That(visual.IsSpriteAttacking, Is.False);
                    Assert.That(actor.GetComponent<SpriteAttackMotion>().AttackCount, Is.EqualTo(attacks));
                    continue;
                }
                WeaponAttackFeedback.Prepare(actor, style, Vector2.down, .15f);
                Assert.That(visual.IsPreparingAttack, Is.True); Assert.That(renderer.sprite.name, Is.EqualTo("attackfront_0"));
                visual.AdvanceSpriteAttack(.11f); visual.ApplyFacing(); Assert.That(visual.CurrentAttackFrame, Is.EqualTo(2));
                WeaponAttackFeedback.Report(actor, style, Vector2.left);
                Assert.That(renderer.sprite.name, Is.EqualTo("attackside_3")); Assert.That(renderer.flipX, Is.True);
                yield return null;
                Assert.That(visual.CurrentAttackFrame, Is.EqualTo(3), "Pause must freeze the real attack clip.");
                visual.AdvanceSpriteAttack(.17f); visual.ApplyFacing(); Assert.That(visual.CurrentAttackFrame, Is.EqualTo(5));
                visual.AdvanceSpriteAttack(.09f); visual.ApplyFacing(); Assert.That(visual.IsSpriteAttacking, Is.False);
            }
            actor.GetComponent<PlayerFacing>().SetFromMovement(Vector2.up); visual.ApplyFacing();
            Assert.That(renderer.sprite.name, Does.StartWith("walkback_"));
            WeaponAttackFeedback.Prepare(actor, WeaponBehaviourType.SwordArc, Vector2.right, .15f);
            WeaponAttackFeedback.CancelPreparation(actor, WeaponBehaviourType.BowProjectile);
            Assert.That(visual.IsPreparingAttack, Is.True, "Unrelated cancellation must not interrupt this weapon.");
            WeaponAttackFeedback.CancelPreparation(actor, WeaponBehaviourType.SwordArc);
            visual.ApplyFacing(); Assert.That(visual.IsSpriteAttacking, Is.False);
            Assert.That(renderer.sprite.name, Does.StartWith("walkback_"));
        }

        [UnityTest]
        public IEnumerator SwordSideWalk_GameplayStartupUsesEightFramesAndNewFrontBackWalks()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single);
            yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            Assert.That(controller.SelectedCharacterIndex, Is.Zero);
            controller.SetPaused(true);
            var visual = Object.FindFirstObjectByType<PlayerSpriteFacingVisual>();
            var facing = visual.GetComponent<PlayerFacing>();
            var renderer = visual.GetComponent<SpriteRenderer>();
            Assert.That(visual.HasReviewedSideWalk, Is.True);
            visual.CancelSpriteAttack();
            facing.SetFromMovement(Vector2.right);
            var names = new System.Collections.Generic.HashSet<string>();
            for (var i = 0; i < 8; i++)
            {
                visual.ApplyFacing(); names.Add(renderer.sprite.name);
                var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block);
                Assert.That(block.GetVector("_Gait").y, Is.Zero, "Do not UV-warp the real frame cycle.");
                visual.AdvanceGait(PlayerSpriteFacingVisual.StrideDistance / 8f, .125f);
            }
            Assert.That(names.Count, Is.EqualTo(8));
            var phase = visual.GaitPhase; visual.ApplyFacing(); var rightSprite = renderer.sprite;
            facing.SetFromMovement(Vector2.left); visual.ApplyFacing();
            Assert.That(renderer.flipX, Is.True); Assert.That(renderer.sprite, Is.SameAs(rightSprite));
            facing.SetFromMovement(Vector2.up); visual.ApplyFacing();
            Assert.That(renderer.sprite.name, Does.StartWith("walkback_"));
            facing.SetFromMovement(Vector2.down); visual.ApplyFacing();
            Assert.That(renderer.sprite.name, Does.StartWith("walkfront_"));
            facing.SetFromMovement(Vector2.right); visual.ApplyFacing();
            var frame = visual.CurrentFrame;
            yield return null;
            Assert.That(visual.GaitPhase, Is.EqualTo(phase));
            Assert.That(visual.CurrentFrame, Is.EqualTo(frame), "Pause must freeze the animation.");
        }

        [UnityTest]
        public IEnumerator Sandbox_StartsFromDataAndReturnsDeadEnemyToPool()
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single);
            yield return null;

            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            Assert.That(controller, Is.Not.Null);
            Assert.That(Object.FindFirstObjectByType<PrototypeRunTelemetry>(), Is.Not.Null);
            Assert.That(Object.FindFirstObjectByType<PrototypeTutorialGuide>(), Is.Not.Null);
            var arena = Object.FindFirstObjectByType<PrototypeArenaPresentation>();
            var feedback = Object.FindFirstObjectByType<PrototypeFeedbackController>();
            Assert.That(arena, Is.Not.Null);
            Assert.That(arena.GridLineCount, Is.Zero, "Obsolete prototype grid lines must not overlay generated terrain.");
            Assert.That(arena.BoundaryMarkerCount, Is.Zero);
            Assert.That(arena.ChunkCount, Is.EqualTo(9));
            Assert.That(feedback, Is.Not.Null);
            Assert.That(Object.FindFirstObjectByType<PrototypeAmbientAudio>().HasLoop, Is.True);
            Assert.That(controller.SelectedStageIndex, Is.Zero);
            Assert.That(controller.StageId, Is.EqualTo("stage.prototype.combat"));
            Assert.That(controller.PlayerHealth, Is.Not.Null);
            var playerVisual = Object.FindFirstObjectByType<PlayerSpriteFacingVisual>();
            Assert.That(playerVisual, Is.Not.Null);
            Assert.That(playerVisual.HasDirectionalFrames, Is.True);
            Assert.That(playerVisual.HasReviewedSideWalk, Is.EqualTo(controller.SelectedCharacterIndex == 0));
            var playerAttackVisual = Object.FindFirstObjectByType<PlayerAttackVisual>();
            Assert.That(playerAttackVisual, Is.Not.Null);
            Assert.That(controller.EnemyCount, Is.EqualTo(12));
            Assert.That(controller.PooledEnemiesCreated, Is.EqualTo(12));
            Assert.That(controller.WaveCount, Is.EqualTo(10));
            Assert.That(controller.CurrentWaveNumber, Is.EqualTo(1));
            Assert.That(controller.StageRemainingSeconds, Is.GreaterThan(599f));
            Assert.That(controller.PlayerArsenal.ActiveWeaponCount, Is.EqualTo(1));
            Assert.That(controller.HasMiniBossSpawned, Is.False);
            Assert.That(controller.MiniBossName, Is.EqualTo("중간 보스"));
            Assert.That(controller.MainBossName, Is.EqualTo("메인 보스"));
            Assert.That(controller.HasMainBossSpawned, Is.False);
            Assert.That(controller.StartingWeaponId,
                Is.EqualTo(TemporaryCharacterCatalog.Get(controller.SelectedCharacterIndex).StartingWeaponId));
            controller.SetPaused(true);
            Assert.That(controller.IsPaused, Is.True);
            Assert.That(controller.CurrentFlowState, Is.EqualTo(GameFlowState.Paused));
            Assert.That(Time.timeScale, Is.Zero);
            var telemetry = Object.FindFirstObjectByType<PrototypeRunTelemetry>();
            yield return null;
            var metrics = telemetry.LastSnapshot ?? telemetry.CreateSnapshot();
            Assert.That(metrics.sampledFrames, Is.GreaterThan(0));
            Assert.That(metrics.p95FrameMilliseconds, Is.GreaterThan(0f));
            Assert.That(metrics.weaponMetrics, Is.Not.Null);
            Assert.That(metrics.damageTakenMetrics, Is.Not.Null);
            Assert.That(metrics.upgradeTimeline, Is.Not.Null);
            controller.SetPaused(false);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(Resources.Load<Sprite>("PrototypeArt/Player_Sword"), Is.Not.Null);
            Assert.That(Resources.Load<Sprite>("PrototypeArt/Player_Spear"), Is.Not.Null);
            Assert.That(Resources.Load<Sprite>("PrototypeArt/Player_Bow"), Is.Not.Null);
            Assert.That(Resources.Load<Sprite>("PrototypeArt/Player_Rifle"), Is.Not.Null);
            Assert.That(Resources.LoadAll<Sprite>("PrototypeArt/Player_Sword_WalkSheet_v1").Length, Is.EqualTo(12));
            Assert.That(Resources.LoadAll<Sprite>("PrototypeArt/Player_Spear_WalkSheet_v1").Length, Is.EqualTo(12));
            Assert.That(Resources.LoadAll<Sprite>("PrototypeArt/Player_Bow_WalkSheet_v1").Length, Is.EqualTo(12));
            Assert.That(Resources.LoadAll<Sprite>("PrototypeArt/Player_Rifle_WalkSheet_v1").Length, Is.EqualTo(12));
            Assert.That(Resources.Load<Texture2D>("PrototypeArt/Passive_MaxHealth"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("PrototypeArt/Passive_AttackPower"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("PrototypeArt/Passive_AttackSpeed"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("PrototypeArt/Passive_Area"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("PrototypeArt/Passive_MoveSpeed"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("PrototypeArt/Passive_Defense"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("PrototypeArt/Passive_ExperienceGain"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("PrototypeArt/Passive_Magnetism"), Is.Not.Null);
            Assert.That(Resources.Load<Texture2D>("PrototypeArt/Passive_CurrencyGain"), Is.Not.Null);
            Assert.That(
                PrototypeLocalization.Get("hud.title", "LOCALIZATION_MISSING"),
                Is.EqualTo("조선 · Land of the Morning Calm"));
            var previousLocale = LocalizationSettings.SelectedLocale;
            var englishLocale = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier("en"));
            Assert.That(englishLocale, Is.Not.Null);
            LocalizationSettings.SelectedLocale = englishLocale;
            PrototypeLocalization.ClearCache();
            Assert.That(PrototypeLocalization.Get("hud.title", "LOCALIZATION_MISSING"),
                Is.EqualTo("Joseon · Land of the Morning Calm"));
            LocalizationSettings.SelectedLocale = previousLocale;
            PrototypeLocalization.ClearCache();

            var initialEnemies = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None);
            Assert.That(initialEnemies.Count(item => item.Behaviour == EnemyBehaviourType.InfantryContact), Is.GreaterThan(0));
            var enemySpearman = initialEnemies.First(item => item.Behaviour == EnemyBehaviourType.SpearThrust);
            var enemyArcher = initialEnemies.First(item => item.Behaviour == EnemyBehaviourType.ArcherProjectile);
            enemySpearman.GetComponent<Rigidbody2D>().position = progressionPosition(controller) + Vector3.right * 1f;
            enemyArcher.GetComponent<Rigidbody2D>().position = progressionPosition(controller) + Vector3.up * 4f;
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(enemySpearman.IsTelegraphVisible, Is.True);
            Assert.That(enemyArcher.IsTelegraphVisible, Is.True);
            yield return new WaitForSeconds(0.65f);
            Assert.That(controller.PooledEnemyProjectilesCreated, Is.GreaterThanOrEqualTo(1));
            enemySpearman.GetComponent<Rigidbody2D>().position = progressionPosition(controller) + Vector3.right * 9f;
            enemyArcher.GetComponent<Rigidbody2D>().position = progressionPosition(controller) + Vector3.up * 9f;

            var progression = controller.PlayerProgression;
            Assert.That(progression.Loadout.Weapons.Count, Is.EqualTo(1));
            Assert.That(progression.Loadout.Passives.Count, Is.EqualTo(1));
            progression.AddExperience(6);
            Assert.That(progression.IsSelecting, Is.True);
            Assert.That(progression.Choices.Length, Is.EqualTo(3));
            Assert.That(Time.timeScale, Is.Zero);
            var selectedChoice = progression.Choices[0];
            progression.Choose(0);
            Assert.That(progression.Loadout.GetLevel(selectedChoice.Definition.Id), Is.EqualTo(selectedChoice.NextLevel));
            Assert.That(progression.IsSelecting, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            Assert.That(controller.TrySpawnMiniBoss(), Is.True);
            var miniBoss = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)
                .First(item => item.IsMiniBoss);
            miniBoss.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 9999f), Time.time);
            yield return null;
            Assert.That(controller.IsMiniBossAlive, Is.False);
            Assert.That(controller.HasActiveRewardChest, Is.True);
            var rewardChest = controller.ActiveRewardChest;
            Assert.That(rewardChest.GetComponent<PrototypePulseVisual>(), Is.Not.Null);
            rewardChest.transform.position = progression.transform.position;
            yield return null;
            Assert.That(rewardChest.IsCollected, Is.True);
            Assert.That(controller.HasActiveRewardChest, Is.False);
            Assert.That(progression.IsChestRewardSelecting, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(progression.Choices, Is.Not.Empty);
            Assert.That(progression.Choices.All(choice =>
                choice.IsEvolution || progression.Loadout.GetLevel(choice.Definition.Id) > 0), Is.True);
            var rewardChoice = progression.Choices[0];
            var rewardPreviousLevel = progression.Loadout.GetLevel(rewardChoice.Definition.Id);
            progression.Choose(0);
            while (progression.IsChestRewardSelecting) progression.Choose(0);
            Assert.That(progression.IsSelecting, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(progression.Loadout.GetLevel(rewardChoice.Definition.Id),
                Is.GreaterThanOrEqualTo(rewardPreviousLevel + 1));
            var killsAfterMiniBoss = controller.Kills;
            var enemiesAfterMiniBoss = controller.EnemyCount;
            var pooledEnemiesAfterMiniBoss = controller.PooledEnemiesCreated;
            var pooledGemsAfterMiniBoss = controller.PooledGemsCreated;
            var activeGemsAfterMiniBoss = controller.ActiveGems;

            var spearId = new ContentId("weapon.spear");
            var bowId = new ContentId("weapon.bow");
            var expectedWeaponCount = controller.PlayerArsenal.ActiveWeaponCount;
            if (!controller.PlayerArsenal.HasWeapon(spearId))
            {
                Assert.That(controller.PlayerArsenal.AcquireOrUpgrade(spearId, true), Is.True);
                expectedWeaponCount++;
            }
            if (!controller.PlayerArsenal.HasWeapon(bowId))
            {
                Assert.That(controller.PlayerArsenal.AcquireOrUpgrade(bowId, true), Is.True);
                expectedWeaponCount++;
            }
            Assert.That(controller.PlayerArsenal.ActiveWeaponCount, Is.EqualTo(expectedWeaponCount));
            Assert.That(Object.FindFirstObjectByType<LinearMeleeWeapon>(), Is.Not.Null);
            var bow = Object.FindFirstObjectByType<BowProjectileWeapon>();
            Assert.That(bow, Is.Not.Null);
            Assert.That(
                Object.FindObjectsByType<PrototypeAttackTelegraph>(FindObjectsSortMode.None)
                    .Count(item => item.transform.parent == progression.transform),
                Is.EqualTo(progression.GetComponents<MonoBehaviour>().Count(component =>
                    component is LinearMeleeWeapon || component is BowProjectileWeapon || component is MatchlockWeapon)),
                "Every owned wind-up weapon has exactly one telegraph, including a matchlock obtained from a random reward.");

            yield return null;
            Assert.That(Object.FindFirstObjectByType<LinearMeleeWeapon>().IsTelegraphVisible, Is.False, "The natural spear thrust replaces the player's filled preparation box.");
            Assert.That(bow.IsTelegraphVisible, Is.True);
            yield return new WaitForSeconds(0.15f);
            Assert.That(bow.ProjectilesCreated, Is.GreaterThanOrEqualTo(1));
            Assert.That(playerAttackVisual.FeedbackCount, Is.GreaterThan(0));
            Assert.That(feedback.WeaponFeedbackCount, Is.GreaterThan(0));

            var swordId = new ContentId("weapon.sword");
            var evolvedSwordId = new ContentId("weapon.sword.evolved");
            Assert.That(controller.PlayerArsenal.HasWeapon(swordId), Is.True);
            Assert.That(controller.PlayerArsenal.Evolve(swordId, evolvedSwordId), Is.True);
            yield return null;

            Assert.That(controller.PlayerArsenal.HasWeapon(swordId), Is.False);
            Assert.That(controller.PlayerArsenal.HasWeapon(evolvedSwordId), Is.True);
            Assert.That(controller.PlayerArsenal.ActiveWeaponCount, Is.EqualTo(expectedWeaponCount));
            Assert.That(
                Object.FindObjectsByType<MeleeArcWeapon>(FindObjectsSortMode.None).Length,
                Is.EqualTo(1));

            // The following pool assertions exercise one controlled death/pickup, not live combat.
            controller.enabled = false;
            foreach (var weapon in controller.PlayerProgression.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            foreach (var arrow in Object.FindObjectsByType<ArrowProjectile>(FindObjectsSortMode.None)) arrow.Cancel();
            foreach (var actor in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None))
            { actor.enabled = false; actor.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero; }

            // Live weapon checks above may cause additional kills before this controlled pool check.
            // Freeze lingering effects and snapshot counters here, not before those live checks.
            Time.timeScale = 0f;
            killsAfterMiniBoss = controller.Kills;
            enemiesAfterMiniBoss = controller.EnemyCount;
            pooledEnemiesAfterMiniBoss = controller.PooledEnemiesCreated;
            pooledGemsAfterMiniBoss = controller.PooledGemsCreated;
            activeGemsAfterMiniBoss = controller.ActiveGems;
            var availableGemsBeforeControlledDeath = controller.AvailableGems;

            var enemy = Object.FindFirstObjectByType<EnemyActor>();
            Assert.That(enemy, Is.Not.Null);
            var droppedExperience = enemy.ExperienceValue;
            var experienceBeforePickup = progression.Experience;
            var fractionalExperienceBeforePickup = progression.FractionalExperience;
            var damageFlash = enemy.GetComponent<PrototypeDamageFlash>();
            Assert.That(damageFlash, Is.Not.Null);
            enemy.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 1f), Time.time);
            Assert.That(damageFlash.IsFlashing, Is.True);
            Assert.That(feedback.ActiveEffects, Is.GreaterThan(0));
            enemy.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 9999f), Time.time);
            yield return null;

            Assert.That(bow.ProjectilesCreated, Is.GreaterThanOrEqualTo(1));
            Assert.That(controller.Kills, Is.EqualTo(killsAfterMiniBoss + 1));
            Assert.That(controller.EnemyCount, Is.EqualTo(enemiesAfterMiniBoss - 1));
            Assert.That(controller.PooledEnemiesCreated, Is.EqualTo(pooledEnemiesAfterMiniBoss));
            Assert.That(controller.PooledGemsCreated, Is.EqualTo(pooledGemsAfterMiniBoss + (availableGemsBeforeControlledDeath == 0 ? 1 : 0)));
            Assert.That(controller.ActiveGems, Is.EqualTo(activeGemsAfterMiniBoss + 1));
            Assert.That(controller.AvailableGems, Is.EqualTo(Mathf.Max(0, availableGemsBeforeControlledDeath - 1)));
            Time.timeScale = 1f;

            var gem = Object.FindObjectsByType<ExperienceGem>(FindObjectsSortMode.None)
                .First(item => item.ExperienceValue == droppedExperience);
            Assert.That(gem, Is.Not.Null);
            Assert.That(gem.GetComponent<PrototypePulseVisual>(), Is.Not.Null);
            Assert.That(gem.ExperienceValue, Is.EqualTo(droppedExperience));
            gem.transform.position = progression.transform.position + Vector3.right * 2f;
            var distanceBeforeAttraction = Vector3.Distance(gem.transform.position, progression.transform.position);
            yield return new WaitForSeconds(0.1f);
            var distanceAfterAttraction = Vector3.Distance(gem.transform.position, progression.transform.position);
            Assert.That(distanceAfterAttraction, Is.LessThan(distanceBeforeAttraction));

            var pickupTimeout = Time.realtimeSinceStartup + 1f;
            while (gem.gameObject.activeSelf && Time.realtimeSinceStartup < pickupTimeout)
            {
                yield return null;
            }

            Assert.That(gem.gameObject.activeSelf, Is.False, "Experience gem did not reach the player in time.");
            var adjustedExperience = fractionalExperienceBeforePickup + droppedExperience * System.Math.Round(progression.ExperienceGainMultiplier, 6);
            Assert.That(progression.Experience, Is.EqualTo(experienceBeforePickup + (int)System.Math.Floor(adjustedExperience + .000000001d)));
            Assert.That(controller.PooledGemsCreated, Is.EqualTo(pooledGemsAfterMiniBoss + 1));
            Assert.That(controller.ActiveGems, Is.EqualTo(activeGemsAfterMiniBoss));
            Assert.That(controller.AvailableGems, Is.EqualTo(1));

            foreach (var actor in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)) actor.enabled = true;
            Assert.That(controller.TryBeginMainBossPhase(), Is.True);
            yield return null;
            Assert.That(controller.IsSurvivalComplete, Is.True);
            Assert.That(controller.HasMainBossSpawned, Is.True);
            Assert.That(controller.IsMainBossAlive, Is.True);
            Assert.That(controller.IsStageComplete, Is.False);
            Assert.That(controller.EnemyCount, Is.EqualTo(1));
            var mainBoss = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)
                .Single(item => item.IsMainBoss);
            Assert.That(mainBoss.Behaviour, Is.EqualTo(EnemyBehaviourType.BossCommander));
            Assert.That(mainBoss.BossPhase, Is.EqualTo(1));
            mainBoss.GetComponent<Rigidbody2D>().position = progressionPosition(controller) + Vector3.right * 5f;
            yield return new WaitForFixedUpdate();
            Assert.That(mainBoss.IsTelegraphVisible, Is.True);
            yield return new WaitForSeconds(0.8f);
            Assert.That(controller.ActiveEnemyProjectiles, Is.GreaterThanOrEqualTo(3));
            Assert.That(mainBoss.LastBossPatternShotCount, Is.EqualTo(3));
            mainBoss.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 1400f), Time.time);
            Assert.That(mainBoss.BossPhase, Is.EqualTo(2));
            mainBoss.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 1400f), Time.time);
            Assert.That(mainBoss.BossPhase, Is.EqualTo(3));
            mainBoss.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 99999f), Time.time);
            yield return null;
            Assert.That(controller.IsMainBossAlive, Is.False);
            Assert.That(controller.IsStageComplete, Is.True);
            Assert.That(controller.HasRunResult, Is.True);
            Assert.That(controller.Result.Outcome, Is.EqualTo(RunOutcome.Cleared));
            Assert.That(controller.CurrentFlowState, Is.EqualTo(GameFlowState.RunResult));
            Assert.That(controller.Result.Kills, Is.EqualTo(controller.Kills));
            Assert.That(controller.Result.Level, Is.EqualTo(progression.Level));
            Assert.That(Time.timeScale, Is.Zero);
            yield return null;
            Assert.That(telemetry.LastSnapshot, Is.Not.Null);
            Assert.That(telemetry.LastSnapshot.upgradeTimeline.Length, Is.GreaterThan(0));

            controller.ReturnToFrontend();
            while (PrototypeSceneTransition.IsBusy) yield return null;
            var frontend = Object.FindFirstObjectByType<PrototypeFrontendController>();
            Assert.That(frontend, Is.Not.Null);
            Assert.That(frontend.CurrentFlowState, Is.EqualTo(GameFlowState.Frontend));
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            ProfileSaveService.CreateDefault().RecordRun(new RunResult(RunOutcome.Defeated, 0f, 0, 1), 100);
            frontend.StartRun();
            while (PrototypeSceneTransition.IsBusy) yield return null;
            var defeatController = Object.FindFirstObjectByType<CombatPrototypeController>();
            Assert.That(defeatController, Is.Not.Null);
            defeatController.PlayerHealth.TakeDamage(
                new DamageRequest(null, CombatTeam.Enemy, 99999f), Time.time);
            yield return null;
            Assert.That(defeatController.HasRunResult, Is.False);
            Assert.That(defeatController.HasPendingRevive, Is.True);
            Assert.That(defeatController.TryPurchaseRevive(), Is.True);
            Assert.That(defeatController.HasUsedRevive, Is.True);
            Assert.That(defeatController.IsReviveAvailable, Is.False);
            Assert.That(defeatController.PlayerHealth.IsAlive, Is.True);
            Assert.That(defeatController.PlayerHealth.NormalizedHealth, Is.EqualTo(0.5f).Within(0.001f));
            defeatController.PlayerHealth.TakeDamage(
                new DamageRequest(null, CombatTeam.Enemy, 99999f), Time.time + 3f);
            yield return null;
            Assert.That(defeatController.HasRunResult, Is.True);
            Assert.That(defeatController.Result.Outcome, Is.EqualTo(RunOutcome.Defeated));
            Assert.That(defeatController.CurrentFlowState, Is.EqualTo(GameFlowState.RunResult));
            Assert.That(Time.timeScale, Is.Zero);

            defeatController.RestartRun();
            while (PrototypeSceneTransition.IsBusy) yield return null;
            var restartedController = Object.FindFirstObjectByType<CombatPrototypeController>();
            Assert.That(restartedController, Is.Not.Null);
            Assert.That(restartedController.HasRunResult, Is.False);
            Assert.That(restartedController.CurrentFlowState, Is.EqualTo(GameFlowState.Playing));
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Sandbox_AllTemporaryWeaponsCanEvolveWithoutChangingSlotCount()
        {
            UnlockImjinWeaponsForFixture();
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single);
            yield return null;

            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            Assert.That(controller, Is.Not.Null);
            var arsenal = controller.PlayerArsenal;
            Assert.That(arsenal, Is.Not.Null);

            var sources = new[]
            {
                new ContentId("weapon.spear"),
                new ContentId("weapon.bow"),
                new ContentId("weapon.matchlock")
            };
            var evolved = new[]
            {
                new ContentId("weapon.spear.evolved"),
                new ContentId("weapon.bow.evolved"),
                new ContentId("weapon.matchlock.evolved")
            };

            for (var i = 0; i < sources.Length; i++)
                Assert.That(arsenal.AcquireOrUpgrade(sources[i], true), Is.True);
            Assert.That(arsenal.ActiveWeaponCount, Is.EqualTo(4));

            for (var i = 0; i < sources.Length; i++)
                Assert.That(arsenal.Evolve(sources[i], evolved[i]), Is.True);
            yield return null;

            Assert.That(arsenal.ActiveWeaponCount, Is.EqualTo(4));
            for (var i = 0; i < sources.Length; i++)
            {
                Assert.That(arsenal.HasWeapon(sources[i]), Is.False);
                Assert.That(arsenal.HasWeapon(evolved[i]), Is.True);
            }
            Assert.That(Object.FindObjectsByType<LinearMeleeWeapon>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<BowProjectileWeapon>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<MatchlockWeapon>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Sandbox_CollectiblesAndOverlappingMiniBossesPersistWithoutDoubleSaving()
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single);
            yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            controller.SetPaused(true);
            var pickup = controller.SpawnCollectiblePickup(Vector3.right * 20f, 352);
            Assert.That(pickup, Is.Not.Null);
            Assert.That(pickup.CollectNow(), Is.True);
            Assert.That(pickup.CollectNow(), Is.False);
            Assert.That(ProfileSaveService.CreateDefault().Load().HasCollectible(352), Is.True);
            var duplicate = controller.SpawnCollectiblePickup(Vector3.right * 20f, 352);
            Assert.That(duplicate.CollectNow(), Is.True);
            Assert.That(controller.RunDuplicateCurrency, Is.EqualTo(10));

            Assert.That(controller.TrySpawnMiniBoss(), Is.True);
            Assert.That(controller.TrySpawnMiniBoss(1), Is.True);
            Assert.That(controller.TrySpawnMiniBoss(1), Is.False);
            Assert.That(controller.MiniBossSpawnCount, Is.EqualTo(2));
            var bosses = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Where(enemy => enemy.IsMiniBoss).ToArray();
            Assert.That(bosses.Length, Is.EqualTo(2));
            bosses[0].Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 999999f), Time.time);
            Assert.That(controller.IsMiniBossAlive, Is.True);
            bosses[1].Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 999999f), Time.time);
            Assert.That(controller.IsMiniBossAlive, Is.False);
            Assert.That(Object.FindObjectsByType<RewardChest>(FindObjectsSortMode.None).Length, Is.EqualTo(2));

            Assert.That(controller.TryBeginMainBossPhase(), Is.True);
            var mainBoss = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Single(enemy => enemy.IsMainBoss);
            // Occupy the temporary file path to simulate a real storage failure without touching the user's save.
            var blockedTemporaryPath = ProfileSaveService.DefaultSavePath + ".tmp";
            System.IO.Directory.CreateDirectory(blockedTemporaryPath);
            mainBoss.Health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 999999f), Time.time);
            Assert.That(controller.HasPendingResultSave, Is.True);
            Assert.That(ProfileSaveService.CreateDefault().Load().TotalRuns, Is.Zero);
            Assert.That(controller.SaveErrorMessage, Is.Not.Empty);
            controller.ReturnToFrontend();
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Sandbox_Combat"));
            Assert.That(PrototypeSceneTransition.IsBusy, Is.False);
            System.IO.Directory.Delete(blockedTemporaryPath);
            Assert.That(controller.TrySaveRunResult(), Is.True);
            Assert.That(controller.HasPendingResultSave, Is.False);
            Assert.That(controller.RunCollectibles.Any(entry => entry.Source == CollectibleRewardSource.ChapterBoss), Is.True);
            var saved = ProfileSaveService.CreateDefault().Load();
            var bossReward = controller.RunCollectibles.Single(entry => entry.Source == CollectibleRewardSource.ChapterBoss);
            Assert.That(saved.HasCollectible(bossReward.Index), Is.True);
            Assert.That(saved.HasCollectible(352), Is.True);
            Assert.That(controller.TrySaveRunResult(), Is.True);
            Assert.That(ProfileSaveService.CreateDefault().Load().TotalRuns, Is.EqualTo(saved.TotalRuns));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Characters_StartWithOnePassiveAndReceiveEachFiveLevelGrowthOnce()
        {
            for (var character = 0; character < 4; character++)
            {
                var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":8,\"unlockedCharacterMask\":15,\"selectedCharacterIndex\":" + character + "}");
                ProfileSaveService.CreateDefault().Save(profile);
                Time.timeScale = 1f;
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single);
                yield return null;
                var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
                controller.SetPaused(true);
                var progression = controller.PlayerProgression;
                Assert.That(progression.Loadout.Passives.Count, Is.EqualTo(1));
                Assert.That(progression.StartingPassiveId, Is.EqualTo(TemporaryCharacterCatalog.Get(character).StartingPassiveId));
                while (progression.Level < 11)
                {
                    progression.AddExperience(progression.RequiredExperience - progression.Experience);
                    while (progression.IsSelecting) progression.Choose(0);
                }
                Assert.That(progression.CharacterGrowthBonuses, Is.EqualTo(progression.Level / 5));
                Assert.That(progression.CharacterGrowthBonuses, Is.EqualTo(2));
            }
        }

        [UnityTest]
        public IEnumerator Campaign_ClearPersistsAndUnlocksNextStage()
        {
            new StageSelectionService(ProfileSaveService.CreateDefault()).Select(2);
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single);
            yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            Assert.That(controller.StageId, Is.EqualTo("stage.chapter01.01"));
            Assert.That(controller.IsShowingStageIntro, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            controller.DismissStageIntro();
            controller.SetPaused(true);
            Assert.That(controller.TryBeginMainBossPhase(), Is.True);
            Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).Single(enemy => enemy.IsMainBoss).Health.TakeDamage(
                new DamageRequest(null, CombatTeam.Player, 999999f), Time.time);
            Assert.That(controller.HasPendingResultSave, Is.False);
            var saved = ProfileSaveService.CreateDefault().Load();
            Assert.That(saved.HasStageCleared(2), Is.True);
            Assert.That(saved.IsStageUnlocked(3), Is.True);
            Assert.That(saved.IsStageUnlocked(4), Is.False);
            Assert.That(controller.RunCollectibles.Any(entry => entry.Source == CollectibleRewardSource.ChapterBoss), Is.False);
            controller.ReturnToFrontend();
            while (PrototypeSceneTransition.IsBusy) yield return null;
            Assert.That(Object.FindFirstObjectByType<PrototypeFrontendController>().TrySelectStage(3), Is.True);
        }

        [UnityTest]
        public IEnumerator Revival_SaveFailureKeepsCurrencyAndSuccessfulRetryCannotChargeTwice()
        {
            var service = ProfileSaveService.CreateDefault();
            service.RecordRun(new RunResult(RunOutcome.Defeated, 1f, 0, 1), 98);
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single);
            yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            controller.PlayerHealth.RestoreFull();
            controller.PlayerHealth.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 999999f), Time.time);
            Assert.That(controller.CurrentFlowState, Is.EqualTo(GameFlowState.ReviveSelection));
            System.IO.Directory.CreateDirectory(service.SavePath + ".tmp");
            Assert.That(controller.TryPurchaseRevive(), Is.False);
            Assert.That(service.Load().TemporaryCurrency, Is.EqualTo(100));
            Assert.That(controller.HasPendingRevive, Is.True);
            System.IO.Directory.Delete(service.SavePath + ".tmp");
            Assert.That(controller.TryPurchaseRevive(), Is.True);
            Assert.That(service.Load().TemporaryCurrency, Is.EqualTo(50));
            Assert.That(controller.TryPurchaseRevive(), Is.False);
            Assert.That(service.Load().TemporaryCurrency, Is.EqualTo(50));
            controller.PlayerHealth.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 999999f), Time.time + 3f);
            Assert.That(controller.HasRunResult, Is.True);
            Assert.That(controller.HasPendingRevive, Is.False);
        }

        [UnityTest]
        public IEnumerator Revival_InsufficientCurrencyCanDeclineWithoutCharging()
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single);
            yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            // Isolate the revive-flow assertion from a spawn-frame enemy hit and its brief immunity.
            controller.PlayerHealth.RestoreFull();
            Assert.That(controller.PlayerHealth.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 999999f), Time.time).Killed, Is.True);
            Assert.That(controller.HasPendingRevive, Is.True);
            Assert.That(controller.TryPurchaseRevive(), Is.False);
            Assert.That(ProfileSaveService.CreateDefault().Load().TemporaryCurrency, Is.Zero);
            controller.DeclineRevive();
            Assert.That(controller.Result.Outcome, Is.EqualTo(RunOutcome.Defeated));
            Assert.That(controller.HasUsedRevive, Is.False);
            Assert.That(controller.HasPendingResultSave, Is.False);
        }

        [UnityTest]
        public IEnumerator Campaign_NewEnemyBehavioursTelegraphThenChargeOrFireThreeShots()
        {
            new StageSelectionService(ProfileSaveService.CreateDefault()).Select(2);
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat", LoadSceneMode.Single);
            yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            controller.DismissStageIntro();
            // Campaign starts now intentionally omit late-wave chargers and volley archers.
            // Spawn those actual stage definitions in their unlocked wave for this isolated AI check.
            controller.enabled = false;
            var privateFields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var definition = (PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", privateFields).GetValue(controller);
            var timeline = (Joseon.Gameplay.Stage.WaveTimeline)typeof(CombatPrototypeController).GetField("waveTimeline", privateFields).GetValue(controller);
            timeline.Advance(360f);
            var spawn = typeof(CombatPrototypeController).GetMethod("SpawnEnemy", privateFields);
            foreach (var type in new[] { EnemyBehaviourType.Charger, EnemyBehaviourType.BurstArcher })
                spawn.Invoke(controller, new object[] { 0f, 9f, timeline.CurrentSegment, definition.EnemyPool.Single(enemy => enemy.Behaviour == type) });
            var enemies = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None);
            var charger = enemies.First(enemy => enemy.Behaviour == EnemyBehaviourType.Charger);
            var burst = enemies.First(enemy => enemy.Behaviour == EnemyBehaviourType.BurstArcher);
            // Isolate enemy AI: an automatic sword kill would return and reuse the charged actor from the pool.
            foreach (var weapon in controller.PlayerProgression.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>())
                ((Behaviour)weapon).enabled = false;
            var origin = controller.PlayerProgression.transform.position;
            charger.transform.position = origin + Vector3.right * 2.5f;
            burst.transform.position = origin + Vector3.up * 4f;
            charger.GetComponent<Rigidbody2D>().position = charger.transform.position;
            burst.GetComponent<Rigidbody2D>().position = burst.transform.position;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(charger.IsTelegraphVisible, Is.True);
            Assert.That(burst.IsTelegraphVisible, Is.True);
            yield return new WaitForSeconds(1f);
            Assert.That(controller.ActiveEnemyProjectiles, Is.GreaterThanOrEqualTo(3));
            Assert.That(Vector2.Distance(charger.transform.position, controller.PlayerProgression.transform.position), Is.LessThan(2f),
                $"charge={charger.transform.position}, player={controller.PlayerProgression.transform.position}, health={charger.Health.CurrentHealth}, active={charger.gameObject.activeSelf}, kills={controller.Kills}");
        }

        private static Vector3 progressionPosition(CombatPrototypeController controller)
        {
            return controller.PlayerProgression.transform.position;
        }
    }
}
