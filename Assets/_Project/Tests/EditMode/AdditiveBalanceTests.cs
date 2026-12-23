using System.Collections.Generic;
using System.Reflection;
using Joseon.Core.Content;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Pickups;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class AdditiveBalanceTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private readonly List<GameObject> actors = new List<GameObject>();
        [TearDown] public void Cleanup() { foreach (var actor in actors) Object.DestroyImmediate(actor); actors.Clear(); }
        private GameObject Actor(string name) { var actor = new GameObject(name); actors.Add(actor); return actor; }
        private static WeaponData Data(string name) => AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_" + name + ".asset");
        private PlayerArsenal Arsenal(string name)
        {
            var owner = Actor("Balance owner"); owner.AddComponent<PlayerFacing>();
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(Data(name), new WeaponData[0], new WeaponEvolutionData[0]);
            return arsenal;
        }
        private static void Apply(PlayerProgression progression, UpgradeType type, float value, int previousLevel)
        {
            var definition = new UpgradeDefinition(new ContentId("test.passive." + type.ToString().ToLowerInvariant()), LoadoutCategory.Passive, 5, type, value, "test", "test");
            typeof(PlayerProgression).GetMethod("Apply", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(progression, new object[] { new UpgradeChoice(definition, previousLevel) });
        }
        private PlayerProgression Progression(PlayerArsenal arsenal, string name)
        {
            var owner = arsenal.gameObject; var motor = owner.AddComponent<PlayerMotor>(); motor.Initialize(5f);
            var health = owner.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 100f);
            var progression = owner.AddComponent<PlayerProgression>();
            progression.Initialize(motor, arsenal, health, new ExperienceCurve(new[] { 10 }), Data(name),
                new WeaponData[0], new PassiveData[0], new WeaponEvolutionData[0]);
            return progression;
        }

        [TestCase("Sword", .1f)] [TestCase("Spear", .22f)] [TestCase("Matchlock", .1f)]
        [TestCase("fire", .1f)] [TestCase("explosive", .1f)]
        public void WeaponLevelsUseAdditiveDamageAndStopAtFive(string name, float rate)
        {
            var arsenal = Arsenal(name); var data = Data(name);
            for (var level = 1; level <= 5; level++)
            {
                if (level > 1) Assert.That(arsenal.AcquireOrUpgrade(data.Id, false), Is.True);
                var expected = data.Damage * (1f + (level - 1) * rate);
                if (name == "Sword")
                {
                    var sword = arsenal.GetComponent<MeleeArcWeapon>();
                    Assert.That(sword.Damage, Is.EqualTo(expected).Within(.001f));
                    Assert.That(sword.Range, Is.EqualTo(data.Range * (1f + (level - 1) * .05f)).Within(.001f));
                    Assert.That(sword.Cooldown, Is.EqualTo(data.Cooldown / (1f + (level - 1) * .1f)).Within(.001f));
                }
                else if (name == "Spear")
                {
                    var spear = arsenal.GetComponent<LinearMeleeWeapon>();
                    Assert.That(spear.Damage, Is.EqualTo(expected).Within(.001f));
                    Assert.That(spear.Range, Is.EqualTo(data.Range)); Assert.That(spear.Cooldown, Is.EqualTo(data.Cooldown));
                }
                else if (name == "Matchlock")
                {
                    var gun = arsenal.GetComponent<MatchlockWeapon>();
                    Assert.That(gun.Damage, Is.EqualTo(expected).Within(.001f));
                    Assert.That(gun.TargetCount, Is.EqualTo(level)); Assert.That(gun.Range, Is.EqualTo(9f));
                }
                else
                {
                    var area = arsenal.GetComponent<AreaWeapon>();
                    Assert.That(area.Damage, Is.EqualTo(expected).Within(.001f));
                    Assert.That(area.Range, Is.EqualTo(data.Range).Within(.001f));
                    Assert.That(area.Radius, Is.EqualTo(data.SecondarySize * (1f + (level - 1) * .1f)).Within(.001f));
                    Assert.That(area.Duration, Is.EqualTo(data.EffectDuration * (name == "fire" ? 1f + (level - 1) * .1f : 1f)).Within(.001f));
                }
            }
            Assert.That(arsenal.AcquireOrUpgrade(data.Id, false), Is.False);
        }

        [TestCase(true)] [TestCase(false)]
        public void FortyPercentWeaponAndPassiveLayersMultiplyRegardlessOfOrder(bool passiveFirst)
        {
            var arsenal = Arsenal("Sword"); var progression = Progression(arsenal, "Sword");
            if (passiveFirst) for (var i = 0; i < 4; i++) Apply(progression, UpgradeType.SwordDamage, .1f, i);
            for (var i = 0; i < 4; i++) arsenal.AcquireOrUpgrade(Data("Sword").Id, false);
            if (!passiveFirst) for (var i = 0; i < 4; i++) Apply(progression, UpgradeType.SwordDamage, .1f, i);
            Assert.That(arsenal.GetComponent<MeleeArcWeapon>().Damage, Is.EqualTo(24f * 1.96f).Within(.001f));
        }

        [TestCase(UpgradeType.SwordDamage, .15f)] [TestCase(UpgradeType.SwordCooldown, .1f)]
        [TestCase(UpgradeType.SwordRange, .12f)] [TestCase(UpgradeType.MoveSpeed, .1f)]
        [TestCase(UpgradeType.MaxHealth, 15f)] [TestCase(UpgradeType.DamageReduction, .08f)]
        [TestCase(UpgradeType.ExperienceGain, .12f)] [TestCase(UpgradeType.Magnetism, .1f)]
        [TestCase(UpgradeType.CurrencyGain, .15f)] [TestCase(UpgradeType.Luck, .1f)]
        public void AllPassiveLevelsAddTheirBonuses(UpgradeType type, float rate)
        {
            var arsenal = Arsenal("Sword"); var progression = Progression(arsenal, "Sword");
            var health = arsenal.GetComponent<Health>(); var sword = arsenal.GetComponent<MeleeArcWeapon>();
            for (var level = 1; level <= 5; level++)
            {
                Apply(progression, type, rate, level - 1); var multiplier = 1f + rate * level;
                switch (type)
                {
                    case UpgradeType.SwordDamage: Assert.That(sword.Damage, Is.EqualTo(24f * multiplier).Within(.001f)); break;
                    case UpgradeType.SwordCooldown: Assert.That(sword.Cooldown, Is.EqualTo(.65f / multiplier).Within(.001f)); break;
                    case UpgradeType.SwordRange: Assert.That(sword.Range, Is.EqualTo(Data("Sword").Range * multiplier).Within(.001f)); break;
                    case UpgradeType.MoveSpeed: Assert.That(arsenal.GetComponent<PlayerMotor>().MoveSpeed, Is.EqualTo(5f * multiplier).Within(.001f)); break;
                    case UpgradeType.MaxHealth: Assert.That(health.MaxHealth, Is.EqualTo(100f + rate * level)); break;
                    case UpgradeType.DamageReduction: Assert.That(health.DamageTakenMultiplier, Is.EqualTo(1f - rate * level).Within(.001f)); break;
                    case UpgradeType.ExperienceGain: Assert.That(progression.ExperienceGainMultiplier, Is.EqualTo(multiplier).Within(.001f)); break;
                    case UpgradeType.Magnetism: Assert.That(progression.PickupRadiusMultiplier, Is.EqualTo(multiplier).Within(.001f)); break;
                    case UpgradeType.CurrencyGain: Assert.That(progression.CurrencyGainMultiplier, Is.EqualTo(multiplier).Within(.001f)); break;
                    case UpgradeType.Luck: Assert.That(progression.LuckMultiplier, Is.EqualTo(multiplier).Within(.001f)); break;
                }
            }
        }

        [Test] public void SwordSpeedAndRangeMultiplyTheirIndependentPassiveLayers()
        {
            var arsenal = Arsenal("Sword"); var progression = Progression(arsenal, "Sword");
            for (var i = 0; i < 4; i++)
            {
                arsenal.AcquireOrUpgrade(Data("Sword").Id, false);
                Apply(progression, UpgradeType.SwordCooldown, .1f, i); Apply(progression, UpgradeType.SwordRange, .1f, i);
            }
            var sword = arsenal.GetComponent<MeleeArcWeapon>();
            Assert.That(sword.Range, Is.EqualTo(Data("Sword").Range * 1.2f * 1.4f).Within(.001f));
            Assert.That(sword.Cooldown, Is.EqualTo(.65f / 1.96f).Within(.001f));
        }

        [Test] public void ExistingExperienceDropsUseNewMagnetismAndDataIsTenPercent()
        {
            var arsenal = Arsenal("Sword"); var progression = Progression(arsenal, "Sword");
            var gem = Actor("Existing Gem").AddComponent<ExperienceGem>(); gem.Initialize(arsenal.transform, progression, 1, null);
            var passive = AssetDatabase.LoadAssetAtPath<PassiveData>(Root + "Passive_Magnetism.asset");
            Assert.That(passive.EffectValue, Is.EqualTo(.1f));
            for (var i = 0; i < 5; i++) Apply(progression, passive.Effect, passive.EffectValue, i);
            Assert.That(gem.AttractionRadius, Is.EqualTo(6f).Within(.001f));
        }

        [Test] public void MatchlockEvolutionRetainsFiveTargetsAndUsesLongerRangeAndPassiveDamage()
        {
            var data = Data("Matchlock"); var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(Root + "Evolution_MatchlockMagnetism.asset");
            var owner = Actor("Evolution gun"); owner.AddComponent<PlayerFacing>(); var arsenal = owner.AddComponent<PlayerArsenal>();
            arsenal.Initialize(data, new WeaponData[0], new[] { recipe }); arsenal.MultiplyAllDamage(1.4f);
            for (var i = 0; i < 4; i++) arsenal.AcquireOrUpgrade(data.Id, false);
            Assert.That(arsenal.Evolve(data.Id, recipe.EvolvedWeapon.Id), Is.True);
            var gun = owner.GetComponent<MatchlockWeapon>();
            Assert.That(gun.TargetCount, Is.EqualTo(5)); Assert.That(gun.Range, Is.EqualTo(11f));
            Assert.That(gun.Damage, Is.EqualTo(110f * 1.4f).Within(.001f));
        }

        [Test] public void MatchlockHitsOnlyNearestUniqueEnemiesUpToTargetLimit()
        {
            var owner = Actor("Gun"); owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var gun = owner.AddComponent<MatchlockWeapon>(); gun.Initialize(10f, 1f, 9f, .32f); gun.SetTargetCount(3);
            var targets = new Health[6];
            for (var i = 5; i >= 0; i--)
            {
                var target = Actor("Enemy " + i); target.transform.position = Vector3.right * (i + 1);
                target.AddComponent<CircleCollider2D>().radius = .1f;
                target.AddComponent<BoxCollider2D>().size = Vector2.one * .1f;
                targets[i] = target.AddComponent<Health>(); targets[i].Initialize(CombatTeam.Enemy, 100f);
            }
            var behind = Actor("Behind"); behind.transform.position = Vector3.left; behind.AddComponent<CircleCollider2D>();
            var behindHealth = behind.AddComponent<Health>(); behindHealth.Initialize(CombatTeam.Enemy, 100f);
            Physics2D.SyncTransforms(); Assert.That(gun.FireImmediate(), Is.SameAs(targets[0]));
            for (var i = 0; i < 6; i++) Assert.That(targets[i].CurrentHealth, Is.EqualTo(i < 3 ? 90f : 100f));
            Assert.That(behindHealth.CurrentHealth, Is.EqualTo(100f));
        }
    }
}
