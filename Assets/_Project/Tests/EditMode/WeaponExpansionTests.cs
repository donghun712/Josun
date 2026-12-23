using System.Collections.Generic;
using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Core.Tests
{
    public sealed class WeaponExpansionTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private readonly List<GameObject> actors = new List<GameObject>();
        [TearDown] public void TearDown()
        {
            foreach (var actor in actors) if (actor != null) Object.DestroyImmediate(actor);
            actors.Clear();
        }

        [TestCase("coins", WeaponBehaviourType.OrbitCoins)]
        [TestCase("fire", WeaponBehaviourType.FireArea)]
        [TestCase("explosive", WeaponBehaviourType.ThrownExplosion)]
        public void NewWeaponData_HasUniqueBehaviourAndCleanLabels(string id, WeaponBehaviourType behaviour)
        {
            var data = Data(id);
            Assert.That(data, Is.Not.Null);
            Assert.That(data.Behaviour, Is.EqualTo(behaviour));
            Assert.That(data.MaxLevel, Is.EqualTo(5));
            Assert.That(data.ToUpgradeDefinition().Title, Does.Not.Contain("임시"));
            Assert.That(Data(id + "Evolved").MaxLevel, Is.EqualTo(1));
        }

        [TestCase("coins")]
        [TestCase("fire")]
        [TestCase("explosive")]
        public void NewEvolution_RequiresFivePlusThreeAndUsesSameSlotOnce(string id)
        {
            var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(Root + "Evolution_" + id + ".asset");
            var evolution = recipe.ToEvolutionDefinition();
            var loadout = new LoadoutRuntime();
            var weapon = recipe.SourceWeapon.ToUpgradeDefinition();
            var passive = recipe.RequiredPassive.ToUpgradeDefinition();
            loadout.TryApply(weapon, out _); loadout.TryApply(weapon, out _); loadout.TryApply(weapon, out _);
            loadout.TryApply(weapon, out _); loadout.TryApply(weapon, out _);
            loadout.TryApply(passive, out _); loadout.TryApply(passive, out _);
            Assert.That(loadout.CanEvolve(evolution), Is.False);
            loadout.TryApply(passive, out _);
            Assert.That(loadout.TryEvolve(evolution), Is.True);
            Assert.That(loadout.Weapons.Count, Is.EqualTo(1));
            Assert.That(loadout.TryEvolve(evolution), Is.False);
        }

        [Test] public void AllStages_ExposeEightSecondaryWeaponFamiliesAndElevenEvolutions()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { Root.TrimEnd('/') }))
            {
                var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid));
                if (stage.IsNavalStage) { Assert.That(stage.WeaponPool.Length, Is.EqualTo(3)); Assert.That(stage.EvolutionPool, Is.Empty); continue; }
                Assert.That(stage.WeaponPool.Length, Is.EqualTo(10), stage.name);
                Assert.That(stage.WeaponPool.Select(data => data.Id).Distinct().Count(), Is.EqualTo(10));
                Assert.That(stage.EvolutionPool.Length, Is.EqualTo(13));
            }
        }

        [Test] public void Registry_ContainsEveryStageWeaponAndEvolutionIncludingMatchlock()
        {
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(Root + "ContentRegistry_Prototype.asset");
            registry.Rebuild();
            var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(Root + "Stage_CombatSandbox.asset");
            foreach (var weapon in stage.WeaponPool.Append(stage.StartingWeapon))
                Assert.That(registry.TryGet<WeaponData>(weapon.Id, out _), Is.True, weapon.Id.Value);
            foreach (var evolution in stage.EvolutionPool)
            {
                Assert.That(registry.TryGet<WeaponEvolutionData>(evolution.Id, out _), Is.True);
                Assert.That(registry.TryGet<WeaponData>(evolution.EvolvedWeapon.Id, out _), Is.True);
            }
            // Campaign enemies extend the registry without dropping any previous definition.
            Assert.That(registry.Definitions.Count(definition => !definition.Id.Value.StartsWith("enemy.campaign") && !definition.Id.Value.Contains(".naval.")), Is.EqualTo(137));
        }

        [Test] public void OrbitCoins_HitNearCoinNotCenterAndApplyRangeMultiplier()
        {
            var player = Actor("Player", Vector2.zero);
            var coins = player.AddComponent<OrbitCoinWeapon>(); coins.Initialize(Data("coins"));
            var near = Target(new Vector2(Data("coins").Range, 0f));
            var center = Target(Vector2.zero);
            Physics2D.SyncTransforms();
            coins.PulseImmediate();
            Assert.That(near.CurrentHealth, Is.EqualTo(1000f - Data("coins").Damage));
            Assert.That(center.CurrentHealth, Is.EqualTo(1000f));
            coins.MultiplyRange(2f);
            Assert.That(coins.Range, Is.EqualTo(Data("coins").Range * 2f));
            Assert.That(coins.CoinCount, Is.EqualTo(1));
        }

        [Test] public void AreaPulse_DeduplicatesCollidersAndIgnoresPlayerAndNeutral()
        {
            var enemy = Target(Vector2.zero);
            enemy.gameObject.AddComponent<BoxCollider2D>();
            var child = Actor("Child collider", Vector2.zero); child.transform.SetParent(enemy.transform); child.AddComponent<CircleCollider2D>();
            var player = Target(Vector2.zero, CombatTeam.Player);
            var neutral = Target(Vector2.zero, CombatTeam.Neutral);
            Physics2D.SyncTransforms();
            Assert.That(new WeaponAreaDamage().Pulse(null, Vector2.zero, 1f, 10f, "weapon.fire"), Is.EqualTo(1));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(990f));
            Assert.That(player.CurrentHealth, Is.EqualTo(1000f));
            Assert.That(neutral.CurrentHealth, Is.EqualTo(1000f));
        }

        [Test] public void FireArea_TicksThenExpiresAndLaunchResetsForReuse()
        {
            var owner = Actor("Owner", Vector2.zero);
            var enemy = Target(Vector2.right * 3f);
            var area = CreateArea(); var releases = 0;
            Physics2D.SyncTransforms();
            area.Launch(owner, Vector2.zero, Vector2.right * 3f, 1f, 10f, 1f, 0.5f, 0f, false, Color.red, "weapon.fire", _ => releases++);
            area.Advance(0.01f); area.Advance(0.49f); area.Advance(0.01f);
            Assert.That(area.DamagePulses, Is.EqualTo(2));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(980f));
            area.Advance(0.5f); area.Cancel();
            Assert.That(releases, Is.EqualTo(1));
            area.Launch(owner, Vector2.zero, Vector2.right * 3f, 1f, 10f, 1f, 0.5f, 0f, false, Color.red, "weapon.fire", _ => releases++);
            area.Advance(0.01f);
            Assert.That(area.DamagePulses, Is.EqualTo(1));
        }

        [Test] public void Explosion_FusePauseAndOneHitOnly()
        {
            var owner = Actor("Owner", Vector2.zero); var enemy = Target(Vector2.right * 4f); var area = CreateArea();
            Physics2D.SyncTransforms();
            area.Launch(owner, Vector2.zero, Vector2.right * 4f, 1f, 20f, 0.2f, 0.05f, 0.75f, true, Color.red, "weapon.explosive", _ => { });
            area.Advance(0.5f); var position = area.transform.position; area.Advance(0f);
            Assert.That(area.transform.position, Is.EqualTo(position));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(1000f));
            area.Advance(0.26f); area.Advance(0.1f); area.Advance(0.1f);
            Assert.That(enemy.CurrentHealth, Is.EqualTo(980f));
            Assert.That(area.DamagePulses, Is.EqualTo(1));
            Assert.That(area.IsActiveEffect, Is.True, "The blast stays visible for at least .35 seconds.");
            area.Advance(.16f);
            Assert.That(area.IsActiveEffect, Is.False);
        }

        [Test] public void Explosion_FrameSkipCrossingFuseAndLifetimeStillDetonatesOnce()
        {
            var owner = Actor("Owner", Vector2.zero); var enemy = Target(Vector2.right); var area = CreateArea();
            Physics2D.SyncTransforms();
            area.Launch(owner, Vector2.zero, Vector2.right, 1f, 20f, 0.2f, 0.05f, 0.75f, true, Color.red, "weapon.explosive", _ => { });
            area.Advance(2f); area.Advance(2f);
            Assert.That(enemy.CurrentHealth, Is.EqualTo(980f));
            Assert.That(area.DamagePulses, Is.EqualTo(1));
        }

        [Test] public void AreaDestination_StaysFixedAfterOwnerMoves()
        {
            var owner = Actor("Owner", Vector2.zero); var area = CreateArea();
            area.Launch(owner, Vector2.zero, Vector2.right * 3f, 1f, 10f, 1f, 0.5f, 0f, false, Color.red, "weapon.fire", _ => { });
            owner.transform.position = Vector3.up * 10f; area.Advance(0.1f);
            Assert.That((Vector2)area.transform.position, Is.EqualTo(Vector2.right * 3f));
        }

        [TestCase("fire")]
        [TestCase("explosive")]
        public void AreaPool_HasActiveCapAndReusesCancelledActors(string id)
        {
            var owner = Actor("Owner", Vector2.zero); var weapon = owner.AddComponent<AreaWeapon>(); weapon.Initialize(Data(id));
            var effects = new List<TimedWeaponArea>();
            for (var i = 0; i < AreaWeapon.MaximumActiveAreas; i++) effects.Add(weapon.FireImmediate());
            Assert.That(weapon.FireImmediate(), Is.Null);
            foreach (var area in effects) area.Cancel();
            Assert.That(weapon.ActiveEffects, Is.Zero);
            Assert.That(weapon.FireImmediate(), Is.SameAs(effects[0]));
            Assert.That(weapon.EffectsCreated, Is.EqualTo(AreaWeapon.MaximumActiveAreas));
        }

        [Test] public void RemovedHwachaCannotBeAcquiredOrEvolved()
        {
            var owner = Actor("Owner", Vector2.zero); var arsenal = owner.AddComponent<PlayerArsenal>();
            var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(Root + "Stage_CombatSandbox.asset");
            arsenal.Initialize(stage.StartingWeapon, stage.WeaponPool, stage.EvolutionPool);
            Assert.That(arsenal.AcquireOrUpgrade(new ContentId("weapon.hwacha"), true), Is.False);
            Assert.That(arsenal.Evolve(new ContentId("weapon.hwacha"), new ContentId("weapon.hwacha.evolved")), Is.False);
            Assert.That(Data("hwacha"), Is.Null);
            Assert.That(Resources.LoadAll<Sprite>("PlayerMotion/Attack_Hwacha_v5"), Is.Empty);
            Assert.That(PrototypeItemIcons.WeaponIds, Does.Not.Contain("hwacha"));
        }

        [Test] public void GlobalMultipliers_ApplyToNewWeaponAndSurviveEvolution()
        {
            var owner = Actor("Owner", Vector2.zero); var arsenal = owner.AddComponent<PlayerArsenal>();
            var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(Root + "Stage_CombatSandbox.asset");
            arsenal.Initialize(stage.StartingWeapon, stage.WeaponPool, stage.EvolutionPool);
            arsenal.MultiplyAllDamage(1.5f); arsenal.MultiplyAllCooldown(0.8f); arsenal.MultiplyAllRange(1.2f);
            arsenal.AcquireOrUpgrade(new ContentId("weapon.coins"), true);
            var coins = owner.GetComponent<OrbitCoinWeapon>();
            Assert.That(coins.Damage, Is.EqualTo(Data("coins").Damage * 1.5f).Within(0.001f));
            Assert.That(coins.Range, Is.EqualTo(Data("coins").Range * 1.2f).Within(0.001f));
            Assert.That(arsenal.Evolve(new ContentId("weapon.coins"), new ContentId("weapon.coins.evolved")), Is.True);
            var evolved = owner.GetComponents<OrbitCoinWeapon>().Single(item => item.enabled);
            Assert.That(evolved.CoinCount, Is.EqualTo(5));
            Assert.That(evolved.Damage, Is.EqualTo(Data("coinsEvolved").Damage * 1.5f).Within(0.001f));
        }

        [Test] public void NewWeaponStrings_HaveKoreanAndEnglishEntries()
        {
            foreach (var locale in new[] { "ko", "en" })
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_" + locale + ".asset");
                foreach (var id in new[] { "coins", "fire", "explosive" })
                {
                    Assert.That(table.GetEntry("weapon." + id + ".name"), Is.Not.Null);
                    Assert.That(table.GetEntry("evolution." + id + ".description"), Is.Not.Null);
                }
                Assert.That(table.GetEntry("tutorial.preview"), Is.Not.Null);
            }
        }

        private static WeaponData Data(string name) => AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_" + name + ".asset");
        private GameObject Actor(string name, Vector2 position) { var actor = new GameObject(name); actor.transform.position = position; actors.Add(actor); return actor; }
        private Health Target(Vector2 position, CombatTeam team = CombatTeam.Enemy)
        {
            var actor = Actor("Target", position); actor.AddComponent<CircleCollider2D>().radius = 0.1f;
            var health = actor.AddComponent<Health>(); health.Initialize(team, 1000f); return health;
        }
        private TimedWeaponArea CreateArea() { var actor = Actor("Area", Vector2.zero); actor.AddComponent<PrototypeVisual>(); return actor.AddComponent<TimedWeaponArea>(); }
    }
}
