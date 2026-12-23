using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class SwordEvolutionBranchTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private GameObject owner;
        [TearDown] public void Cleanup() { if (owner != null) Object.DestroyImmediate(owner); }
        private static WeaponEvolutionData Recipe(string name) => AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(Root + name + ".asset");
        private static void Level(LoadoutRuntime loadout, UpgradeDefinition definition, int level)
        { while (loadout.GetLevel(definition.Id) < level) Assert.That(loadout.TryApply(definition, out _), Is.True); }

        [TestCase(4, 3, false)] [TestCase(5, 2, false)] [TestCase(5, 3, true)]
        public void OrdinaryLongswordRequiresActualFiveAndThreeButNoLuck(int weaponLevel, int attackLevel, bool ready)
        {
            var ordinary = Recipe("Evolution_YiSunSinLongSword"); var special = Recipe("Evolution_SwordAttackPower");
            Assert.That(ordinary.RequiredWeaponLevel, Is.EqualTo(5)); Assert.That(ordinary.RequiredPassiveLevel, Is.EqualTo(3));
            Assert.That(ordinary.AdditionalRequiredPassive, Is.Null);
            var loadout = new LoadoutRuntime(); Level(loadout, ordinary.SourceWeapon.ToUpgradeDefinition(), weaponLevel);
            Level(loadout, ordinary.RequiredPassive.ToUpgradeDefinition(), attackLevel);
            Assert.That(loadout.CanEvolve(ordinary.ToEvolutionDefinition()), Is.EqualTo(ready));
            Assert.That(loadout.CanEvolve(special.ToEvolutionDefinition()), Is.False);
            var choices = new UpgradeChoiceService().CreateChoices(5, 10, loadout,
                new[] { ordinary.SourceWeapon.ToUpgradeDefinition(), ordinary.RequiredPassive.ToUpgradeDefinition() },
                new[] { special.ToEvolutionDefinition(), ordinary.ToEvolutionDefinition() });
            Assert.That(choices.Any(choice => choice.IsEvolution), Is.EqualTo(ready));
            if (ready) Assert.That(choices[0].DisplayTitle, Is.EqualTo("쌍룡검"));
            foreach (var choice in choices.Where(choice => !choice.IsEvolution && choice.Definition.Id == ordinary.SourceWeapon.Id))
                Assert.That(choice.DisplayTitle, Does.Contain("환도").And.Not.Contain("사인검"));
        }

        [Test] public void LongswordInheritsAttainedDamageAndSpeedAndAddsExactlyFiftyPercentRange()
        {
            var ordinary = Recipe("Evolution_YiSunSinLongSword"); var special = Recipe("Evolution_SwordAttackPower");
            owner = new GameObject("Longsword stat inheritance"); owner.AddComponent<PlayerFacing>();
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(ordinary.SourceWeapon, new WeaponData[0], new[] { special, ordinary });
            for (var level = 1; level < 5; level++) Assert.That(arsenal.AcquireOrUpgrade(ordinary.SourceWeapon.Id, false), Is.True);
            arsenal.MultiplyAllDamage(1.4f); arsenal.MultiplyAllRange(1.2f); arsenal.MultiplyAllCooldown(.8f);
            var source = owner.GetComponent<MeleeArcWeapon>(); var range = source.Range; var damage = source.Damage; var cooldown = source.Cooldown; var arc = source.ArcDegrees;
            Assert.That(source.IsSaingeom, Is.False);
            Assert.That(arsenal.Evolve(ordinary.SourceWeapon.Id, ordinary.EvolvedWeapon.Id), Is.True);
            var evolved = owner.GetComponent<MeleeArcWeapon>();
            Assert.That(evolved.Range, Is.EqualTo(range * 1.5f).Within(.0001f)); Assert.That(evolved.Damage, Is.EqualTo(damage).Within(.0001f));
            Assert.That(evolved.Cooldown, Is.EqualTo(cooldown).Within(.0001f)); Assert.That(arc, Is.EqualTo(60)); Assert.That(evolved.ArcDegrees, Is.EqualTo(90));
            Assert.That(evolved.StrikesPerAttack, Is.EqualTo(2)); Assert.That(evolved.IsSaingeom || evolved.HasAlternatingStrikes, Is.False);
            Assert.That(arsenal.ActiveWeaponCount, Is.EqualTo(1)); Assert.That(arsenal.AcquireOrUpgrade(ordinary.SourceWeapon.Id, true), Is.False);
        }

        [Test] public void BothBranchesAreAvailableWhenReadyAndChoosingOneRetiresTheOther()
        {
            var ordinary = Recipe("Evolution_YiSunSinLongSword"); var special = Recipe("Evolution_SwordAttackPower");
            var loadout = new LoadoutRuntime(); var source = ordinary.SourceWeapon.ToUpgradeDefinition();
            Level(loadout, source, 5); Level(loadout, ordinary.RequiredPassive.ToUpgradeDefinition(), 3); Level(loadout, special.AdditionalRequiredPassive.ToUpgradeDefinition(), 3);
            var choices = new UpgradeChoiceService().CreateChoices(3, 10, loadout, new UpgradeDefinition[0], new[] { special.ToEvolutionDefinition(), ordinary.ToEvolutionDefinition() });
            Assert.That(choices.Length, Is.EqualTo(2)); Assert.That(choices.All(choice => choice.IsEvolution), Is.True);
            Assert.That(loadout.TryEvolve(ordinary.ToEvolutionDefinition()), Is.True);
            Assert.That(loadout.CanEvolve(special.ToEvolutionDefinition()), Is.False); Assert.That(loadout.CanApply(source), Is.False);
            Assert.That(loadout.Weapons.Count, Is.EqualTo(1)); Assert.That(loadout.GetLevel(ordinary.RequiredPassive.Id), Is.EqualTo(3));
            Assert.That(loadout.GetLevel(special.AdditionalRequiredPassive.Id), Is.EqualTo(3));
        }
    }
}
