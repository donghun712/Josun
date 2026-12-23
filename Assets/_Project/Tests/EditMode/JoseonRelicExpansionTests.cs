using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class JoseonRelicExpansionTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private static T Data<T>(string file) where T : Object => AssetDatabase.LoadAssetAtPath<T>(Root + file + ".asset");
        [TestCase(false)][TestCase(true)]
        public void ActualStarterHitKillsOpeningInfantryWithoutProfileOrCharacterBonuses(bool arrow)
        {
            var stage = Data<PrototypeStageData>("Stage_Chapter01_01");
            var player = new GameObject("zero external QA player"); var target = new GameObject("zero external QA infantry");
            try
            {
                player.transform.position = new Vector3(15000, 15000); target.transform.position = player.transform.position + Vector3.right;
                player.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
                player.AddComponent<Health>().Initialize(CombatTeam.Player, 100);
                var hp = target.AddComponent<Health>(); hp.Initialize(CombatTeam.Enemy, stage.Infantry.MaxHealth * stage.Wave.Segments[0].HealthMultiplier);
                target.AddComponent<CircleCollider2D>().radius = .15f;
                var hits = 0; hp.Damaged += (_, result) => { if (result.Applied) hits++; };
                Physics2D.SyncTransforms();
                if (arrow)
                {
                    var data = Data<WeaponData>("Weapon_Bow"); var bow = player.AddComponent<BowProjectileWeapon>();
                    bow.Initialize(data.Damage, data.Cooldown, .1f, 10, 1); bow.Fire().Advance(.2f);
                }
                else
                {
                    var data = Data<WeaponData>("Weapon_Sword"); var sword = player.AddComponent<MeleeArcWeapon>();
                    sword.Initialize(data.Damage, data.Cooldown, data.Range, MeleeArcWeapon.InitialHwandoArc); sword.Attack();
                }
                Assert.That(hits, Is.EqualTo(1)); Assert.That(hp.IsAlive, Is.False);
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(target); }
        }
        [Test] public void PhoenixConsumesExactlyOneChargeAndNeverTriggersRunDeathUntilEmpty()
        {
            var actor = new GameObject("phoenix QA"); var hp = actor.AddComponent<Health>();
            try
            {
                hp.Initialize(CombatTeam.Player, 100); hp.AddRevivalCharges(3); var deaths = 0; var revivals = 0;
                hp.Died += _ => deaths++; hp.AutomaticallyRevived += _ => revivals++;
                for (var i = 0; i < 3; i++)
                {
                    var hit = hp.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 200, "qa"), 10 + i * 3);
                    Assert.That(hit.Killed, Is.False); Assert.That(hp.CurrentHealth, Is.EqualTo(50));
                    Assert.That(hp.RevivalCharges, Is.EqualTo(2 - i));
                    Assert.That(hp.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 200, "qa"), 11 + i * 3).Applied, Is.False);
                }
                Assert.That(revivals, Is.EqualTo(3)); Assert.That(deaths, Is.Zero);
                hp.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 200, "qa"), 20);
                Assert.That(deaths, Is.EqualTo(1)); Assert.That(hp.IsAlive, Is.False);
                hp.Initialize(CombatTeam.Player, 100); Assert.That(hp.RevivalCharges, Is.Zero);
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test] public void RegenerationStopsWhenDeadOrPausedAndDoesNotOverflow()
        {
            var actor = new GameObject("regeneration QA"); var hp = actor.AddComponent<Health>();
            try
            {
                hp.Initialize(CombatTeam.Player, 100); hp.AddRegeneration(1);
                hp.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 10, "qa"), 0);
                hp.AdvanceRegeneration(0); Assert.That(hp.CurrentHealth, Is.EqualTo(90));
                hp.AdvanceRegeneration(2); Assert.That(hp.CurrentHealth, Is.EqualTo(92));
                hp.AdvanceRegeneration(20); Assert.That(hp.CurrentHealth, Is.EqualTo(100));
                hp.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 1000, "qa"), 3);
                hp.AdvanceRegeneration(20); Assert.That(hp.CurrentHealth, Is.Zero);
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [TestCase("SingijeonMapae", "Weapon_Singijeon", "Passive_Mapae")]
        [TestCase("EoboLuck", "Weapon_Eobo", "Passive_Luck")]
        public void EvolutionNeedsFivePlusThreeRetiresBaseAndDoesNotConsumePassive(string recipeFile, string weaponFile, string passiveFile)
        {
            var weapon = Data<WeaponData>(weaponFile).ToUpgradeDefinition(); var passive = Data<PassiveData>(passiveFile).ToUpgradeDefinition();
            var recipe = Data<WeaponEvolutionData>("Evolution_" + recipeFile).ToEvolutionDefinition(); var loadout = new LoadoutRuntime();
            for (var i = 0; i < 4; i++) loadout.TryApply(weapon, out _);
            for (var i = 0; i < 3; i++) loadout.TryApply(passive, out _);
            Assert.That(loadout.CanEvolve(recipe), Is.False); loadout.TryApply(weapon, out _);
            Assert.That(loadout.TryEvolve(recipe), Is.True); Assert.That(loadout.CanApply(weapon), Is.False);
            Assert.That(loadout.GetLevel(passive.Id), Is.EqualTo(3));
        }
        [Test] public void NewContentIsInLandPoolsOnlyAndNoDuplicateIds()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { "Assets/_Project" }))
            {
                var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.That(stage.WeaponPool.Count(w => w.Id.Value == "weapon.singijeon"), Is.EqualTo(stage.IsNavalStage ? 0 : 1), stage.RawId);
                Assert.That(stage.PassivePool.Count(p => p.Id.Value == "passive.phoenix"), Is.EqualTo(stage.IsNavalStage ? 0 : 1), stage.RawId);
                Assert.That(stage.PassivePool.Select(p => p.RawId).Distinct().Count(), Is.EqualTo(stage.PassivePool.Length));
            }
        }
        [Test] public void CollectionIsAppendOnlyAndNewEntriesAreInitiallyUncollected()
        {
            WeaponCollectionCatalog.ClearCache(); var profile = new ProfileSaveData();
            foreach (var id in new[] { "weapon.singijeon", "weapon.singijeon.evolved", "weapon.eobo", "weapon.eobo.evolved" })
            {
                Assert.That(WeaponCollectionCatalog.TryGetIndex(id, out var index), Is.True);
                Assert.That(index, Is.GreaterThanOrEqualTo(20)); Assert.That(profile.HasWeaponCollectible(index), Is.False);
                Assert.That(MotionSkinTemplateCatalog.Load().Find(id), Is.Not.Null);
            }
        }
        [TestCase("Passive_Phoenix", "회")][TestCase("Passive_Regeneration", "체력/초")][TestCase("Passive_Mapae", "%")]
        public void PassiveCardsUseCorrectUnits(string file, string unit)
        {
            var definition = Data<PassiveData>(file).ToUpgradeDefinition();
            var view = UpgradeCardPresentation.Create(new UpgradeChoice(definition, 0), new[] { definition }, null);
            Assert.That(view.Description, Does.EndWith(unit)); Assert.That(view.RecommendedPassives, Is.Empty);
        }
        [Test] public void ContinuousStageGrowthNeverDropsAtChapterBoundaries()
        {
            for (var minute = 0; minute < 10; minute++)
            {
                var last = 0f;
                for (var chapter = 1; chapter <= 6; chapter++) for (var stage = 1; stage <= 5; stage++)
                { var current = StandardCampaignBalance.HealthMultiplier(chapter, stage, minute); Assert.That(current, Is.GreaterThan(last)); last = current; }
            }
        }
        [Test] public void ProtectedSpecialAssetsAreByteIdentical()
        {
            string Hash(string name) { using var sha = System.Security.Cryptography.SHA256.Create(); return System.BitConverter.ToString(sha.ComputeHash(System.IO.File.ReadAllBytes(Root + name + ".asset"))).Replace("-", ""); }
            Assert.That(Hash("Weapon_SwordEvolved"), Is.EqualTo("4FCD21A42D674C5DFE5A3F1E02B858FF7C8FE2322B78B3DB3CEEE559BCD5FB98"));
            Assert.That(Hash("Weapon_Jujakung"), Is.EqualTo("539E3FD3357F9EB3642B2E08F6B0C20C337F7153A251181F36F6692554769BCB"));
        }
    }
}
