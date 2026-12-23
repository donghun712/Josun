using System.Collections.Generic;
using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class UpgradeRetirementAndMinimapTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        [TestCase("BowAttackSpeed")] [TestCase("SpearArea")] [TestCase("MatchlockMoveSpeed")]
        public void EveryOrdinaryEvolutionRetiresItsOriginalAcrossChoicesAndDirectAcquisition(string suffix)
        {
            // Resolve by source name to avoid depending on editor asset filename capitalization.
            var sourceId = suffix.StartsWith("Bow") ? "weapon.bow" : suffix.StartsWith("Spear") ? "weapon.spear" : "weapon.matchlock";
            var recipe = AssetDatabase.FindAssets("t:WeaponEvolutionData", new[] { Root.TrimEnd('/') })
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(AssetDatabase.GUIDToAssetPath(g)))
                .First(r => r.SourceWeapon.Id.Value == sourceId && r.ConsumedWeapon == null);
            var definition = recipe.ToEvolutionDefinition();
            var source = recipe.SourceWeapon.ToUpgradeDefinition(); var passive = recipe.RequiredPassive.ToUpgradeDefinition();
            var loadout = new LoadoutRuntime();
            for (var i = 0; i < definition.RequiredWeaponLevel; i++) loadout.TryApply(source, out _);
            for (var i = 0; i < definition.RequiredPassiveLevel; i++) loadout.TryApply(passive, out _);
            Assert.That(loadout.TryEvolve(definition), Is.True);
            Assert.That(loadout.CanApply(source), Is.False); Assert.That(loadout.TryApply(source, out _), Is.False);
            Assert.That(loadout.TryAddStartingItem(source), Is.False);
            var service = new UpgradeChoiceService();
            for (var seed = 0; seed < 40; seed++)
            {
                Assert.That(service.CreateChoices(seed, 20, loadout, new[] { source, passive }, new[] { definition })
                    .Any(c => !c.IsEvolution && c.Definition.Id == source.Id), Is.False);
                Assert.That(service.CreateOwnedChoices(seed, 2, loadout, new[] { source, passive }, new[] { definition })
                    .Any(c => !c.IsEvolution && c.Definition.Id == source.Id), Is.False);
            }
            Assert.That(new LoadoutRuntime().TryApply(source, out _), Is.True);
            var owner = new GameObject("Retired arsenal");
            try
            {
                owner.AddComponent<Joseon.Gameplay.Player.PlayerFacing>();
                var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(recipe.SourceWeapon, new WeaponData[0], new[] { recipe });
                Assert.That(arsenal.Evolve(source.Id, definition.EvolvedWeapon.Id), Is.True);
                Assert.That(arsenal.AcquireOrUpgrade(source.Id, true), Is.False);
                Assert.That(arsenal.AcquireOrUpgrade(source.Id, false), Is.False);
                Assert.That(arsenal.ActiveWeaponCount, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [TestCase(false)] [TestCase(true)]
        public void MountedExclusionPreservesStatsButBlocksNewOwnedAndHorseChoices(bool alreadyOwned)
        {
            var movement = AssetDatabase.LoadAssetAtPath<PassiveData>(Root + "Passive_MoveSpeed.asset").ToUpgradeDefinition();
            var loadout = new LoadoutRuntime();
            if (alreadyOwned) loadout.TryApply(movement, out _);
            loadout.ExcludeUpgrade(movement.Id); loadout.ExcludeUpgrade(new ContentId(PassiveEvolutionCatalog.HorseId));
            Assert.That(loadout.CanApply(movement), Is.False); Assert.That(loadout.TryApply(movement, out _), Is.False);
            Assert.That(loadout.GetLevel(movement.Id), Is.EqualTo(alreadyOwned ? 1 : 0));
            var horse = PassiveEvolutionCatalog.Horse(movement);
            Assert.That(loadout.CanEvolve(horse), Is.False);
            var service = new UpgradeChoiceService();
            Assert.That(service.CreateChoices(1, 2, loadout, new[] { movement }, new[] { horse }), Is.Empty);
            Assert.That(service.CreateOwnedChoices(1, 2, loadout, new[] { movement }, new[] { horse }), Is.Empty);
        }

        [Test] public void MinimapProjectsNorthUpAtWorldOffsetsAndPreservesOffscreenDirection()
        {
            var map = new Rect(10, 20, 156, 156); var player = new Vector2(10000, -720);
            Assert.That(BossMinimap.Project(player, player, map, out var outside), Is.EqualTo(map.center)); Assert.That(outside, Is.False);
            var north = BossMinimap.Project(player, player + Vector2.up * 12, map, out outside);
            Assert.That(north.y, Is.LessThan(map.center.y)); Assert.That(outside, Is.False);
            var far = BossMinimap.Project(player, player + new Vector2(100, 50), map, out outside);
            Assert.That(outside, Is.True); Assert.That(map.Contains(far), Is.True);
            Assert.That((map.center.y - far.y) / (far.x - map.center.x), Is.EqualTo(.5f).Within(.001f));
        }
        [TestCase(800, 600)] [TestCase(1280, 720)] [TestCase(1920, 1080)]
        public void MinimapStaysWithinScreenAndClearOfLoadout(int width, int height)
        {
            var screen = new Vector2(width, height); var panel = BossMinimap.PanelRect(screen);
            Assert.That(panel.xMin, Is.GreaterThanOrEqualTo(0)); Assert.That(panel.yMin, Is.GreaterThanOrEqualTo(0));
            Assert.That(panel.xMax, Is.LessThanOrEqualTo(width)); Assert.That(panel.yMax, Is.LessThanOrEqualTo(height));
            Assert.That(panel.Overlaps(CombatPrototypeHud.LoadoutPanelRect(screen)), Is.False);
        }
    }
}
