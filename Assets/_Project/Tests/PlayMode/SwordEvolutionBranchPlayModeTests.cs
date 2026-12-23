using System.Collections;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Pickups;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Joseon.Core.Tests
{
    public sealed class SwordEvolutionBranchPlayModeTests
    {
        private GameObject owner;
        private CombatPrototypeController controller;
        private PlayerProgression progression;
        private PlayerArsenal arsenal;
        private WeaponEvolutionData special, ordinary;
        private string previousSavePath;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        [SetUp] public void IsolateSave()
        {
            previousSavePath = ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "JoseonSwordBranches", System.Guid.NewGuid().ToString("N"), "profile.json");
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (owner != null) Object.Destroy(owner); Time.timeScale = 1;
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Frontend_Prototype");
            yield return null;
            ProfileSaveService.EditorTestSavePath = previousSavePath;
        }
        private IEnumerator Setup()
        {
            Time.timeScale = 1;
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Sandbox_Combat");
            // Scene-load completion precedes Start on some test-runner frames.
            yield return null;
            controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true); controller.enabled = false;
            Assert.That(controller.World, Is.Not.Null);
            var stage = (PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", Private).GetValue(controller);
            special = stage.EvolutionPool.Single(recipe => recipe.EvolvedWeapon.Id.Value == "weapon.sword.evolved");
            ordinary = stage.EvolutionPool.Single(recipe => recipe.EvolvedWeapon.Id.Value == "weapon.sword.long");
            owner = new GameObject("Actual sword branch choices");
            var open = false;
            for (var i = 0; i < 256; i++)
            {
                var point = new Vector2(10000 + i % 16 * 4, 10000 + i / 16 * 4);
                if (!StageWorld.Current.Traversal.IsWalkable(point, .8f) || !StageWorld.Current.Traversal.HasClearLine(point, point + Vector2.right * 6, .8f)) continue;
                owner.transform.position = point; open = true; break;
            }
            Assert.That(open, Is.True, "Fixture needs a clear forward corridor in the actual repeating map.");
            var definition = TemporaryCharacterCatalog.Get(0);
            owner.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
            var motor = owner.AddComponent<PlayerMotor>(); motor.enabled = false; owner.GetComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            owner.AddComponent<PlayerSpriteFacingVisual>().InitializeForCharacter(definition); owner.AddComponent<PlayerAttackVisual>();
            var health = owner.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 1000);
            arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(special.SourceWeapon, new WeaponData[0], new[] { special, ordinary });
            owner.GetComponent<MeleeArcWeapon>().enabled = false;
            progression = owner.AddComponent<PlayerProgression>();
            progression.Initialize(motor, arsenal, health, new ExperienceCurve(new[] { 10, 10, 10, 10, 10 }), special.SourceWeapon,
                new WeaponData[0], new[] { special.RequiredPassive, special.AdditionalRequiredPassive }, new[] { special, ordinary });
            for (var i = 1; i < 4; i++) { progression.Loadout.TryApply(special.SourceWeapon.ToUpgradeDefinition(), out _); arsenal.AcquireOrUpgrade(special.SourceWeapon.Id, false); }
            for (var i = 0; i < 2; i++) { progression.Loadout.TryApply(special.RequiredPassive.ToUpgradeDefinition(), out _); progression.Loadout.TryApply(special.AdditionalRequiredPassive.ToUpgradeDefinition(), out _); }
        }
        private void Choose(string id)
        {
            var index = System.Array.FindIndex(progression.Choices, choice => choice.Definition.Id.Value == id);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), id); progression.Choose(index);
        }
        private void SpawnScheduledPickup(int kills, Vector3 position)
        {
            // Keep unrelated collectible rolls from consuming the exact pool object being checked.
            var previousRandom = Random.state;
            try
            {
                for (var seed = 0; seed < 10000; seed++)
                { Random.InitState(seed); if (Random.value <= .99f) continue; Random.InitState(seed); break; }
                typeof(CombatPrototypeController).GetField("kills", Private).SetValue(controller, kills);
                typeof(CombatPrototypeController).GetMethod("TrySpawnFieldPickup", Private).Invoke(controller, new object[] { position });
            }
            finally { Random.state = previousRandom; }
        }

        [UnityTest] public IEnumerator ActualFourTwoChoicesRemainHwandoThenFiveThreeOffersLongswordAndTwoRealSlashes()
        {
            yield return Setup(); progression.AddExperience(30);
            Assert.That(progression.Choices.Any(choice => choice.IsEvolution), Is.False);
            Assert.That(progression.Choices.Single(choice => choice.Definition.Id == special.SourceWeapon.Id).DisplayTitle, Is.EqualTo("환도"));
            Choose("weapon.sword"); Assert.That(progression.Loadout.GetLevel(special.SourceWeapon.Id), Is.EqualTo(5));
            Assert.That(progression.Choices.Any(choice => choice.IsEvolution), Is.False, "Attack is still only Lv2.");
            Choose("passive.attack_power"); Assert.That(progression.Choices[0].Evolution.Id, Is.EqualTo(ordinary.Id));
            Assert.That(progression.Choices.Any(choice => choice.IsEvolution && choice.Evolution.Id == special.Id), Is.False);
            var source = owner.GetComponent<MeleeArcWeapon>(); var range = source.Range; var damage = source.Damage;
            Choose("weapon.sword.long"); Time.timeScale = 0;
            var weapon = owner.GetComponents<MeleeArcWeapon>().Single(item => item.enabled);
            Assert.That(weapon.Range, Is.EqualTo(range * 1.5f).Within(.001f)); Assert.That(weapon.Damage, Is.EqualTo(damage).Within(.001f));
            Assert.That(progression.Loadout.Weapons.Count, Is.EqualTo(1)); Assert.That(owner.GetComponent<PlayerSpriteFacingVisual>().UsesSaingeom, Is.False);
            var target = new GameObject("Two slash target"); target.transform.SetParent(owner.transform, false); target.transform.position = owner.transform.position + Vector3.right;
            target.AddComponent<CircleCollider2D>().radius = .1f; var health = target.AddComponent<Health>(); health.Initialize(CombatTeam.Enemy, 1000);
            var duplicate = new GameObject("Second collider"); duplicate.transform.SetParent(target.transform, false); duplicate.AddComponent<CircleCollider2D>().radius = .08f;
            Physics2D.SyncTransforms(); var count = 0; weapon.Attacked += () => count++;
            weapon.Attack(); Assert.That(count, Is.EqualTo(1)); Assert.That(health.CurrentHealth, Is.EqualTo(1000 - damage).Within(.001f));
            yield return new WaitForSecondsRealtime(.35f); Assert.That(count, Is.EqualTo(1)); Assert.That(weapon.HasPendingRepeat, Is.True);
            Time.timeScale = 1; yield return new WaitForSeconds(MeleeArcWeapon.DoubleSlashDelay + .04f);
            Assert.That(count, Is.EqualTo(2)); Assert.That(health.CurrentHealth, Is.EqualTo(1000 - damage * 2).Within(.001f));
            Assert.That(weapon.HasPendingRepeat, Is.False); Assert.That(owner.GetComponent<PlayerAttackVisual>().FeedbackCount, Is.EqualTo(2));
            Assert.That(owner.GetComponent<PlayerSpriteFacingVisual>().IsSpriteAttacking, Is.True, "The second slash replays the primary attack frames.");
            weapon.Attack(); weapon.enabled = false; Assert.That(weapon.HasPendingRepeat, Is.False);
            yield return new WaitForSeconds(.35f); Assert.That(count, Is.EqualTo(3), "Disabling cancels the pending second hit.");
        }

        [UnityTest] public IEnumerator ActualSaingeomChoiceRequiresLuckThreeThenWaveTravelsAndLightningAppears()
        {
            yield return Setup(); progression.AddExperience(30); Choose("weapon.sword"); Choose("passive.attack_power");
            Assert.That(progression.Choices.Any(choice => choice.IsEvolution && choice.Evolution.Id == special.Id), Is.False);
            Choose("passive.luck"); Time.timeScale = 0; progression.AddExperience(progression.RequiredExperience);
            Assert.That(progression.Loadout.GetLevel(special.SourceWeapon.Id), Is.EqualTo(5));
            Assert.That(progression.Loadout.GetLevel(special.RequiredPassive.Id), Is.EqualTo(3));
            Assert.That(progression.Loadout.GetLevel(special.AdditionalRequiredPassive.Id), Is.EqualTo(3));
            Assert.That(progression.Choices[0].Evolution.Id, Is.EqualTo(special.Id)); Choose("weapon.sword.evolved"); Time.timeScale = 0;
            var weapon = owner.GetComponents<MeleeArcWeapon>().Single(item => item.enabled);
            Assert.That(weapon.HasAlternatingStrikes && weapon.IsSaingeom, Is.True); Assert.That(weapon.StrikesPerAttack, Is.EqualTo(1));
            weapon.Attack(); weapon.Attack(); var wave = weapon.LastSpecialStrike; var start = wave.Position;
            Time.timeScale = 1; yield return new WaitForSeconds(.08f);
            Assert.That(wave.Position.x, Is.GreaterThan(start.x + .1f), "The actual elected Saingeom launches a travelling wave.");
            Time.timeScale = 0; weapon.Attack(); weapon.Attack(); var lightning = weapon.LastSpecialStrike;
            Assert.That(lightning.Kind, Is.EqualTo(SaingeomStrikeKind.Lightning));
            Time.timeScale = 1; yield return new WaitForSeconds(.24f);
            Assert.That(lightning.LightningImpacts, Is.EqualTo(1)); Assert.That(lightning.IsLightningVisible(0), Is.True);
            Assert.That(owner.GetComponent<PlayerSpriteFacingVisual>().UsesSaingeom, Is.True);
            Assert.That(progression.Loadout.Weapons.Count, Is.EqualTo(1));
        }

        [UnityTest] public IEnumerator SmallCurrencyDropReusesPoolWithoutShrinkingHealingMagnetOrChest()
        {
            yield return Setup(); var position = new Vector3(8000, 8000);
            SpawnScheduledPickup(5, position);
            var coin = controller.GetComponentsInChildren<FieldPickup>().Single(item => item.PickupType == FieldPickupType.Currency);
            Assert.That(coin.GetComponent<SpriteRenderer>().bounds.size.y, Is.EqualTo(.22f).Within(.001f)); Assert.That(coin.Amount, Is.EqualTo(3));
            Assert.That(coin.GetComponent<PrototypeGroundMarker>().WorldSize.x, Is.EqualTo(.28f)); Assert.That(coin.CollectNow(), Is.True);
            SpawnScheduledPickup(16, position);
            var heal = controller.GetComponentsInChildren<FieldPickup>().Single(item => item.PickupType == FieldPickupType.Healing);
            Assert.That(heal, Is.SameAs(coin)); Assert.That(heal.GetComponent<SpriteRenderer>().bounds.size.y, Is.EqualTo(.58f).Within(.001f));
            Assert.That(heal.GetComponent<PrototypeGroundMarker>().WorldSize.x, Is.EqualTo(.72f)); Assert.That(heal.CollectNow(), Is.True);
            SpawnScheduledPickup(24, position);
            var magnet = controller.GetComponentsInChildren<FieldPickup>().Single(item => item.PickupType == FieldPickupType.ExperienceMagnet);
            Assert.That(magnet.GetComponent<SpriteRenderer>().bounds.size.y, Is.EqualTo(.58f).Within(.001f));
            typeof(CombatPrototypeController).GetMethod("SpawnRewardChest", Private).Invoke(controller, new object[] { position });
            Assert.That(controller.GetComponentsInChildren<RewardChest>().Single().GetComponent<SpriteRenderer>().bounds.size.y, Is.EqualTo(.7f).Within(.001f));
            typeof(CombatPrototypeController).GetMethod("SpawnExperienceGem", Private).Invoke(controller, new object[] { position, 1 });
            Assert.That(controller.GetComponentsInChildren<ExperienceGem>().Single().GetComponent<SpriteRenderer>().bounds.size.y, Is.EqualTo(.34f).Within(.001f));
        }
    }
}
