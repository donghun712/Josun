using System;
using System.Linq;
using System.Reflection;
using Joseon.Core.Content;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class NavalStageTests
    {
        private static PrototypeStageData Stage => AssetDatabase.LoadAssetAtPath<PrototypeStageData>("Assets/_Project/Data/Prototype/Stage_Chapter04_05.asset");
        private GameObject player;
        [TearDown] public void TearDown() { if (player != null) Object.DestroyImmediate(player); Time.timeScale = 1; }
        private PlayerProgression CreatePlayer()
        {
            var data = Stage; player = new GameObject("Naval unit test fixture"); player.AddComponent<SpriteRenderer>();
            player.AddComponent<CircleCollider2D>().radius = .75f;
            var motor = player.AddComponent<PlayerMotor>(); motor.Initialize(4.6f);
            player.AddComponent<NavalShipVisual>().Configure();
            var health = player.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 250);
            var arsenal = player.AddComponent<PlayerArsenal>(); arsenal.Initialize(data.StartingWeapon, data.WeaponPool, data.EvolutionPool);
            var progression = player.AddComponent<PlayerProgression>();
            progression.Initialize(motor, arsenal, health, data.ExperienceCurve.CreateRuntimeCurve(), data.StartingWeapon,
                data.WeaponPool.Where(w => w != data.StartingWeapon).ToArray(), data.PassivePool, data.EvolutionPool);
            progression.ConfigureNaval(data.WeaponPool, data.ShipInnateWeapon); return progression;
        }
        private static void SetPassives(LoadoutRuntime loadout, int[] levels)
        { for (var i = 0; i < levels.Length; i++) for (var n = 0; n < levels[i]; n++) Assert.That(loadout.TryApply(Stage.PassivePool[i].ToUpgradeDefinition(), out _), Is.True); }
        [Test] public void OnlyFourFiveHasNavalPresetAndSeparatePools()
        {
            Assert.That(Stage.IsConfigured, Is.True); Assert.That(Stage.IsNavalStage, Is.True);
            Assert.That(Stage.WeaponPool.Length, Is.EqualTo(3)); Assert.That(Stage.PassivePool.Length, Is.EqualTo(5));
            Assert.That(Stage.EvolutionPool, Is.Empty); Assert.That(Stage.ShipInnateWeapon.MaxLevel, Is.EqualTo(1));
            Assert.That(Stage.ShipInnateWeapon.EffectDuration, Is.EqualTo(.8f)); Assert.That(Stage.ShipInnateWeapon.TickInterval, Is.EqualTo(.2f));
            Assert.That(Stage.WeaponPool.All(w => w.Id.Value.StartsWith("weapon.naval.")), Is.True);
            Assert.That(Stage.PassivePool.Select(p => p.Id.Value), Is.EquivalentTo(NavalEvolutionRules.RequiredPassives));
            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { "Assets/_Project/Data/Prototype" }))
            { var data = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid)); if (data == Stage) continue;
                Assert.That(data.IsNavalStage, Is.False); Assert.That(data.WeaponPool.All(w => !w.Id.Value.StartsWith("weapon.naval.")), Is.True); }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void AnyMissingOrLevelTwoPassivePreventsEvolution(int missing)
        {
            var p = CreatePlayer(); var levels = new[] { 3, 3, 3, 3, 3 }; levels[missing] = 2;
            SetPassives(p.Loadout, levels); Assert.That(p.NavalEvolution.CanEvolve(p.Loadout), Is.False);
            p.Loadout.TryApply(Stage.PassivePool[missing].ToUpgradeDefinition(), out _); Assert.That(p.NavalEvolution.CanEvolve(p.Loadout), Is.True);
            Assert.That(p.Loadout.Weapons.All(w => w.Level == 1), Is.True, "No weapon Lv5 requirement.");
        }
        [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void ThreeOrHigherWorksWithoutMountOrWeaponRequirements(int level)
        { var p = CreatePlayer(); SetPassives(p.Loadout, Enumerable.Repeat(level, 5).ToArray()); Assert.That(p.NavalEvolution.CanEvolve(p.Loadout), Is.True); Assert.That(p.IsMounted, Is.False); }
        [Test] public void ActualSelectionGuaranteesOnceThenRandomAndNoChestEvolution()
        {
            var p = CreatePlayer(); SetPassives(p.Loadout, new[] { 3, 3, 3, 3, 3 });
            p.AddExperience(p.RequiredExperience);
            Assert.That(p.Choices[0].Evolution.Id.Value, Is.EqualTo(NavalEvolutionRules.EvolutionId));
            Assert.That(p.NavalEvolution.WasGuaranteed, Is.True); Assert.That(p.NavalEvolution.Evolved, Is.False);
            Assert.That(player.GetComponent<PlayerArsenal>().HasWeapon(Stage.ShipInnateWeapon.Id), Is.False);
            p.Choose(1); Assert.That(p.TryBeginChestReward(0), Is.True);
            Assert.That(p.Choices.All(c => !c.IsEvolution), Is.True); p.Choose(0);
            var definitions = Stage.WeaponPool.Select(w => w.ToUpgradeDefinition()).Concat(Stage.PassivePool.Select(a => a.ToUpgradeDefinition())).ToArray();
            var service = new UpgradeChoiceService(); var seen = 0; var absent = 0;
            for (var seed = 0; seed < 100; seed++)
            {
                var choices = service.CreateChoices(seed, 3, p.Loadout, definitions, Array.Empty<EvolutionDefinition>(), p.NavalEvolution.Choice, false);
                if (choices.Any(c => c.IsEvolution)) seen++; else absent++;
                Assert.That(choices.Select(c => c.Definition.Id).Distinct().Count(), Is.EqualTo(choices.Length));
            }
            Assert.That(seen, Is.GreaterThan(0)); Assert.That(absent, Is.GreaterThan(0));
        }
        [Test] public void AcceptedEvolutionPreservesHullGearXpAndGrantsInnateExactlyOnceOutsideFullSlots()
        {
            var p = CreatePlayer(); SetPassives(p.Loadout, new[] { 3, 3, 3, 3, 3 });
            for (var i = 0; i < 2; i++) p.Loadout.TryAddStartingItem(new UpgradeDefinition(new ContentId("weapon.test." + i), LoadoutCategory.Weapon, 5, UpgradeType.SwordDamage, .1f, "test", "test"));
            var h = player.GetComponent<Health>(); h.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 70, "unit.test"), 10);
            var hp = h.CurrentHealth; var max = h.MaxHealth; p.AddExperience(p.RequiredExperience); var xp = p.Experience; var level = p.Level;
            p.Choose(0);
            Assert.That(p.NavalEvolution.Evolved, Is.True); Assert.That(player.GetComponent<NavalShipVisual>().IsTurtle, Is.True);
            Assert.That(h.CurrentHealth, Is.EqualTo(hp)); Assert.That(h.MaxHealth, Is.EqualTo(max)); Assert.That(p.Experience, Is.EqualTo(xp)); Assert.That(p.Level, Is.EqualTo(level));
            Assert.That(h.DamageTakenMultiplier, Is.EqualTo(.85f).Within(.0001f));
            Assert.That(p.Loadout.Weapons.Count, Is.EqualTo(5)); Assert.That(p.Loadout.Weapons.Take(3).All(w => w.Level == 1), Is.True);
            Assert.That(player.GetComponent<PlayerArsenal>().ActiveWeaponCount, Is.EqualTo(4));
            Assert.That(player.GetComponents<NavalWeapon>().Count(w => w.TelemetryId == "weapon.naval.flame"), Is.EqualTo(1));
            Assert.That(p.NavalEvolution.TryEvolve(p.Loadout), Is.False);
            p.AddExperience(p.RequiredExperience); Assert.That(p.Choices.All(c => !c.IsEvolution && c.Definition.Id.Value != "weapon.naval.flame"), Is.True);
        }
        [Test] public void NavalHullPassiveUsesAdditivePercentageAndHealsOnlyAddedHull()
        {
            var p = CreatePlayer(); var h = player.GetComponent<Health>(); h.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 50, "test"), 1);
            typeof(PlayerProgression).GetMethod("Apply", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(p, new object[] { new UpgradeChoice(Stage.PassivePool[0].ToUpgradeDefinition(), 0) });
            Assert.That(h.MaxHealth, Is.EqualTo(275)); Assert.That(h.CurrentHealth, Is.EqualTo(225));
            typeof(PlayerProgression).GetMethod("Apply", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(p, new object[] { new UpgradeChoice(Stage.PassivePool[0].ToUpgradeDefinition(), 1) });
            Assert.That(h.MaxHealth, Is.EqualTo(300)); Assert.That(h.CurrentHealth, Is.EqualTo(250));
        }
        [Test] public void WeaponAndPassiveLayersAddWithinEachGroupThenMultiply()
        {
            CreatePlayer(); var cannon = player.GetComponents<NavalWeapon>().Single(w => w.TelemetryId == "weapon.naval.cannon");
            cannon.SetLevel(5); cannon.MultiplyDamage(1.3f); cannon.MultiplyCooldown(1f / 1.3f);
            Assert.That(cannon.Damage, Is.EqualTo(36 * 1.4f * 1.3f).Within(.001));
            Assert.That(cannon.Cooldown, Is.EqualTo(1.8f / 1.3f).Within(.001));
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void EachShipDirectionHasNoOarsAndCorrectMouthHeading(int direction)
        {
            player = new GameObject("Oar inspection"); var visual = player.AddComponent<NavalShipVisual>(); visual.Configure(); visual.SetTurtle();
            for (var i = 0; i < 12; i++) { visual.RenderPose(direction, i * Mathf.PI * 2 / 12, true);
                Assert.That(visual.OarCount, Is.Zero); Assert.That(player.GetComponentsInChildren<LineRenderer>().Length, Is.Zero); }
            Assert.That(Vector2.Dot(visual.Mouth - (Vector2)player.transform.position, visual.BowDirection), Is.GreaterThan(0));
            Assert.That(NavalArtCatalog.Hull(true, direction), Is.Not.Null); Assert.That(NavalArtCatalog.Hull(false, direction), Is.Not.Null);
            Assert.That(NavalArtCatalog.EnemyHull(false, direction), Is.Not.Null); Assert.That(NavalArtCatalog.EnemyHull(true, direction), Is.Not.Null);
        }
        [TestCase("weapon.naval.cannon")] [TestCase("weapon.naval.archers")] [TestCase("weapon.naval.scatter")] [TestCase("weapon.naval.flame")]
        [TestCase("passive.naval.hull")] [TestCase("passive.naval.firepower")] [TestCase("passive.naval.reload")] [TestCase("passive.naval.oars")] [TestCase("passive.naval.range")]
        [TestCase("ship.panok")] [TestCase("ship.turtle")] [TestCase("hero.yisunsin")]
        public void EveryNavalUiSlotHasRealTransparentRasterArt(string id)
        { var sprite = NavalArtCatalog.Icon(id); Assert.That(sprite, Is.Not.Null); Assert.That(sprite.rect.width, Is.GreaterThan(20)); Assert.That(sprite.rect.height, Is.GreaterThan(20)); }
        [Test] public void SeaRepeatsWithOpenChannelsSolidIslandsAndNoCold()
        {
            var env = Stage.Environment; var map = new StageTraversalMap(env);
            Assert.That(env.Theme, Is.EqualTo(TemporaryEnvironmentTheme.NavalSea)); Assert.That(env.IsRepeating, Is.True); Assert.That(env.HasColdExposure, Is.False);
            Assert.That(map.Obstacles.All(o => o.Kind == StageObstacleKind.NavalIsland || o.Kind == StageObstacleKind.NavalReef), Is.True);
            foreach (var offset in new[] { Vector2.zero, new Vector2(48, 0), new Vector2(-48, -48) })
            { Assert.That(map.IsWalkable(offset, .8f), Is.True); var obstacle = map.Obstacles[0].Footprint;
                Assert.That(map.IsWalkable(obstacle.center + offset, .75f), Is.False);
                Assert.That(map.HasProjectileLine(obstacle.center + offset + Vector2.left * 8, obstacle.center + offset + Vector2.right * 8), Is.False); }
            Assert.That(Stage.Wave.Segments.All(w => w.MaximumAliveEnemies >= 20 && w.MaximumAliveEnemies <= 30), Is.True);
        }
        [Test] public void FlameDeduplicatesCollidersStopsAtFourTicksAndDoesNotAdvanceOnPause()
        {
            CreatePlayer(); var ship = player.GetComponent<NavalShipVisual>(); ship.SetTurtle(); ship.RenderPose(1, 0, false);
            var arsenal = player.GetComponent<PlayerArsenal>(); arsenal.RegisterDefinition(Stage.ShipInnateWeapon); arsenal.AcquireOrUpgrade(Stage.ShipInnateWeapon.Id, true);
            var flame = player.GetComponents<NavalWeapon>().Single(w => w.TelemetryId == "weapon.naval.flame");
            var target = new GameObject("Multi-collider flame unit fixture");
            try
            {
                target.transform.position = ship.Mouth + Vector2.right * 1.2f; var health = target.AddComponent<Health>(); health.Initialize(CombatTeam.Enemy, 1000);
                target.AddComponent<CircleCollider2D>().radius = .2f; target.AddComponent<BoxCollider2D>().size = Vector2.one * .3f; Physics2D.SyncTransforms();
                var tickDamage = flame.Damage;
                flame.Advance(.01f); Assert.That(flame.IsFlaming, Is.True); Assert.That(health.CurrentHealth, Is.EqualTo(1000 - tickDamage).Within(.001f));
                var hp = health.CurrentHealth; flame.Advance(0); Assert.That(health.CurrentHealth, Is.EqualTo(hp)); Assert.That(flame.FlameTicks, Is.EqualTo(1));
                flame.Advance(.8f); Assert.That(flame.FlameTicks, Is.EqualTo(4)); Assert.That(health.CurrentHealth, Is.EqualTo(1000 - 4 * tickDamage).Within(.001f)); Assert.That(flame.IsFlaming, Is.False);
                flame.Advance(.5f); Assert.That(health.CurrentHealth, Is.EqualTo(1000 - 4 * tickDamage).Within(.001f));
            }
            finally { Object.DestroyImmediate(target); }
        }
    }
}
