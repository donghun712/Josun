using System.Collections.Generic;
using Joseon.Core.Content;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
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
    public sealed class TutorialPoisonShieldRevisionTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private readonly List<GameObject> objects = new List<GameObject>();
        private GameObject Actor(string name, Vector2 position)
        {
            var actor = new GameObject(name); actor.transform.position = position; objects.Add(actor); return actor;
        }
        [TearDown] public void Cleanup()
        {
            for (var i = objects.Count - 1; i >= 0; i--) if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }
        private static T Data<T>(string name) where T : Object => AssetDatabase.LoadAssetAtPath<T>(Root + name + ".asset");
        private RegeneratingShieldWeapon Shield()
        {
            var owner = Actor("Shield", Vector2.one * 10000);
            owner.AddComponent<Health>().Initialize(CombatTeam.Player, 100);
            var shield = owner.AddComponent<RegeneratingShieldWeapon>(); shield.Initialize(12); return shield;
        }
        private EnemyActor Enemy(Vector2 position, CombatTeam team = CombatTeam.Enemy)
        {
            var actor = Actor("Enemy", position); actor.AddComponent<Health>().Initialize(team, 100);
            actor.AddComponent<CircleCollider2D>().radius = .1f;
            return actor.AddComponent<EnemyActor>();
        }
        [Test] public void ShieldStrengtheningThroughLevelFiveKeepsBaseRuntimeNameAndIconWithoutRefilling()
        {
            var shield = Shield(); var owner = shield.gameObject; Object.DestroyImmediate(shield);
            var data = Data<WeaponData>("Weapon_Shield");
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(data, new WeaponData[0], new WeaponEvolutionData[0]);
            shield = owner.GetComponent<RegeneratingShieldWeapon>(); shield.TryBlock();
            var item = new LoadoutItemState(data.ToUpgradeDefinition());
            for (var level = 1; level <= 5; level++)
            {
                Assert.That(shield.Level, Is.EqualTo(level)); Assert.That(shield.IsDokkaebi, Is.False);
                Assert.That(shield.CurrentMotifOpacity, Is.Zero); Assert.That(item.IconId, Is.EqualTo("weapon.shield"));
                Assert.That(item.DisplayTitle, Does.Not.Contain("도깨비").And.Not.Contain("Dokkaebi"));
                if (level == 5) break;
                var choice = new UpgradeChoice(data.ToUpgradeDefinition(), level);
                Assert.That(choice.DisplayTitle, Is.EqualTo(item.DisplayTitle)); Assert.That(choice.IconId, Is.EqualTo("weapon.shield"));
                Assert.That(arsenal.AcquireOrUpgrade(data.Id, false), Is.True); Assert.That(item.TryLevelUp(), Is.True);
            }
            Assert.That(shield.IsReady, Is.False); Assert.That(shield.RemainingSeconds, Is.EqualTo(12 / 1.4f).Within(.0001f));
            Assert.That(shield.BlockCount, Is.EqualTo(1)); Assert.That(shield.RegenerationCount, Is.Zero);
            Assert.That(arsenal.AcquireOrUpgrade(data.Id, false), Is.False);
            Assert.That(owner.GetComponents<RegeneratingShieldWeapon>().Length, Is.EqualTo(1));
        }
        [Test] public void DokkaebiBreakPushesOnlyLivingNearbyEnemiesOnceAndDealsNoDamage()
        {
            var shield = Shield(); shield.SetEvolved(true); var center = (Vector2)shield.transform.position;
            var near = Enemy(center + Vector2.right * .6f); near.gameObject.AddComponent<BoxCollider2D>().size = Vector2.one * .1f;
            var far = Enemy(center + Vector2.right * 2f);
            var dead = Enemy(center + Vector2.up * .6f); dead.GetComponent<Health>().TakeDamage(new DamageRequest(null, CombatTeam.Player, 1000));
            var friendly = Enemy(center + Vector2.left * .6f, CombatTeam.Player);
            Physics2D.SyncTransforms();
            var result = shield.GetComponent<Health>().TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 20), 0);
            Assert.That(result.Blocked, Is.True); Assert.That(result.Applied, Is.False);
            Assert.That(shield.LastBreakKnockbackCount, Is.EqualTo(1));
            Assert.That(near.KnockbackRemaining, Is.EqualTo(.25f)); Assert.That(near.GetComponent<Health>().CurrentHealth, Is.EqualTo(100));
            Assert.That(far.KnockbackRemaining, Is.Zero); Assert.That(dead.KnockbackRemaining, Is.Zero); Assert.That(friendly.KnockbackRemaining, Is.Zero);
            Assert.That(shield.TryBlock(), Is.False); Assert.That(shield.BlockCount, Is.EqualTo(1));
        }
        [Test] public void BaseShieldDoesNotPushAndHeldDokkaebiNeverAccumulatesCharges()
        {
            var shield = Shield(); var enemy = Enemy((Vector2)shield.transform.position + Vector2.up * .5f); Physics2D.SyncTransforms();
            shield.TryBlock(); Assert.That(enemy.KnockbackRemaining, Is.Zero);
            shield.Advance(12); shield.SetLevel(5); Assert.That(shield.IsDokkaebi, Is.False);
            shield.SetEvolved(true); shield.Advance(1000);
            Assert.That(shield.IsReady, Is.True); Assert.That(shield.RegenerationCount, Is.EqualTo(1));
            Assert.That(shield.TryBlock(), Is.True); Assert.That(shield.TryBlock(), Is.False);
            Assert.That(shield.RegenerationCount, Is.EqualTo(1));
        }
        [Test] public void ShieldMotifIsTransparentSpriteAndFaintAtRestAndBreak()
        {
            var sprite = Resources.Load<Sprite>("PrototypeArt/Weapon_DokkaebiShield_v1"); Assert.That(sprite, Is.Not.Null);
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(sprite));
            Assert.That(importer.alphaIsTransparency, Is.True); Assert.That(importer.DoesSourceTextureHaveAlpha(), Is.True);
            var shield = Shield(); Assert.That(shield.CurrentMotifOpacity, Is.Zero); shield.SetLevel(5);
            Assert.That(shield.CurrentMotifOpacity, Is.Zero); shield.SetEvolved(true);
            Assert.That(shield.CurrentMotifOpacity, Is.EqualTo(.10f));
            shield.TryBlock(); Assert.That(shield.CurrentMotifOpacity, Is.LessThanOrEqualTo(.14f));
            shield.Advance(.3f); Assert.That(shield.CurrentMotifOpacity, Is.Zero);
            shield.Advance(12); Assert.That(shield.CurrentMotifOpacity, Is.EqualTo(.10f));
            Assert.That(PrototypeItemIcons.Get("weapon.shield.dokkaebi"), Is.SameAs(Resources.Load<Texture2D>(HistoricalItemIconCatalog.ResourceRoot + "DokkaebiShield")));
            Assert.That(sprite.texture, Is.SameAs(Resources.Load<Texture2D>("PrototypeArt/Weapon_DokkaebiShield_v1")), "Combat overlay remains separate from UI-only art.");
        }
        [Test] public void GarlicRecipeKeepsFiveThreeRequirementsAndStatsAndHasDistinctIcon()
        {
            var recipe = Data<WeaponEvolutionData>("Evolution_fire"); var weapon = recipe.EvolvedWeapon;
            Assert.That(recipe.RequiredWeaponLevel, Is.EqualTo(5)); Assert.That(recipe.RequiredPassiveLevel, Is.EqualTo(3));
            Assert.That(recipe.RequiredPassive.RawId, Is.EqualTo("passive.duration")); Assert.That(weapon.RawId, Is.EqualTo("weapon.fire.evolved"));
            Assert.That(weapon.Damage, Is.EqualTo(18f).Within(.001f)); Assert.That(weapon.EffectDuration, Is.EqualTo(4f));
            Assert.That(weapon.ToUpgradeDefinition().Title, Does.Contain("마늘").Or.Contain("Garlic"));
            Assert.That(PrototypeItemIcons.Get("weapon.fire.evolved"), Is.Not.SameAs(PrototypeItemIcons.Get("weapon.fire")));
        }
        [Test] public void ArsenalEvolutionActuallySpawnsPoisonAndRetiresFire()
        {
            var owner = Actor("Garlic owner", Vector2.one * 10000); owner.AddComponent<PlayerFacing>();
            var fire = Data<WeaponData>("Weapon_fire"); var recipe = Data<WeaponEvolutionData>("Evolution_fire");
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(fire, new WeaponData[0], new[] { recipe });
            var old = owner.GetComponent<AreaWeapon>().FireImmediate(); Assert.That(old.GetComponent<WeaponEffectVisual>().IsPoison, Is.False);
            Assert.That(arsenal.Evolve(fire.Id, recipe.EvolvedWeapon.Id), Is.True);
            var area = owner.GetComponent<AreaWeapon>().FireImmediate(); var visual = area.GetComponent<WeaponEffectVisual>();
            Assert.That(visual.IsPoison, Is.True); Assert.That(visual.VisibleFlameCount, Is.Zero); Assert.That(visual.VisiblePoisonMoteCount, Is.EqualTo(9));
            Assert.That(visual.AreaTint.b, Is.GreaterThan(visual.AreaTint.r)); Assert.That(visual.AreaTint.a, Is.LessThanOrEqualTo(.12f));
            Assert.That(arsenal.AcquireOrUpgrade(fire.Id, true), Is.False);
        }
        [TestCase("weapon.fire", false)] [TestCase("weapon.fire.evolved", true)] [TestCase("weapon.jujakung", false)]
        public void PoisonIsExclusiveToGarlicAndCancellationHidesMotes(string id, bool poison)
        {
            var owner = Actor("Owner", Vector2.one * 10000); var effect = Actor("Area", Vector2.one * 10000).AddComponent<TimedWeaponArea>();
            effect.Launch(owner, owner.transform.position, owner.transform.position, 1, 10, 4, .5f, 0, false, Color.red, id, null);
            var visual = effect.GetComponent<WeaponEffectVisual>(); Assert.That(visual.IsPoison, Is.EqualTo(poison));
            effect.Advance(.1f); Assert.That(effect.DamagePulses, Is.EqualTo(1)); effect.Advance(.5f); Assert.That(effect.DamagePulses, Is.EqualTo(2));
            effect.Cancel(); Assert.That(visual.VisiblePoisonMoteCount, Is.Zero); Assert.That(visual.VisibleFlameCount, Is.Zero);
        }
        [TestCase(826, 400)] [TestCase(1280, 720)] [TestCase(1920, 1080)]
        public void GuideBoxContainsMeasuredTextAndAvoidsMinimapAndEquipment(float width, float height)
        {
            var screen = new Vector2(width, height); var box = CombatPrototypeHud.TutorialGuidePanelRect(screen, 84);
            var text = CombatPrototypeHud.TutorialGuideTextRect(box);
            Assert.That(box.Overlaps(BossMinimap.PanelRect(screen)), Is.False);
            Assert.That(box.Overlaps(CombatPrototypeHud.LoadoutPanelRect(screen)), Is.False);
            Assert.That(text.height, Is.GreaterThanOrEqualTo(64)); Assert.That(text.yMin, Is.GreaterThan(box.yMin)); Assert.That(text.yMax, Is.LessThan(box.yMax));
            Assert.That(box.xMin, Is.GreaterThanOrEqualTo(0)); Assert.That(box.xMax, Is.LessThanOrEqualTo(width)); Assert.That(box.yMin, Is.GreaterThanOrEqualTo(0));
        }
        [Test] public void TutorialUsesMingAndExplicitTwoLineHintsInBothLanguages()
        {
            foreach (var language in new[] { "ko", "en" })
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_" + language + ".asset");
                foreach (var key in new[] { "tutorial.wihwado.narration", "tutorial.wihwado.pursuit_hint", "stage.prototype.tutorial.description", "enemy.wihwado.pursuer.name" })
                {
                    Assert.That(table.GetEntry(key).Value, Does.Not.Contain("중국").And.Not.Contain("Chinese"));
                    Assert.That(table.GetEntry(key).Value, Does.Contain(language == "ko" ? "명나라" : "Ming"));
                }
                Assert.That(table.GetEntry("tutorial.wihwado.pursuit_hint").Value.Split('\n').Length, Is.EqualTo(2));
                Assert.That(table.GetEntry("tutorial.wihwado.battle_hint").Value.Split('\n').Length, Is.EqualTo(2));
            }
        }
    }
}
