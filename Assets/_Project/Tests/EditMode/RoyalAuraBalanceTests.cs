using System;
using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class RoyalAuraBalanceTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private static WeaponData Weapon(string name) => AssetDatabase.LoadAssetAtPath<WeaponData>(Root + name + ".asset");
        [TestCase(1, 1.01f, 100, 101)][TestCase(2, 1.12f, 100, 224)][TestCase(3, 1.15f, 100, 345)]
        public void FractionalRewardsMatchDisplayedBonusOverManyPickups(int amount, float multiplier, int count, int expected)
        {
            var rewards = new FractionalRewardAccumulator(); var total = 0;
            for (var i = 0; i < count; i++) total += rewards.Consume(amount, multiplier);
            Assert.That(total, Is.EqualTo(expected)); Assert.That(rewards.Remainder, Is.GreaterThanOrEqualTo(0).And.LessThan(1));
        }
        [Test] public void FractionalRewardCarriesAcrossBonusChangesAndResetDoesNotInventRewards()
        {
            var rewards = new FractionalRewardAccumulator(); Assert.That(rewards.Consume(2, 1.12f), Is.EqualTo(2));
            Assert.That(rewards.Consume(2, 1.4f), Is.EqualTo(3)); rewards.Clear(); Assert.That(rewards.Remainder, Is.Zero);
            Assert.Throws<ArgumentOutOfRangeException>(() => rewards.Consume(2, float.NaN));
        }
        [Test] public void FireCadenceIsPerTargetAndPerOwnerAndDoesNotStackBetweenPatches()
        {
            var actor = new GameObject("target"); var h = actor.AddComponent<Health>(); h.Initialize(CombatTeam.Enemy, 100);
            try
            {
                var gate = new SharedAreaHitCadence(); var secondOwner = new SharedAreaHitCadence();
                Assert.That(gate.TryHit(h, 10, .5f), Is.True); Assert.That(gate.TryHit(h, 10, .5f), Is.False);
                Assert.That(gate.TryHit(h, 10.49f, .5f), Is.False); Assert.That(secondOwner.TryHit(h, 10, .5f), Is.True);
                Assert.That(gate.TryHit(h, 10.5f, .5f), Is.True); gate.Clear(); Assert.That(gate.TryHit(h, 10.6f, .5f), Is.True);
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [TestCase("Weapon_fire", false)][TestCase("Weapon_fireEvolved", true)]
        public void PlacedFireBlocksDuplicateDamageWhileGarlicStacks(string name, bool stacks)
        {
            var owner = new GameObject("owner"); owner.AddComponent<PlayerFacing>();
            var target = new GameObject("target"); var hp = target.AddComponent<Health>(); hp.Initialize(CombatTeam.Enemy, 1000);
            var collider = target.AddComponent<CircleCollider2D>(); collider.radius = .1f;
            try
            {
                var weapon = owner.AddComponent<AreaWeapon>(); var data = Weapon(name); weapon.Initialize(data);
                var area1 = weapon.FireImmediate(); target.transform.position = area1.transform.position; Physics2D.SyncTransforms();
                var area2 = weapon.FireImmediate(); area1.Advance(.01f); area2.Advance(.01f);
                Assert.That(hp.CurrentHealth, Is.EqualTo(1000 - data.Damage * (stacks ? 2 : 1)).Within(.001f));
            }
            finally { Object.DestroyImmediate(owner); Object.DestroyImmediate(target); }
        }
        [Test] public void AuraFollowsPlayerDoesNotChangeHitboxAndOnlyHitsEachEnemyOncePerPulse()
        {
            var owner = new GameObject("owner"); owner.AddComponent<Health>().Initialize(CombatTeam.Player, 100);
            var playerCollider = owner.AddComponent<CircleCollider2D>(); playerCollider.radius = .45f;
            var target = new GameObject("target"); var hp = target.AddComponent<Health>(); hp.Initialize(CombatTeam.Enemy, 100);
            target.AddComponent<CircleCollider2D>(); target.AddComponent<BoxCollider2D>();
            try
            {
                var aura = owner.AddComponent<RoyalAuraWeapon>(); aura.Initialize(Weapon("Weapon_Gonryongpo"));
                Physics2D.SyncTransforms(); aura.Advance(.01f); Assert.That(hp.CurrentHealth, Is.EqualTo(95));
                aura.Advance(.1f); Assert.That(hp.CurrentHealth, Is.EqualTo(95));
                owner.transform.position = Vector3.right * 10; aura.Advance(1); Assert.That(hp.CurrentHealth, Is.EqualTo(95));
                Assert.That(aura.VisualRoot.transform.position.x, Is.EqualTo(10)); Assert.That(playerCollider.radius, Is.EqualTo(.45f));
                Assert.That(owner.GetComponent<Health>().CurrentHealth, Is.EqualTo(100));
            }
            finally { Object.DestroyImmediate(owner); Object.DestroyImmediate(target); }
        }
        [Test] public void AuraRecipeRequiresWeaponFiveAndDefenseThreeAndRetiresTheBaseWeapon()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(Root + "Evolution_GonryongpoDefense.asset").ToEvolutionDefinition();
            var robe = Weapon("Weapon_Gonryongpo").ToUpgradeDefinition();
            var defense = AssetDatabase.LoadAssetAtPath<PassiveData>(Root + "Passive_Defense.asset").ToUpgradeDefinition();
            var loadout = new LoadoutRuntime(); for (var i = 0; i < 5; i++) loadout.TryApply(robe, out _);
            for (var i = 0; i < 2; i++) loadout.TryApply(defense, out _);
            Assert.That(loadout.CanEvolve(recipe), Is.False); loadout.TryApply(defense, out _);
            Assert.That(loadout.TryEvolve(recipe), Is.True); Assert.That(loadout.Weapons.Count, Is.EqualTo(1));
            Assert.That(loadout.CanApply(robe), Is.False); Assert.That(loadout.GetLevel(new ContentId("weapon.gonryongpo.evolved")), Is.EqualTo(1));
        }
        [Test] public void LandAndNavalCurvesAreDistinctMonotonicAndKeepThirtyLevelTestExact()
        {
            var land = AssetDatabase.LoadAssetAtPath<ExperienceCurveData>(Root + "ExperienceCurve_Prototype.asset").CreateRuntimeCurve();
            var naval = AssetDatabase.LoadAssetAtPath<ExperienceCurveData>("Assets/_Project/Data/Naval/ExperienceCurve_Naval_v2.asset").CreateRuntimeCurve();
            for (var i = 1; i < 60; i++) { Assert.That(land.GetRequiredExperience(i + 1), Is.GreaterThan(land.GetRequiredExperience(i))); Assert.That(naval.GetRequiredExperience(i + 1), Is.GreaterThan(naval.GetRequiredExperience(i))); }
            Assert.That(land.GetRequiredExperience(10), Is.EqualTo(78)); Assert.That(land.GetRequiredExperience(30), Is.LessThan(naval.GetRequiredExperience(30)));
            foreach (var curve in new[] { land, naval }) { var p = new ExperienceProgression(curve); p.AddExperience(p.ExperienceToReachLevel(30)); Assert.That(p.Level, Is.EqualTo(30)); Assert.That(p.PendingLevelUps, Is.EqualTo(29)); Assert.That(p.CurrentExperience, Is.Zero); }
        }
        [Test] public void NewCollectionSlotsStartUncollectedAndHaveOnePercentDefense()
        {
            var profile = new ProfileSaveData();
            foreach (var id in new[] { "weapon.gonryongpo", "weapon.gonryongpo.evolved" })
            { Assert.That(WeaponCollectionCatalog.TryGetIndex(id, out var index), Is.True); Assert.That(profile.HasWeaponCollectible(index), Is.False); CollectionAssert.AreEqual(new[] { (int)CollectibleBonusKind.Defense }, WeaponCollectionCatalog.Get(index).bonusKinds); Assert.That(MotionSkinTemplateCatalog.Load().Find(id), Is.Not.Null); }
        }
    }
}
