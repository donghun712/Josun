using System.Collections;
using System.Linq;
using System.Reflection;
using Joseon.Core.Content;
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
    public sealed class TutorialPoisonShieldPlayModeTests
    {
        private string previousPath;
        [SetUp] public void IsolateSave()
        {
            previousPath = ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "JoseonPoisonShield", System.Guid.NewGuid().ToString("N"), "profile.json");
            var profile = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":8,\"selectedStageIndex\":1}");
            ProfileSaveService.CreateDefault().Save(profile);
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = 1; yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            ProfileSaveService.EditorTestSavePath = previousPath;
        }
        private IEnumerator LoadFrozenWorld()
        {
            Time.timeScale = 1; yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var c = Object.FindFirstObjectByType<CombatPrototypeController>(); c.DismissStageIntro();
            foreach (var weapon in c.PlayerProgression.GetComponents<MonoBehaviour>().OfType<IWeaponRuntime>()) ((Behaviour)weapon).enabled = false;
            c.PlayerProgression.GetComponent<PlayerMotor>().enabled = false;
            foreach (var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)) enemy.enabled = false;
            c.enabled = false; Time.timeScale = 0;
        }
        [UnityTest] public IEnumerator PursuitAndGoryeoGuideRenderTwoLinesInsideBoxWithoutPreviewHeader()
        {
            yield return LoadFrozenWorld(); var c = Object.FindFirstObjectByType<CombatPrototypeController>();
            Assert.That(PrototypeLocalization.Get("tutorial.wihwado.pursuit_hint", ""), Does.Contain("명나라").Or.Contain("Ming"));
            if (!Application.isBatchMode) { yield return new WaitForEndOfFrame(); Capture("Reports/Tutorial_Guide_Ming_Pursuit.png"); }
            c.TutorialProgress.Advance(120); Assert.That(c.TutorialProgress.Phase, Is.EqualTo(Joseon.Gameplay.Stage.TutorialBattlePhase.GoryeoBattle));
            Assert.That(PrototypeLocalization.Get("tutorial.wihwado.battle_hint", ""), Does.Contain("100"));
            if (!Application.isBatchMode) { yield return new WaitForEndOfFrame(); Capture("Reports/Tutorial_Guide_Goryeo_Battle.png"); }
            yield return null;
        }
        [UnityTest] public IEnumerator ActualGarlicAndDokkaebiShieldPersistWhilePausedAndBreakPushesNearbySoldier()
        {
            yield return LoadFrozenWorld(); var c = Object.FindFirstObjectByType<CombatPrototypeController>();
            var stage = (PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(c);
            var arsenal = c.PlayerArsenal; var fire = new ContentId("weapon.fire"); var shieldId = new ContentId("weapon.shield");
            var loadout = c.PlayerProgression.Loadout;
            var shieldDefinition = stage.WeaponPool.Single(w => w.Id == shieldId).ToUpgradeDefinition();
            for (var i = 0; i < 5; i++)
            {
                Assert.That(arsenal.AcquireOrUpgrade(shieldId, i == 0), Is.True);
                Assert.That(loadout.TryApply(shieldDefinition, out _), Is.True);
            }
            var shield = c.PlayerProgression.GetComponent<RegeneratingShieldWeapon>();
            Assert.That(shield.IsDokkaebi, Is.False); Assert.That(shield.CurrentMotifOpacity, Is.Zero);
            Assert.That(loadout.Weapons.Single(w => w.Id == shieldId).IconId, Is.EqualTo("weapon.shield"));
            var shieldRecipe = stage.EvolutionPool.Single(r => r.Id.Value == "evolution.shield");
            for (var i = 0; i < 3; i++) Assert.That(loadout.TryApply(shieldRecipe.RequiredPassive.ToUpgradeDefinition(), out _), Is.True);
            Assert.That(shield.IsDokkaebi, Is.False, "Meeting requirements does not auto-evolve.");
            var slots = arsenal.ActiveWeaponCount;
            c.PlayerProgression.AddExperience(Mathf.CeilToInt(c.PlayerProgression.RequiredExperience / c.PlayerProgression.ExperienceGainMultiplier));
            Assert.That(c.PlayerProgression.Choices[0].IsEvolution, Is.True);
            Assert.That(c.PlayerProgression.Choices[0].Evolution.Id, Is.EqualTo(shieldRecipe.Id));
            if (!Application.isBatchMode) { yield return new WaitForEndOfFrame(); Capture("Reports/Dokkaebi_Shield_Evolution_Choice.png"); }
            c.PlayerProgression.Choose(0); yield return null;
            Assert.That(c.PlayerProgression.IsSelecting, Is.False); Assert.That(shield.IsDokkaebi, Is.True);
            Assert.That(shield.CurrentMotifOpacity, Is.EqualTo(.10f)); Assert.That(shield.IsReady, Is.True);
            Assert.That(arsenal.ActiveWeaponCount, Is.EqualTo(slots));
            Assert.That(c.PlayerProgression.GetComponents<RegeneratingShieldWeapon>().Length, Is.EqualTo(1));
            Assert.That(loadout.Weapons.Single(w => w.Id == shieldRecipe.EvolvedWeapon.Id).IconId, Is.EqualTo("weapon.shield.dokkaebi"));
            Assert.That(arsenal.AcquireOrUpgrade(fire, true), Is.True);
            var recipe = stage.EvolutionPool.Single(r => r.Id.Value == "evolution.fire");
            for (var i = 0; i < 5; i++) Assert.That(loadout.TryApply(recipe.SourceWeapon.ToUpgradeDefinition(), out _), Is.True);
            for (var i = 0; i < 3; i++) Assert.That(loadout.TryApply(recipe.RequiredPassive.ToUpgradeDefinition(), out _), Is.True);
            Assert.That(loadout.TryEvolve(recipe.ToEvolutionDefinition()), Is.True);
            Assert.That(arsenal.Evolve(fire, recipe.EvolvedWeapon.Id), Is.True);
            yield return null; // Destroyed fire component has been removed before querying its replacement.
            var areaWeapon = c.PlayerProgression.GetComponents<AreaWeapon>().Single(w => w.TelemetryId == "weapon.fire.evolved");
            var area = areaWeapon.FireImmediate(); var effect = area.GetComponent<WeaponEffectVisual>();
            area.Advance(.3f); Assert.That(effect.IsPoison, Is.True); Assert.That(effect.VisibleFlameCount, Is.Zero);
            Assert.That(effect.VisiblePoisonMoteCount, Is.EqualTo(9)); var pulses = area.DamagePulses;
            yield return null; Assert.That(area.DamagePulses, Is.EqualTo(pulses)); Assert.That(shield.RegenerationCount, Is.Zero);
            if (!Application.isBatchMode)
            {
                yield return new WaitForEndOfFrame(); Capture("Reports/Garlic_Dokkaebi_Shield_InGame.png");
                // An unobstructed render proves the faint motif and poison palette, not just their state.
                foreach (var hud in Object.FindObjectsByType<CombatPrototypeHud>(FindObjectsSortMode.None)) hud.enabled = false;
                foreach (var cinematic in Object.FindObjectsByType<PrototypeStageCinematics>(FindObjectsSortMode.None)) cinematic.enabled = false;
                Camera.main.orthographicSize = 3.5f;
                yield return new WaitForEndOfFrame(); Capture("Reports/Garlic_Dokkaebi_Shield_EffectsOnly.png");
            }
            var enemy = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None).First();
            enemy.transform.position = c.PlayerProgression.transform.position + Vector3.right * .6f;
            enemy.GetComponent<Rigidbody2D>().position = enemy.transform.position; Physics2D.SyncTransforms();
            var hp = enemy.Health.CurrentHealth; var playerHp = c.PlayerHealth.CurrentHealth;
            var result = c.PlayerHealth.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 20), Time.time + 1);
            Assert.That(result.Blocked, Is.True); Assert.That(c.PlayerHealth.CurrentHealth, Is.EqualTo(playerHp));
            Assert.That(enemy.KnockbackRemaining, Is.EqualTo(.25f)); Assert.That(enemy.Health.CurrentHealth, Is.EqualTo(hp));
            Assert.That(shield.TryBlock(), Is.False); var remaining = shield.RemainingSeconds;
            yield return null; Assert.That(shield.RemainingSeconds, Is.EqualTo(remaining));
            if (!Application.isBatchMode) { yield return new WaitForEndOfFrame(); Capture("Reports/Dokkaebi_Shield_Break_InGame.png"); }
            shield.Advance(12); Assert.That(shield.IsReady, Is.True); shield.Advance(1000); Assert.That(shield.RegenerationCount, Is.EqualTo(1));
            areaWeapon.enabled = false; Assert.That(area.IsActiveEffect, Is.False);
        }
        [UnityTest] public IEnumerator ActualEvolutionChoicePreservesConsumedShieldTimerWithoutAddingACharge()
        {
            yield return LoadFrozenWorld(); var c = Object.FindFirstObjectByType<CombatPrototypeController>();
            var stage = (PrototypeStageData)typeof(CombatPrototypeController).GetField("stageData", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(c);
            var recipe = stage.EvolutionPool.Single(r => r.Id.Value == "evolution.shield"); var progression = c.PlayerProgression;
            for (var i = 0; i < 5; i++)
            {
                Assert.That(c.PlayerArsenal.AcquireOrUpgrade(recipe.SourceWeapon.Id, i == 0), Is.True);
                Assert.That(progression.Loadout.TryApply(recipe.SourceWeapon.ToUpgradeDefinition(), out _), Is.True);
            }
            for (var i = 0; i < 3; i++) Assert.That(progression.Loadout.TryApply(recipe.RequiredPassive.ToUpgradeDefinition(), out _), Is.True);
            var shield = progression.GetComponent<RegeneratingShieldWeapon>();
            Assert.That(shield.IsDokkaebi, Is.False); Assert.That(shield.TryBlock(), Is.True); shield.Advance(3f);
            var remaining = shield.RemainingSeconds; var cooldown = shield.Cooldown;
            progression.AddExperience(Mathf.CeilToInt(progression.RequiredExperience / progression.ExperienceGainMultiplier));
            Assert.That(progression.Choices[0].Evolution.Id, Is.EqualTo(recipe.Id)); progression.Choose(0); yield return null;
            Assert.That(progression.GetComponent<RegeneratingShieldWeapon>(), Is.SameAs(shield));
            Assert.That(progression.GetComponents<RegeneratingShieldWeapon>().Length, Is.EqualTo(1));
            Assert.That(shield.IsDokkaebi, Is.True); Assert.That(shield.IsReady, Is.False);
            Assert.That(shield.RemainingSeconds, Is.EqualTo(remaining)); Assert.That(shield.Cooldown, Is.EqualTo(cooldown));
            Assert.That(shield.BlockCount, Is.EqualTo(1)); Assert.That(shield.RegenerationCount, Is.Zero);
            Assert.That(shield.TryBlock(), Is.False); Assert.That(c.PlayerArsenal.AcquireOrUpgrade(recipe.SourceWeapon.Id, true), Is.False);
            shield.Advance(remaining); Assert.That(shield.IsReady, Is.True); Assert.That(shield.RegenerationCount, Is.EqualTo(1));
            Assert.That(shield.TryBlock(), Is.True); Assert.That(shield.TryBlock(), Is.False);
        }
        private static void Capture(string path)
        {
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            System.IO.File.WriteAllBytes(System.IO.Path.GetFullPath(path), texture.EncodeToPNG()); Object.Destroy(texture);
        }
    }
}
