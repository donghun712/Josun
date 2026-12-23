using System.Linq;
using Joseon.Core.Content;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class WeaponRevisionTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";

        [Test]
        public void BowLevelsOneToFiveAddArrowsAndGakgungUsesThreePiercingArrows()
        {
            var owner = new GameObject("Bow Upgrade Test"); owner.AddComponent<PlayerFacing>();
            try
            {
                var data = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_Bow.asset");
                var evolved = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_BowEvolved.asset");
                var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(Root + "Evolution_BowAttackSpeed.asset");
                var arsenal = owner.AddComponent<PlayerArsenal>();
                arsenal.Initialize(data, new[] { data }, new[] { recipe });
                arsenal.MultiplyAllDamage(1.5f); arsenal.MultiplyAllCooldown(.8f);
                var bow = owner.GetComponent<BowProjectileWeapon>();
                Assert.That(data.ToUpgradeDefinition().Effect, Is.EqualTo(UpgradeType.ProjectileCount));
                for (var level = 1; level <= 5; level++)
                {
                    if (level > 1) Assert.That(arsenal.AcquireOrUpgrade(data.Id, false), Is.True);
                    Assert.That(bow.ProjectileCount, Is.EqualTo(level));
                    Assert.That(bow.Damage, Is.EqualTo(19f * 1.5f).Within(.001f));
                    Assert.That(bow.Cooldown, Is.EqualTo(.78f * .8f).Within(.001f));
                }
                arsenal.AcquireOrUpgrade(data.Id, false); Assert.That(bow.ProjectileCount, Is.EqualTo(5));
                bow.Fire(); Assert.That(bow.ActiveProjectiles, Is.EqualTo(5));
                Assert.That(arsenal.Evolve(data.Id, evolved.Id), Is.True);
                var evolution = owner.GetComponent<BowProjectileWeapon>();
                Assert.That(evolution.ProjectileCount, Is.EqualTo(3));
                Assert.That(evolution.PiercesToMaximumRange, Is.True);
                Assert.That(evolution.Damage, Is.EqualTo(27f * 1.5f).Within(.001f));
                Assert.That(evolution.Cooldown, Is.EqualTo(.65f * .8f).Within(.001f));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void FanHasExactArrowCountSymmetricAimAndSingleFeedback(int count)
        {
            var owner = new GameObject("Volley Test"); var facing = owner.AddComponent<PlayerFacing>();
            var reports = 0;
            System.Action<GameObject, WeaponBehaviourType, Vector2> listener = (source, _, _) => { if (source == owner) reports++; };
            WeaponAttackFeedback.AnyPerformed += listener;
            try
            {
                var bow = owner.AddComponent<BowProjectileWeapon>(); bow.Initialize(19f, .78f, .18f, 9.5f, 2f);
                facing.SetFromMovement(Vector2.right); bow.SetProjectileCount(count); var first = bow.Fire();
                Assert.That(bow.ActiveProjectiles, Is.EqualTo(count));
                facing.SetFromMovement(Vector2.up);
                var angles = first.transform.parent.GetComponentsInChildren<ArrowProjectile>()
                    .Select(arrow => Vector2.SignedAngle(Vector2.right, arrow.transform.right)).OrderBy(value => value).ToArray();
                for (var i = 0; i < count; i++)
                    Assert.That(angles[i], Is.EqualTo((i - (count - 1) * .5f) * BowProjectileWeapon.FanStepDegrees).Within(.01f));
                Assert.That(reports, Is.EqualTo(1));
                var created = bow.ProjectilesCreated;
                bow.CancelAllShots(); Assert.That(bow.ActiveProjectiles, Is.Zero);
                bow.Fire(); Assert.That(bow.ProjectilesCreated, Is.EqualTo(created));
                typeof(BowProjectileWeapon).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(bow, null);
                Assert.That(bow.ActiveProjectiles, Is.Zero);
            }
            finally { WeaponAttackFeedback.AnyPerformed -= listener; Object.DestroyImmediate(owner); }
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void SecondaryWeaponsNeverChangeTheBodyOrAttackStrokeEvenWhenIdle(int index)
        {
            var owner = new GameObject("Primary Animation Test"); owner.AddComponent<SpriteRenderer>();
            var definition = TemporaryCharacterCatalog.Get(index);
            owner.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
            owner.AddComponent<PlayerFacing>(); var visual = owner.AddComponent<PlayerSpriteFacingVisual>(); visual.InitializeForCharacter(definition);
            var feedback = owner.AddComponent<PlayerAttackVisual>();
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(PlayerAttackVisual).GetMethod("Awake", flags).Invoke(feedback, null);
            typeof(PlayerAttackVisual).GetMethod("OnEnable", flags).Invoke(feedback, null);
            try
            {
                foreach (WeaponBehaviourType style in System.Enum.GetValues(typeof(WeaponBehaviourType)))
                {
                    if (style == (WeaponBehaviourType)index) continue;
                    WeaponAttackFeedback.Prepare(owner, style, Vector2.right, .1f); WeaponAttackFeedback.Report(owner, style, Vector2.right);
                    Assert.That(visual.IsSpriteAttacking, Is.False); Assert.That(feedback.FeedbackCount, Is.Zero);
                    Assert.That(owner.GetComponent<SpriteAttackMotion>().AttackCount, Is.Zero);
                }
                WeaponAttackFeedback.Prepare(owner, (WeaponBehaviourType)index, Vector2.right, .1f);
                Assert.That(visual.IsPreparingAttack, Is.True);
                WeaponAttackFeedback.Report(owner, (WeaponBehaviourType)index, Vector2.right);
                Assert.That(visual.ActiveAttackStyle, Is.EqualTo((WeaponBehaviourType)index)); Assert.That(visual.CurrentAttackFrame, Is.EqualTo(3));
                Assert.That(feedback.FeedbackCount, Is.EqualTo(1));
            }
            finally { typeof(PlayerAttackVisual).GetMethod("OnDisable", flags).Invoke(feedback, null); Object.DestroyImmediate(owner); }
        }

        [Test]
        public void RetiredIdsAreAbsentFromEveryStageRegistryAndLocalization()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { Root.TrimEnd('/') }))
            {
                var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.That(stage.WeaponPool.All(w => !w.Id.Value.Contains("hwacha")), Is.True, stage.name);
                Assert.That(stage.EvolutionPool.All(w => !w.Id.Value.Contains("hwacha")), Is.True, stage.name);
            }
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(Root + "ContentRegistry_Prototype.asset");
            Assert.That(registry.Definitions.All(d => !d.Id.Value.Contains("hwacha")), Is.True);
            foreach (var locale in new[] { "ko", "en" })
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_" + locale + ".asset");
                Assert.That(table.GetEntry("weapon.hwacha.name"), Is.Null);
                Assert.That(table.GetEntry("evolution.hwacha.description"), Is.Null);
                Assert.That(table.GetEntry("weapon.bow.description").Value, Does.Contain("+1"));
            }
        }
    }
}
