using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Stage;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class SaingeomAlternatingStrikeTests
    {
        private readonly List<GameObject> actors = new List<GameObject>();
        private GameObject Actor(string name, Vector2 position = default)
        { var actor = new GameObject(name); actor.transform.position = position; actors.Add(actor); return actor; }
        private Health Target(Vector2 position, CombatTeam team = CombatTeam.Enemy)
        {
            var target = Actor("Strike target", position); target.AddComponent<CircleCollider2D>().radius = .08f;
            var health = target.AddComponent<Health>(); health.Initialize(team, 1000); return health;
        }
        [TearDown] public void Cleanup()
        { for (var i = actors.Count - 1; i >= 0; i--) if (actors[i] != null) Object.DestroyImmediate(actors[i]); actors.Clear(); }

        [Test] public void ActualEvolutionEnablesTwoAttackAlternationButMaxLevelSkinDoesNot()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>("Assets/_Project/Data/Prototype/Evolution_SwordAttackPower.asset");
            var owner = Actor("Arsenal"); owner.AddComponent<PlayerFacing>();
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(recipe.SourceWeapon, new WeaponData[0], new[] { recipe });
            for (var i = 0; i < 4; i++) arsenal.AcquireOrUpgrade(recipe.SourceWeapon.Id, false);
            var sword = owner.GetComponent<MeleeArcWeapon>();
            Assert.That(sword.IsSaingeom, Is.False); Assert.That(sword.HasAlternatingStrikes, Is.False);
            for (var i = 0; i < 4; i++) sword.Attack(); Assert.That(sword.LastSpecialStrike, Is.Null);
            Assert.That(arsenal.Evolve(recipe.SourceWeapon.Id, recipe.EvolvedWeapon.Id), Is.True);
            sword = owner.GetComponent<MeleeArcWeapon>(); Assert.That(sword.HasAlternatingStrikes, Is.True);
            for (var attack = 1; attack <= 8; attack++)
            {
                var previous = sword.LastSpecialStrike; sword.Attack();
                if (attack % 2 != 0) Assert.That(sword.LastSpecialStrike, Is.SameAs(previous));
                else Assert.That(sword.LastSpecialStrike.Kind, Is.EqualTo(attack % 4 == 2 ? SaingeomStrikeKind.BladeWave : SaingeomStrikeKind.Lightning));
            }
            Assert.That(sword.EffectVisual.GetComponentsInChildren<LineRenderer>().First().startColor.b, Is.GreaterThan(.9f));
        }

        [TestCase(4, 3, 3, false)] [TestCase(5, 2, 3, false)] [TestCase(5, 3, 2, false)]
        [TestCase(5, 3, 0, false)] [TestCase(5, 3, 3, true)]
        [TestCase(4, 2, 2, false)]
        public void SaingeomRequiresHwandoAttackAndLuckBeforeOfferingOrApplyingEvolution(int weaponLevel, int attackLevel, int luckLevel, bool ready)
        {
            var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>("Assets/_Project/Data/Prototype/Evolution_SwordAttackPower.asset");
            Assert.That(recipe.AdditionalRequiredPassive.Id.Value, Is.EqualTo("passive.luck"));
            Assert.That(recipe.AdditionalRequiredPassiveLevel, Is.EqualTo(3));
            var loadout = new LoadoutRuntime(); var weapon = recipe.SourceWeapon.ToUpgradeDefinition();
            var attack = recipe.RequiredPassive.ToUpgradeDefinition(); var luck = recipe.AdditionalRequiredPassive.ToUpgradeDefinition();
            foreach (var entry in new[] { (weapon, weaponLevel), (attack, attackLevel), (luck, luckLevel) })
                for (var level = 0; level < entry.Item2; level++) Assert.That(loadout.TryApply(entry.Item1, out _), Is.True);
            var evolution = recipe.ToEvolutionDefinition();
            Assert.That(loadout.CanEvolve(evolution), Is.EqualTo(ready));
            var choices = new UpgradeChoiceService().CreateChoices(12, 10, loadout, new[] { weapon, attack, luck }, new[] { evolution });
            Assert.That(choices.Any(choice => choice.IsEvolution), Is.EqualTo(ready));
            if (ready) Assert.That(choices[0].IsEvolution, Is.True);
            Assert.That(loadout.TryEvolve(evolution), Is.EqualTo(ready));
            Assert.That(loadout.GetLevel(attack.Id), Is.EqualTo(attackLevel)); Assert.That(loadout.GetLevel(luck.Id), Is.EqualTo(luckLevel));
        }

        [Test] public void WavePiercesOncePerEnemyAndExcludesRearOffAxisAndFriendlyTargets()
        {
            var strike = Actor("Wave").AddComponent<SaingeomSpecialStrike>();
            var near = Target(Vector2.right); var far = Target(Vector2.right * 2.5f);
            var child = new GameObject("Second target collider"); child.transform.SetParent(near.transform, false); child.AddComponent<CircleCollider2D>().radius = .08f;
            var behind = Target(Vector2.left); var offAxis = Target(new Vector2(1, 2)); var beyond = Target(Vector2.right * 4);
            var friend = Target(Vector2.right * 1.5f, CombatTeam.Player); Physics2D.SyncTransforms();
            strike.Launch(strike.gameObject, SaingeomStrikeKind.BladeWave, Vector2.zero, Vector2.right, 30, 2);
            strike.Advance(.1f); strike.Advance(.1f); strike.Advance(.1f); strike.Advance(.1f);
            Assert.That(near.CurrentHealth, Is.EqualTo(970)); Assert.That(far.CurrentHealth, Is.EqualTo(970));
            foreach (var target in new[] { behind, offAxis, beyond, friend }) Assert.That(target.CurrentHealth, Is.EqualTo(1000));
            Assert.That(strike.DamagedTargetCount, Is.EqualTo(2)); Assert.That(strike.IsActive, Is.False);
            Assert.That(strike.Travelled, Is.EqualTo(3).Within(.001f));
        }

        [Test] public void OverlappingLightningCirclesHitOnceAndKeepImpactVisibleAfterLongFrame()
        {
            var strike = Actor("Lightning").AddComponent<SaingeomSpecialStrike>();
            var target = Target(new Vector2(.6f, 0)); var outside = Target(new Vector2(.6f, .7f)); Physics2D.SyncTransforms();
            strike.Launch(strike.gameObject, SaingeomStrikeKind.Lightning, Vector2.zero, Vector2.right, 45, .6f);
            strike.Advance(0); strike.Advance(.05f); Assert.That(target.CurrentHealth, Is.EqualTo(1000));
            strike.Advance(2); Assert.That(target.CurrentHealth, Is.EqualTo(955)); Assert.That(outside.CurrentHealth, Is.EqualTo(1000));
            Assert.That(strike.IsActive, Is.True); Assert.That(strike.DamagedTargetCount, Is.EqualTo(1));
            strike.Advance(.1f); Assert.That(target.CurrentHealth, Is.EqualTo(955));
            for (var i = 0; i <= SaingeomSpecialStrike.LightningCount; i++) strike.Advance(1);
            Assert.That(strike.IsActive, Is.False);
            Assert.That(strike.GetComponentsInChildren<LineRenderer>().All(line => !line.enabled), Is.True);
        }

        [Test] public void LightningFallsNearToFarWithDamageOnEachLandingAndVisibleAfterglow()
        {
            var strike = Actor("Sequential sky strikes").AddComponent<SaingeomSpecialStrike>();
            strike.Launch(strike.gameObject, SaingeomStrikeKind.Lightning, Vector2.zero, Vector2.right, 50, 3);
            var targets = Enumerable.Range(0, SaingeomSpecialStrike.LightningCount).Select(i => Target(strike.LightningPoint(i))).ToArray();
            Physics2D.SyncTransforms();
            strike.Advance(SaingeomSpecialStrike.LightningDelay + .04f);
            Assert.That(strike.IsLightningVisible(0), Is.True); Assert.That(strike.IsLightningVisible(1), Is.False);
            Assert.That(targets.All(target => target.CurrentHealth == 1000), Is.True, "Falling bolt does not hit before landing.");
            for (var i = 0; i < SaingeomSpecialStrike.LightningCount; i++)
            {
                strike.Advance(i == 0 ? .04f : SaingeomSpecialStrike.LightningInterval);
                Assert.That(strike.LightningImpacts, Is.EqualTo(i + 1)); Assert.That(strike.IsLightningVisible(i), Is.True);
                for (var j = 0; j < targets.Length; j++) Assert.That(targets[j].CurrentHealth, Is.EqualTo(j <= i ? 950 : 1000));
                if (i < targets.Length - 1) Assert.That(strike.IsLightningVisible(i + 1), Is.False);
            }
            Assert.That(strike.IsLightningVisible(0), Is.False);
            strike.Advance(.1f); Assert.That(strike.IsLightningVisible(SaingeomSpecialStrike.LightningCount - 1), Is.True);
            strike.Advance(1); Assert.That(strike.IsActive, Is.False);
        }

        [TestCase(SaingeomStrikeKind.BladeWave)] [TestCase(SaingeomStrikeKind.Lightning)]
        public void SpecialAttacksDoNotDamageThroughBuildings(SaingeomStrikeKind kind)
        {
            var data = AssetDatabase.LoadAssetAtPath<StageEnvironmentData>("Assets/_Project/Data/Prototype/Environment_02.asset");
            var world = Actor("Traversal").AddComponent<StageWorld>(); world.Initialize(data);
            var wall = world.Traversal.Obstacles[0].Footprint;
            var start = new Vector2(wall.xMin - 2, wall.center.y);
            var target = Target(new Vector2(wall.xMax + .5f, wall.center.y)); Physics2D.SyncTransforms();
            var strike = Actor("Blocked special").AddComponent<SaingeomSpecialStrike>();
            strike.Launch(strike.gameObject, kind, start, Vector2.right, 30, 12);
            strike.Advance(3); Assert.That(target.CurrentHealth, Is.EqualTo(1000));
        }

        [Test] public void PoolIsBoundedAndDisableClearsEffectsAndStartsFreshWaveCycle()
        {
            var owner = Actor("Pool"); owner.AddComponent<PlayerFacing>();
            var sword = owner.AddComponent<MeleeArcWeapon>(); sword.Initialize(10, 1, 2, 90); sword.SetAlternatingStrikes(true);
            for (var i = 0; i < 50; i++) sword.Attack();
            var strikes = owner.GetComponentsInChildren<SaingeomSpecialStrike>();
            Assert.That(strikes.Length, Is.EqualTo(MeleeArcWeapon.MaximumSpecialStrikes));
            sword.enabled = false;
            typeof(MeleeArcWeapon).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(sword, null);
            Assert.That(strikes.All(strike => !strike.IsActive), Is.True); Assert.That(sword.SpecialAttackStep, Is.Zero);
            sword.enabled = true; sword.Attack(); Assert.That(sword.LastSpecialStrike, Is.Null);
            sword.Attack(); Assert.That(sword.LastSpecialStrike.Kind, Is.EqualTo(SaingeomStrikeKind.BladeWave));
            typeof(MeleeArcWeapon).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(sword, null);
            Object.DestroyImmediate(sword); Assert.That(owner.GetComponentsInChildren<SaingeomSpecialStrike>().Length, Is.Zero);
        }
    }
}
