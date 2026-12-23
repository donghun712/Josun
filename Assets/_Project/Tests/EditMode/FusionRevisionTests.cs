using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Joseon.Core.Content;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Pickups;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class FusionRevisionTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        [Test]
        public void FusionIconResolvesWithoutRetiredReferenceImage()
        {
            Assert.That(Resources.Load<Texture2D>("PrototypeArt/Weapon_Jujakung"), Is.Null);
            var current = Resources.Load<Texture2D>("PrototypeArt/ItemIcons_v2/Jujakung");
            Assert.That(current, Is.Not.Null);
            Assert.That(PrototypeItemIcons.Get("weapon.jujakung"), Is.SameAs(current));
        }
        private readonly List<GameObject> actors = new List<GameObject>();
        private static T Data<T>(string name) where T : Object => AssetDatabase.LoadAssetAtPath<T>(Root + name + ".asset");
        private GameObject Actor(string name, Vector2 position = default) { var actor = new GameObject(name); actor.transform.position = position; actors.Add(actor); return actor; }
        [TearDown] public void Cleanup() { foreach (var actor in actors) if (actor != null) Object.DestroyImmediate(actor); actors.Clear(); }
        private static void Level(LoadoutRuntime loadout, UpgradeDefinition definition, int level)
        { while (loadout.GetLevel(definition.Id) < level) Assert.That(loadout.TryApply(definition, out _), Is.True); }
        private LoadoutRuntime Ready(int fireLevel = 5)
        {
            var recipe = Data<WeaponEvolutionData>("Evolution_Jujakung"); var loadout = new LoadoutRuntime();
            Level(loadout, recipe.SourceWeapon.ToUpgradeDefinition(), 5); Level(loadout, recipe.RequiredPassive.ToUpgradeDefinition(), 3);
            if (fireLevel > 0) Level(loadout, recipe.ConsumedWeapon.ToUpgradeDefinition(), fireLevel); return loadout;
        }
        private PlayerArsenal Arsenal(string name)
        {
            var owner = Actor("Weapon owner"); owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right); var arsenal = owner.AddComponent<PlayerArsenal>();
            arsenal.Initialize(Data<WeaponData>(name), new[] { Data<WeaponData>("Weapon_fire"), Data<WeaponData>("Weapon_explosive"), Data<WeaponData>("Weapon_coins") }, new[] { Data<WeaponEvolutionData>("Evolution_Jujakung") }); return arsenal;
        }

        [TestCase("Evolution_fire", "passive.duration")]
        [TestCase("Evolution_coins", "passive.experience_gain")]
        [TestCase("Evolution_MatchlockMagnetism", "passive.move_speed")]
        public void ChangedEvolutionPairsAreCorrect(string name, string passive)
        {
            var recipe = Data<WeaponEvolutionData>(name); Assert.That(recipe.RequiredPassive.Id.Value, Is.EqualTo(passive));
            Assert.That(recipe.RequiredWeaponLevel, Is.EqualTo(5)); Assert.That(recipe.RequiredPassiveLevel, Is.EqualTo(3));
        }
        [Test] public void EveryStageContainsDurationAndFusionButFusionIsNotAnOrdinaryDrop()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { Root.TrimEnd('/') }))
            {
                var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid));
                if (stage.IsNavalStage) { Assert.That(stage.EvolutionPool, Is.Empty); Assert.That(stage.PassivePool.All(p => p.Id.Value.StartsWith("passive.naval.")), Is.True); continue; }
                Assert.That(stage.PassivePool.Count(p => p.Id.Value == "passive.duration"), Is.EqualTo(1));
                Assert.That(stage.EvolutionPool.Count(r => r.Id.Value == "evolution.jujakung"), Is.EqualTo(1));
                Assert.That(stage.WeaponPool.Any(w => w.Id.Value == "weapon.jujakung"), Is.False);
            }
            Assert.That(PrototypeItemIcons.Get("weapon.jujakung"), Is.SameAs(Resources.Load<Texture2D>(HistoricalItemIconCatalog.ResourceRoot + "Jujakung")));
            Assert.That(PrototypeItemIcons.Get("passive.duration"), Is.Not.SameAs(PrototypeItemIcons.Get("passive.luck")));
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void MissingOrLowFireCannotFuse(int fireLevel)
        {
            Assert.That(Ready(fireLevel).CanEvolve(Data<WeaponEvolutionData>("Evolution_Jujakung").ToEvolutionDefinition()), Is.False);
        }
        [TestCase(5)]
        public void FusionConsumesEntireFireItemAndKeepsPassiveAndFreesSlot(int fireLevel)
        {
            var recipe = Data<WeaponEvolutionData>("Evolution_Jujakung"); var loadout = Ready(fireLevel);
            Assert.That(recipe.RequiredConsumedWeaponLevel, Is.EqualTo(5));
            Assert.That(loadout.TryEvolve(recipe.ToEvolutionDefinition()), Is.True);
            Assert.That(loadout.GetLevel(recipe.ConsumedWeapon.Id), Is.Zero); Assert.That(loadout.GetLevel(recipe.SourceWeapon.Id), Is.Zero);
            Assert.That(loadout.GetLevel(recipe.EvolvedWeapon.Id), Is.EqualTo(1)); Assert.That(loadout.GetLevel(recipe.RequiredPassive.Id), Is.EqualTo(3));
            Assert.That(loadout.Weapons.Count, Is.EqualTo(1)); Assert.That(loadout.TryEvolve(recipe.ToEvolutionDefinition()), Is.False);
        }
        [Test] public void ReadyFusionAndNormalBowAreBothOffered()
        {
            var fusion = Data<WeaponEvolutionData>("Evolution_Jujakung").ToEvolutionDefinition();
            var normal = Data<WeaponEvolutionData>("Evolution_BowAttackSpeed").ToEvolutionDefinition(); var loadout = Ready();
            for (var seed = 0; seed < 100; seed++)
            {
                var choices = new UpgradeChoiceService().CreateChoices(seed, 20, loadout, new UpgradeDefinition[0], new[] { normal, fusion });
                Assert.That(choices.Length, Is.EqualTo(2));
                CollectionAssert.AreEquivalent(new[]{normal.Id,fusion.Id},System.Array.ConvertAll(choices,c=>c.Evolution.Id));
            }
            Assert.That(new UpgradeChoiceService().CreateOwnedChoices(1, 2, loadout, new UpgradeDefinition[0], new[] { fusion }).Length, Is.Zero);
        }
        [Test] public void DelayingGakgungStillLeavesBothChoicesOnFirstFusion()
        {
            var normal=Data<WeaponEvolutionData>("Evolution_BowAttackSpeed").ToEvolutionDefinition();
            var fusion=Data<WeaponEvolutionData>("Evolution_Jujakung");
            var rules=new[]{normal,fusion.ToEvolutionDefinition()};
            var state=Ready(4);
            var service=new UpgradeChoiceService();
            service.CreateChoices(4,16,state,new UpgradeDefinition[0],rules);
            Level(state,fusion.ConsumedWeapon.ToUpgradeDefinition(),5);
            var cards=service.CreateChoices(4,17,state,new UpgradeDefinition[0],rules);
            CollectionAssert.AreEquivalent(new[]{normal.Id,fusion.Id},System.Array.ConvertAll(cards,c=>c.Evolution.Id));
        }
        [TestCase(false)]
        [TestCase(true)]
        public void EitherBowBranchRetiresTheAlternative(bool fusion)
        {
            var special=Data<WeaponEvolutionData>("Evolution_Jujakung").ToEvolutionDefinition();
            var normal=Data<WeaponEvolutionData>("Evolution_BowAttackSpeed").ToEvolutionDefinition();
            var ready=Ready();
            Assert.IsTrue(ready.TryEvolve(fusion?special:normal));
            Assert.IsFalse(ready.CanEvolve(fusion?normal:special));
            Assert.AreEqual(fusion?0:5,ready.GetLevel(special.ConsumedWeaponId));
        }
        [Test] public void FusedIngredientsCannotReturnThroughChoicesOrDirectLoadoutAcquisition()
        {
            var recipe = Data<WeaponEvolutionData>("Evolution_Jujakung"); var loadout = Ready();
            Assert.That(loadout.TryEvolve(recipe.ToEvolutionDefinition()), Is.True);
            var bow = recipe.SourceWeapon.ToUpgradeDefinition(); var fire = recipe.ConsumedWeapon.ToUpgradeDefinition();
            var spear = Data<WeaponData>("Weapon_Spear").ToUpgradeDefinition();
            var passive = recipe.RequiredPassive.ToUpgradeDefinition();
            foreach (var ingredient in new[] { bow, fire })
            {
                Assert.That(loadout.CanApply(ingredient), Is.False);
                Assert.That(loadout.TryApply(ingredient, out var level), Is.False); Assert.That(level, Is.Zero);
                Assert.That(loadout.TryAddStartingItem(ingredient), Is.False);
            }
            var service = new UpgradeChoiceService(); var catalog = new[] { bow, fire, spear, passive };
            for (var seed = 0; seed < 100; seed++)
            {
                var choices = service.CreateChoices(seed, seed, loadout, catalog, new[] { recipe.ToEvolutionDefinition() });
                Assert.That(choices.Select(c => c.Definition.Id), Is.EquivalentTo(new[] { spear.Id, passive.Id }));
                Assert.That(service.CreateOwnedChoices(seed, seed, loadout, catalog, new EvolutionDefinition[0]).Select(c => c.Definition.Id), Is.EqualTo(new[] { passive.Id }));
            }
            Assert.That(new LoadoutRuntime().CanApply(bow), Is.True);
            Assert.That(new LoadoutRuntime().CanApply(fire), Is.True);
            Assert.That(Ready().CanEvolve(recipe.ToEvolutionDefinition()), Is.True, "Retirement must not leak into a new run.");
        }
        [Test] public void FusionRetiresRuntimeIngredientsButKeepsOtherWeaponsAvailable()
        {
            var arsenal = Arsenal("Weapon_Bow"); var recipe = Data<WeaponEvolutionData>("Evolution_Jujakung");
            Assert.That(arsenal.AcquireOrUpgrade(recipe.ConsumedWeapon.Id, true), Is.True);
            Assert.That(arsenal.Evolve(recipe.SourceWeapon.Id, recipe.EvolvedWeapon.Id, recipe.ConsumedWeapon.Id), Is.True);
            foreach (var id in new[] { recipe.SourceWeapon.Id, recipe.ConsumedWeapon.Id })
            {
                Assert.That(arsenal.AcquireOrUpgrade(id, true), Is.False);
                Assert.That(arsenal.AcquireOrUpgrade(id, false), Is.False);
                Assert.That(arsenal.HasWeapon(id), Is.False);
            }
            Assert.That(arsenal.AcquireOrUpgrade(Data<WeaponData>("Weapon_explosive").Id, true), Is.True);
            Assert.That(Arsenal("Weapon_Bow").AcquireOrUpgrade(recipe.ConsumedWeapon.Id, true), Is.True);
        }
        [Test] public void FailedFusionDoesNotRetireIngredients()
        {
            var recipe = Data<WeaponEvolutionData>("Evolution_Jujakung"); var loadout = Ready(4);
            Assert.That(loadout.TryEvolve(recipe.ToEvolutionDefinition()), Is.False);
            Assert.That(loadout.CanApply(recipe.ConsumedWeapon.ToUpgradeDefinition()), Is.True);
            var arsenal = Arsenal("Weapon_Bow");
            Assert.That(arsenal.Evolve(recipe.SourceWeapon.Id, recipe.EvolvedWeapon.Id, recipe.ConsumedWeapon.Id), Is.False);
            Assert.That(arsenal.AcquireOrUpgrade(recipe.ConsumedWeapon.Id, true), Is.True);
        }
        [TestCase(1f)] [TestCase(1.3f)] [TestCase(1.5f)]
        public void JujakungActualCadenceIncludingWindupIsHalfPreviousRate(float attackSpeed)
        {
            var arsenal = Arsenal("Weapon_Bow"); var recipe = Data<WeaponEvolutionData>("Evolution_Jujakung");
            arsenal.AcquireOrUpgrade(recipe.ConsumedWeapon.Id, true);
            arsenal.MultiplyAllCooldown(1f / attackSpeed);
            Assert.That(arsenal.Evolve(recipe.SourceWeapon.Id, recipe.EvolvedWeapon.Id, recipe.ConsumedWeapon.Id), Is.True);
            var bow = arsenal.GetComponent<BowProjectileWeapon>();
            Assert.That(recipe.EvolvedWeapon.Cooldown, Is.EqualTo(.84f));
            Assert.That(bow.AttackInterval, Is.EqualTo(2f * (.42f / attackSpeed + .12f)).Within(.0001f));
            Assert.That(bow.ProjectileCount, Is.EqualTo(3)); Assert.That(bow.FireTrailDuration, Is.EqualTo(1.5f));
        }
        [Test] public void HwandoArcIsForwardSixtyDegreesWithMatchingDamageAndVisual()
        {
            var data = Data<WeaponData>("Weapon_Sword"); Assert.That(data.ArcDegrees, Is.EqualTo(60f));
            Assert.That(Data<WeaponData>("Weapon_SwordEvolved").ArcDegrees, Is.EqualTo(200f), "Do not shrink the separate evolved arc.");
            var owner = Actor("Hwando"); owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var sword = owner.AddComponent<MeleeArcWeapon>(); sword.Initialize(data.Damage, data.Cooldown, data.Range, data.ArcDegrees);
            var inside = Target(Quaternion.Euler(0, 0, 29f) * Vector2.right);
            var outside = Target(Quaternion.Euler(0, 0, 31f) * Vector2.right);
            var behind = Target(Vector2.left);
            Physics2D.SyncTransforms(); Assert.That(sword.Attack(), Is.EqualTo(1));
            Assert.That(inside.CurrentHealth, Is.EqualTo(1000f - data.Damage));
            Assert.That(outside.CurrentHealth, Is.EqualTo(1000f)); Assert.That(behind.CurrentHealth, Is.EqualTo(1000f));
            Assert.That(sword.EffectVisual, Is.Not.Null);
            var stroke = sword.EffectVisual.GetComponentsInChildren<LineRenderer>().First();
            var start = stroke.GetPosition(0); var end = stroke.GetPosition(stroke.positionCount - 1);
            Assert.That(Mathf.Atan2(start.y, start.x) * Mathf.Rad2Deg, Is.EqualTo(-30f).Within(.001f));
            Assert.That(Mathf.Atan2(end.y, end.x) * Mathf.Rad2Deg, Is.EqualTo(30f).Within(.001f));
        }
        [Test] public void DurationAddsSeparatelyToFireLevelsAndDoesNotLengthenBombFuse()
        {
            var arsenal = Arsenal("Weapon_fire");
            for (var i = 0; i < 4; i++) arsenal.AcquireOrUpgrade(Data<WeaponData>("Weapon_fire").Id, false);
            var motor = arsenal.gameObject.AddComponent<PlayerMotor>(); var health = arsenal.gameObject.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 100f);
            var progression = arsenal.gameObject.AddComponent<PlayerProgression>(); var passive = Data<PassiveData>("Passive_Duration");
            progression.Initialize(motor, arsenal, health, new ExperienceCurve(new[] { 10 }), Data<WeaponData>("Weapon_fire"), new WeaponData[0], new[] { passive }, new WeaponEvolutionData[0]);
            for (var i = 0; i < 5; i++) typeof(PlayerProgression).GetMethod("Apply", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(progression, new object[] { new UpgradeChoice(passive.ToUpgradeDefinition(), i) });
            Assert.That(arsenal.GetComponent<AreaWeapon>().Duration, Is.EqualTo(3f * 1.4f * 1.5f).Within(.001f));
            Assert.That(Data<PassiveData>("Passive_Duration").EffectValue, Is.EqualTo(.1f));
            arsenal.AcquireOrUpgrade(Data<WeaponData>("Weapon_explosive").Id, true);
            Assert.That(arsenal.GetComponents<AreaWeapon>().Single(w => w.TelemetryId == "weapon.explosive").Duration, Is.EqualTo(.18f));
            arsenal.AcquireOrUpgrade(Data<WeaponData>("Weapon_coins").Id, true);
            Assert.That(arsenal.GetComponent<OrbitCoinWeapon>().Duration, Is.EqualTo(3f).Within(.001f));
        }
        [Test] public void RuntimeFusionRemovesFireAndItsExistingEffectsAndPreservesGlobalBonuses()
        {
            var arsenal = Arsenal("Weapon_Bow"); var recipe = Data<WeaponEvolutionData>("Evolution_Jujakung");
            arsenal.AcquireOrUpgrade(recipe.ConsumedWeapon.Id, true);
            var area = arsenal.GetComponent<AreaWeapon>(); var active = area.FireImmediate();
            arsenal.MultiplyAllDamage(1.4f); arsenal.MultiplyAllDuration(1.3f);
            Assert.That(arsenal.Evolve(recipe.SourceWeapon.Id, recipe.EvolvedWeapon.Id, recipe.ConsumedWeapon.Id), Is.True);
            Assert.That(arsenal.HasWeapon(recipe.ConsumedWeapon.Id), Is.False); Assert.That(active.IsActiveEffect, Is.False);
            Assert.That(arsenal.ActiveWeaponCount, Is.EqualTo(1)); var bow = arsenal.GetComponent<BowProjectileWeapon>();
            Assert.That(bow.Damage, Is.EqualTo(34f * 1.4f).Within(.001f)); Assert.That(bow.FireTrailDuration, Is.EqualTo(1.5f * 1.3f).Within(.001f));
            Assert.That(bow.ProjectileCount, Is.EqualTo(3));
        }
        [Test] public void MissingRuntimeIngredientDoesNotPartiallyEvolve()
        {
            var arsenal = Arsenal("Weapon_Bow"); var recipe = Data<WeaponEvolutionData>("Evolution_Jujakung");
            Assert.That(arsenal.Evolve(recipe.SourceWeapon.Id, recipe.EvolvedWeapon.Id, recipe.ConsumedWeapon.Id), Is.False);
            Assert.That(arsenal.HasWeapon(recipe.SourceWeapon.Id), Is.True); Assert.That(arsenal.HasWeapon(recipe.EvolvedWeapon.Id), Is.False);
        }
        private Health Target(Vector2 position)
        {
            var actor = Actor("Enemy", position); actor.AddComponent<CircleCollider2D>().radius = .1f;
            var health = actor.AddComponent<Health>(); health.Initialize(CombatTeam.Enemy, 1000f); return health;
        }
        [Test] public void ArrowPiercesMultipleTargetsOnlyOnceThenStopsAtRangeAndLeavesTrail()
        {
            var owner = Actor("Arrow owner"); var trail = Actor("Trail").AddComponent<FireTrailField>();
            trail.Launch(owner, Vector2.zero, 12f, .2f, 3f, .5f, "weapon.jujakung", null);
            var arrow = Actor("Arrow").AddComponent<ArrowProjectile>(); var returned = 0;
            arrow.Launch(Vector2.zero, Vector2.right, 34f, 12f, 2f, .2f, "weapon.jujakung", _ => returned++); arrow.ConfigureFireTrail(8f, trail);
            var near = Target(Vector2.right); near.gameObject.AddComponent<BoxCollider2D>().size = Vector2.one * .1f;
            var middle = Target(Vector2.right * 4f); var far = Target(Vector2.right * 7f); var outside = Target(Vector2.right * 9f);
            Physics2D.SyncTransforms(); arrow.Advance(.4f); arrow.Advance(.4f);
            Assert.That(near.CurrentHealth, Is.EqualTo(966f)); Assert.That(middle.CurrentHealth, Is.EqualTo(966f)); Assert.That(far.CurrentHealth, Is.EqualTo(966f));
            Assert.That(outside.CurrentHealth, Is.EqualTo(1000f)); Assert.That(returned, Is.EqualTo(1)); Assert.That(arrow.transform.position.x, Is.EqualTo(8f).Within(.001f));
            Assert.That(trail.End.x, Is.EqualTo(8f)); Assert.That(trail.IsActiveEffect, Is.True); Assert.That(trail.IsExtending, Is.False);
            trail.Advance(.1f); Assert.That(middle.CurrentHealth, Is.EqualTo(954f));
            trail.Advance(0f); Assert.That(trail.DamagePulses, Is.EqualTo(1)); trail.Advance(3f); Assert.That(trail.IsActiveEffect, Is.False);
        }
        [Test] public void ReusedTrailCannotBeMovedOrFinishedByOldArrow()
        {
            var owner = Actor("Owner"); var trail = Actor("Trail").AddComponent<FireTrailField>();
            trail.Launch(owner, Vector2.zero, 12f, .2f, 3f, .5f, "weapon.jujakung", null);
            var arrow = Actor("Arrow").AddComponent<ArrowProjectile>(); arrow.Launch(Vector2.zero, Vector2.right, 34f, 12f, 2f, .2f, "weapon.jujakung", null);
            arrow.ConfigureFireTrail(8f, trail); trail.Cancel();
            trail.Launch(owner, Vector2.up * 4f, 12f, .2f, 3f, .5f, "weapon.jujakung", null);
            arrow.Advance(1f); Assert.That(trail.End, Is.EqualTo(Vector2.up * 4f)); Assert.That(trail.IsExtending, Is.True);
        }
        [Test] public void TrailPoolIsBoundedAndDisablingBowCleansAllEffects()
        {
            var arsenal = Arsenal("Weapon_Jujakung"); var bow = arsenal.GetComponent<BowProjectileWeapon>();
            for (var i = 0; i < Mathf.CeilToInt(BowProjectileWeapon.MaximumActiveTrails / (float)bow.ProjectileCount) + 1; i++) bow.Fire();
            Assert.That(bow.ActiveFireTrails, Is.EqualTo(BowProjectileWeapon.MaximumActiveTrails));
            typeof(BowProjectileWeapon).GetMethod("OnDisable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(bow, null);
            Assert.That(bow.ActiveFireTrails, Is.Zero); Assert.That(bow.ActiveProjectiles, Is.Zero);
        }
        [Test] public void EvolvedSpearKnocksBackOnceEvenWithTwoCollidersAndNormalSpearDoesNot()
        {
            var owner = Actor("Spear owner"); owner.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var spear = owner.AddComponent<LinearMeleeWeapon>(); var data = Data<WeaponData>("Weapon_SpearEvolved");
            spear.Initialize(data.Damage, data.Cooldown, data.Range, data.SecondarySize); spear.SetKnockback(data.KnockbackDistance);
            var target = Target(Vector2.right); target.gameObject.AddComponent<BoxCollider2D>().size = Vector2.one * .1f;
            var enemy = target.gameObject.AddComponent<EnemyActor>(); Physics2D.SyncTransforms(); Assert.That(spear.Attack(), Is.EqualTo(1));
            Assert.That(enemy.KnockbackRemaining, Is.EqualTo(1.5f)); Assert.That(target.CurrentHealth, Is.EqualTo(936f));
            Assert.That(Data<WeaponData>("Weapon_Spear").KnockbackDistance, Is.Zero);
        }
        [Test] public void FireAndExplosionAreReadableAndExplosionRemainsVisibleAfterFrameSkip()
        {
            var owner = Actor("Owner"); var actor = Actor("Area"); actor.AddComponent<SpriteRenderer>(); actor.AddComponent<PrototypeVisual>();
            var area = actor.AddComponent<TimedWeaponArea>(); area.Launch(owner, Vector2.zero, Vector2.one, 1.6f, 45f, .18f, .5f, .75f, true, Color.red, "weapon.explosive", null);
            area.Advance(2f); var visual = actor.GetComponent<WeaponEffectVisual>(); Assert.That(visual.IsBlastVisible, Is.True);
            Assert.That(area.IsActiveEffect, Is.True); area.Advance(.1f); Assert.That(area.DamagePulses, Is.EqualTo(1));
            Assert.That(visual.VisibleFlameCount, Is.Zero); Assert.That(visual.VisibleSparkCount, Is.GreaterThan(1));
            area.Advance(.3f); Assert.That(area.IsActiveEffect, Is.False);
        }
    }
}
