using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Core.Tests
{
    public sealed class ShieldEvolutionTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private GameObject owner;
        private static T Data<T>(string name) where T : Object => AssetDatabase.LoadAssetAtPath<T>(Root + name + ".asset");
        private static WeaponEvolutionData Recipe => Data<WeaponEvolutionData>("Evolution_Shield");
        [TearDown] public void Cleanup() { if (owner != null) Object.DestroyImmediate(owner); }
        private static LoadoutRuntime Equipped(int shieldLevel, int defenseLevel)
        {
            var loadout = new LoadoutRuntime();
            for (var i = 0; i < shieldLevel; i++) Assert.That(loadout.TryApply(Recipe.SourceWeapon.ToUpgradeDefinition(), out _), Is.True);
            for (var i = 0; i < defenseLevel; i++) Assert.That(loadout.TryApply(Recipe.RequiredPassive.ToUpgradeDefinition(), out _), Is.True);
            return loadout;
        }
        [TestCase(1, 3, false)] [TestCase(4, 2, false)] [TestCase(4, 3, false)]
        [TestCase(5, 0, false)] [TestCase(5, 2, false)] [TestCase(5, 3, true)] [TestCase(5, 5, true)]
        public void OnlyLevelFiveShieldAndLevelThreeDefenseUnlockSeparateEvolution(int shieldLevel, int defenseLevel, bool ready)
        {
            var recipe = Recipe; Assert.That(recipe, Is.Not.Null);
            Assert.That(recipe.RequiredWeaponLevel, Is.EqualTo(5)); Assert.That(recipe.RequiredPassiveLevel, Is.EqualTo(3));
            Assert.That(recipe.RequiredPassive.RawId, Is.EqualTo("passive.defense"));
            var loadout = Equipped(shieldLevel, defenseLevel);
            Assert.That(loadout.CanEvolve(recipe.ToEvolutionDefinition()), Is.EqualTo(ready));
            Assert.That(loadout.Weapons.Single().Id, Is.EqualTo(recipe.SourceWeapon.Id), "Requirements do not auto-evolve a shield.");
            Assert.That(loadout.Weapons.Single().IconId, Is.EqualTo("weapon.shield"));
            Assert.That(loadout.TryEvolve(recipe.ToEvolutionDefinition()), Is.EqualTo(ready));
            if (!ready) return;
            Assert.That(loadout.Weapons.Count, Is.EqualTo(1)); Assert.That(loadout.Passives.Count, Is.EqualTo(1));
            Assert.That(loadout.GetLevel(recipe.RequiredPassive.Id), Is.EqualTo(defenseLevel));
            Assert.That(loadout.Weapons.Single().Id, Is.EqualTo(recipe.EvolvedWeapon.Id));
            Assert.That(loadout.Weapons.Single().DisplayTitle, Does.Contain("도깨비").Or.Contain("Dokkaebi"));
            Assert.That(loadout.Weapons.Single().IconId, Is.EqualTo("weapon.shield.dokkaebi"));
            Assert.That(loadout.CanApply(recipe.SourceWeapon.ToUpgradeDefinition()), Is.False);
            Assert.That(loadout.TryEvolve(recipe.ToEvolutionDefinition()), Is.False);
        }
        [Test] public void EvolutionIsGuaranteedOnceThenRandomAndNeverOfferedBelowRequirements()
        {
            var stage = Data<PrototypeStageData>("Stage_CombatSandbox");
            var catalog = stage.WeaponPool.Select(w => w.ToUpgradeDefinition()).Concat(stage.PassivePool.Select(p => p.ToUpgradeDefinition())).ToArray();
            var recipe = Recipe.ToEvolutionDefinition(); var service = new UpgradeChoiceService();
            var loadout = Equipped(5, 2);
            for (var i = 0; i < 30; i++)
                Assert.That(service.CreateChoices(i, 10, loadout, catalog, new[] { recipe }).Any(c => c.IsEvolution), Is.False);
            Assert.That(loadout.TryApply(Recipe.RequiredPassive.ToUpgradeDefinition(), out _), Is.True);
            var first = service.CreateChoices(7, 11, loadout, catalog, new[] { recipe });
            Assert.That(first[0].IsEvolution, Is.True); Assert.That(first[0].Evolution.Id, Is.EqualTo(recipe.Id));
            Assert.That(first[0].IconId, Is.EqualTo("weapon.shield.dokkaebi"));
            Assert.That(loadout.WasEvolutionGuaranteed(recipe.Id), Is.True);
            var offered = 0;
            for (var i = 0; i < 300; i++)
                if (service.CreateChoices(i, 12, loadout, catalog, new[] { recipe }).Any(c => c.IsEvolution)) offered++;
            Assert.That(offered, Is.GreaterThan(0).And.LessThan(300));
            Assert.That(loadout.TryEvolve(recipe), Is.True);
            for (var i = 0; i < 30; i++)
            {
                var choices = service.CreateChoices(i, 13, loadout, catalog, new[] { recipe });
                Assert.That(choices.Any(c => c.IsEvolution || c.Definition.Id == recipe.SourceWeaponId), Is.False);
            }
        }
        [TestCase(false)] [TestCase(true)]
        public void EvolutionReusesSingleComponentAndPreservesHeldOrConsumedChargeAndAllStatLayers(bool consumed)
        {
            owner = new GameObject("Shield evolution owner"); owner.AddComponent<Health>().Initialize(CombatTeam.Player, 100);
            var arsenal = owner.AddComponent<PlayerArsenal>(); var recipe = Recipe;
            arsenal.Initialize(recipe.SourceWeapon, new WeaponData[0], new[] { recipe });
            var shield = owner.GetComponent<RegeneratingShieldWeapon>(); arsenal.MultiplyAllCooldown(.7f);
            if (consumed) { Assert.That(shield.TryBlock(), Is.True); shield.Advance(2f); }
            for (var i = 1; i < 5; i++)
            {
                Assert.That(arsenal.CanEvolve(recipe.SourceWeapon.Id, recipe.EvolvedWeapon.Id), Is.False);
                Assert.That(arsenal.Evolve(recipe.SourceWeapon.Id, recipe.EvolvedWeapon.Id), Is.False);
                Assert.That(arsenal.AcquireOrUpgrade(recipe.SourceWeapon.Id, false), Is.True);
            }
            Assert.That(shield.IsDokkaebi, Is.False); Assert.That(shield.Cooldown, Is.EqualTo(12 / 1.4f * .7f).Within(.0001f));
            var remaining = shield.RemainingSeconds; var cooldown = shield.Cooldown; var blocks = shield.BlockCount;
            Assert.That(arsenal.Evolve(recipe.SourceWeapon.Id, recipe.EvolvedWeapon.Id), Is.True);
            Assert.That(owner.GetComponent<RegeneratingShieldWeapon>(), Is.SameAs(shield));
            Assert.That(owner.GetComponents<RegeneratingShieldWeapon>().Length, Is.EqualTo(1));
            Assert.That(arsenal.ActiveWeaponCount, Is.EqualTo(1)); Assert.That(shield.IsDokkaebi, Is.True);
            Assert.That(shield.IsReady, Is.EqualTo(!consumed)); Assert.That(shield.RemainingSeconds, Is.EqualTo(remaining));
            Assert.That(shield.Cooldown, Is.EqualTo(cooldown)); Assert.That(shield.BlockCount, Is.EqualTo(blocks));
            Assert.That(shield.RegenerationCount, Is.Zero); Assert.That(shield.TelemetryId, Is.EqualTo("weapon.shield.evolved"));
            Assert.That(arsenal.AcquireOrUpgrade(recipe.SourceWeapon.Id, true), Is.False);
            Assert.That(arsenal.AcquireOrUpgrade(recipe.EvolvedWeapon.Id, false), Is.False);
            Assert.That(arsenal.Evolve(recipe.SourceWeapon.Id, recipe.EvolvedWeapon.Id), Is.False);
            if (consumed) { shield.Advance(remaining); Assert.That(shield.RegenerationCount, Is.EqualTo(1)); }
            Assert.That(shield.TryBlock(), Is.True); Assert.That(shield.TryBlock(), Is.False);
        }
        [Test] public void EveryStageAndRegistryExposeEvolutionButNeverOfferEvolvedShieldAsOrdinaryWeapon()
        {
            var recipe = Recipe; Assert.That(recipe.EvolvedWeapon.MaxLevel, Is.EqualTo(1));
            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { Root.TrimEnd('/') }))
            {
                var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid));
                if (stage.IsNavalStage) { Assert.That(stage.EvolutionPool, Is.Empty); Assert.That(stage.WeaponPool.All(w => w.Id != recipe.SourceWeapon.Id && w.Id != recipe.EvolvedWeapon.Id), Is.True); continue; }
                Assert.That(stage.EvolutionPool.Count(r => r == recipe), Is.EqualTo(1), stage.name);
                Assert.That(stage.WeaponPool.Any(w => w.Id == recipe.EvolvedWeapon.Id), Is.False, stage.name);
                Assert.That(stage.WeaponPool.Any(w => w.Id == recipe.SourceWeapon.Id), Is.True, stage.name);
                Assert.That(stage.PassivePool.Any(p => p.Id == recipe.RequiredPassive.Id), Is.True, stage.name);
            }
            var registry = Data<ContentRegistry>("ContentRegistry_Prototype"); registry.Rebuild();
            Assert.That(registry.TryGet<WeaponData>(recipe.EvolvedWeapon.Id, out var weapon), Is.True); Assert.That(weapon, Is.SameAs(recipe.EvolvedWeapon));
            Assert.That(registry.TryGet<WeaponEvolutionData>(recipe.Id, out var registered), Is.True); Assert.That(registered, Is.SameAs(recipe));
            Assert.That(PrototypeItemIcons.Get("weapon.shield.evolved"), Is.SameAs(PrototypeItemIcons.Get("weapon.shield.dokkaebi")));
            foreach (var language in new[] { "ko", "en" })
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_" + language + ".asset");
                Assert.That(table.GetEntry("weapon.shield.description").Value, Does.Not.Contain("Lv2"));
                Assert.That(table.GetEntry("evolution.shield.description").Value, Does.Contain("Lv5").And.Contain("Lv3"));
                Assert.That(table.GetEntry("weapon.shield.evolved.name").Value, Is.Not.Empty);
            }
        }
    }
}
