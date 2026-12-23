using System.Linq;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using Joseon.Gameplay.Stage;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Joseon.Core.Tests
{
    public sealed class WihwadoTutorialTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        [Test] public void HeroPresetIsStageScopedAndDoesNotExpandOrdinaryRoster()
        {
            var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(Root + "Stage_TutorialPrototype.asset");
            var scenario = stage.HistoricalScenario;
            Assert.That(scenario.IsConfigured, Is.True);
            Assert.That(TemporaryCharacterCatalog.Count, Is.EqualTo(4));
            Assert.That(scenario.Equipment.Length, Is.EqualTo(4));
            Assert.That(scenario.Equipment.Single(e => e.weapon != null && e.weapon.Id.Value == "weapon.sword").level, Is.EqualTo(5));
            Assert.That(scenario.Equipment.Single(e => e.weapon != null && e.weapon.Id.Value == "weapon.bow").level, Is.EqualTo(3));
            Assert.That(scenario.Equipment.Where(e => e.passive != null).All(e => e.level == 5), Is.True);
            Assert.That(scenario.StartingEvolution.EvolvedWeapon.Id.Value, Is.EqualTo("weapon.sword.long"));
            Assert.That(scenario.SurvivalSeconds, Is.EqualTo(120));
            Assert.That(scenario.RequiredBlockerKills, Is.EqualTo(100));
            Assert.That(scenario.Pursuer.Id.Value, Is.EqualTo("enemy.wihwado.pursuer"));
            Assert.That(scenario.Blocker.Id.Value, Is.EqualTo("enemy.wihwado.blocker"));
            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { Root.TrimEnd('/') }))
            {
                var other = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid));
                if (other != stage) Assert.That(other.HistoricalScenario, Is.Null, other.name);
            }
        }

        [Test] public void DirectionalHeroAndBothEnemyAtlasesHaveCompleteGeometry()
        {
            var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(Root + "Stage_TutorialPrototype.asset");
            var hero = MountedAnimationCatalog.GetResource(stage.HistoricalScenario.MountedAtlas);
            for (var direction = 0; direction < 3; direction++)
            {
                Assert.That(hero.Walk[direction].Length, Is.EqualTo(8));
                Assert.That(hero.Attack[direction].Length, Is.EqualTo(8));
                Assert.That(hero.Walk[direction].Concat(hero.Attack[direction]).All(s => s != null), Is.True);
            }
            foreach (var enemy in stage.EnemyPool.Distinct())
            {
                var clip = EnemyAnimationCatalog.Get(enemy.Behaviour, false, 1, enemy.AnimationResource);
                Assert.That(clip.Frames.All(f => f.Length == 6 && f.All(s => s != null)), Is.True);
                Assert.That(clip.Meshes.All(f => f.All(m => m != null && m.vertexCount > 0)), Is.True);
            }
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void EvolvedSoldierUsesExactlyOneHeldSwordInEveryView(int direction)
        {
            var owner = new GameObject("Single sword views");
            try
            {
                var def = TemporaryCharacterCatalog.Get(0);
                owner.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(def.SpriteResourcePath), Color.white, 1.15f, 10);
                var facing = owner.AddComponent<PlayerFacing>(); facing.SetFromMovement(new[] { Vector2.down, Vector2.right, Vector2.up }[direction]);
                var visual = owner.AddComponent<PlayerSpriteFacingVisual>(); visual.InitializeForCharacter(def); visual.SetLongSwordSkin(true);
                visual.AdvanceGait(.4f, .07f); visual.ApplyFacing();
                Assert.That(visual.UsesSsangryonggeom, Is.True); Assert.That(visual.UsesSaingeom, Is.False);
                Assert.That(visual.HeldSaingeom.enabled, Is.True);
                Assert.That(visual.HeldSaingeom.sprite, Is.SameAs(PlayerSpriteFacingVisual.LongSwordSprite));
                Assert.That(owner.GetComponentsInChildren<SpriteRenderer>().Count(r => r.enabled && r.sprite == PlayerSpriteFacingVisual.LongSwordSprite), Is.EqualTo(1));
                visual.Mount(); visual.ApplyFacing();
                Assert.That(visual.MountedVisual.HeldSword.enabled, Is.True);
                Assert.That(owner.GetComponentsInChildren<SpriteRenderer>().Count(r => r.enabled && r.sprite == PlayerSpriteFacingVisual.LongSwordSprite), Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test] public void SwordLengthIsVisualOnlyAndBowRecipeRemainsFiveThree()
        {
            Assert.That(PlayerSpriteFacingVisual.SsangryonggeomVisualLength, Is.EqualTo(1.2f));
            var sword = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_Sword.asset");
            Assert.That(sword.Range, Is.EqualTo(1.35f)); Assert.That(sword.ArcDegrees, Is.EqualTo(60));
            var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(Root + "Evolution_BowAttackSpeed.asset");
            Assert.That(recipe.RequiredWeaponLevel, Is.EqualTo(5)); Assert.That(recipe.RequiredPassiveLevel, Is.EqualTo(3));
            Assert.That(recipe.EvolvedWeapon.ProjectileCount, Is.EqualTo(3)); Assert.That(recipe.EvolvedWeapon.PiercesToMaximumRange, Is.True);
            Assert.That(recipe.EvolvedWeapon.LeavesFireTrail, Is.False);
            Assert.That(recipe.EvolvedWeapon.Range, Is.EqualTo(recipe.EvolvedWeapon.ProjectileSpeed * recipe.EvolvedWeapon.ProjectileLifetime));
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void HeroAttacksDoNotCompositeASecondTravelSword(int view)
        {
            var owner = new GameObject("Hero single attack blade");
            try
            {
                var def = TemporaryCharacterCatalog.Get(0);
                owner.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(def.SpriteResourcePath), Color.white, 1.15f, 10);
                var facing = owner.AddComponent<PlayerFacing>(); facing.SetFromMovement(new[] { Vector2.down, Vector2.right, Vector2.up }[view]);
                var visual = owner.AddComponent<PlayerSpriteFacingVisual>(); visual.InitializeForCharacter(def);
                visual.SetLongSwordSkin(true);
                visual.Mount("MountedMotion/Mounted_YiSeongGye_v4");
                visual.CommitSpriteAttack(WeaponBehaviourType.SwordArc, facing.Direction); visual.AdvanceGait(.1f, .03f); visual.ApplyFacing();
                Assert.That(visual.MountedVisual.UsesIntegratedSword, Is.True);
                Assert.That(visual.MountedVisual.IsAttacking, Is.True);
                Assert.That(owner.GetComponentsInChildren<MeshRenderer>().Count(r => r.enabled && r.name.StartsWith("Mounted")), Is.EqualTo(1), "A second travel blade must not remain beneath the authored single-blade pose.");
                Assert.That(visual.MountedVisual.HeldSword, Is.Null);
                var mesh = owner.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Mounted rider").sharedMesh;
                var before = mesh.vertices;
                visual.AdvanceGait(.2f, .01f); visual.ApplyFacing();
                Assert.That(mesh.vertices.Zip(before, (a, b) => (a - b).sqrMagnitude).Any(d => d > .0000001f), Is.True,
                    "Hoof in-betweens must continue during the single-blade attack.");
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test] public void TutorialRequiresTwoMinutesThenExactlyOneHundredBlockers()
        {
            var progress = new TutorialBattleProgress(120, 100);
            Assert.That(progress.RecordBlockerKill(), Is.False);
            progress.Advance(119); Assert.That(progress.Phase, Is.EqualTo(TutorialBattlePhase.Pursuit));
            Assert.That(progress.RemainingSurvivalSeconds, Is.EqualTo(1));
            progress.Advance(1); Assert.That(progress.Phase, Is.EqualTo(TutorialBattlePhase.GoryeoBattle));
            for (var i = 0; i < 99; i++) Assert.That(progress.RecordBlockerKill(), Is.True);
            progress.Advance(1000); Assert.That(progress.Phase, Is.EqualTo(TutorialBattlePhase.GoryeoBattle));
            Assert.That(progress.RecordBlockerKill(), Is.True); Assert.That(progress.Phase, Is.EqualTo(TutorialBattlePhase.Complete));
            Assert.That(progress.RecordBlockerKill(), Is.False); Assert.That(progress.BlockerKills, Is.EqualTo(100));
        }

        [Test] public void GakgungPiercesTwoEnemiesOnceEachAndPoolingResetsPiercing()
        {
            var objects = new System.Collections.Generic.List<GameObject>();
            GameObject Create(string name, Vector2 point) { var go = new GameObject(name); go.transform.position = point; objects.Add(go); return go; }
            try
            {
                var arrow = Create("Arrow", Vector2.zero).AddComponent<ArrowProjectile>(); arrow.gameObject.AddComponent<SpriteRenderer>();
                var a = Create("First", Vector2.right).AddComponent<Health>(); a.Initialize(CombatTeam.Enemy, 100);
                a.gameObject.AddComponent<CircleCollider2D>().radius = .1f; a.gameObject.AddComponent<CircleCollider2D>().radius = .12f;
                var b = Create("Second", Vector2.right * 2).AddComponent<Health>(); b.Initialize(CombatTeam.Enemy, 100); b.gameObject.AddComponent<CircleCollider2D>().radius = .1f;
                Physics2D.SyncTransforms(); var releases = 0;
                arrow.Launch(Vector2.zero, Vector2.right, 10, 10, 2, .05f, "weapon.bow.evolved", _ => releases++);
                arrow.ConfigurePiercing(3); arrow.Advance(.25f);
                Assert.That(a.CurrentHealth, Is.EqualTo(90)); Assert.That(b.CurrentHealth, Is.EqualTo(90)); Assert.That(arrow.IsActiveShot, Is.True);
                arrow.Advance(.1f); Assert.That(releases, Is.EqualTo(1)); Assert.That(arrow.transform.position.x, Is.EqualTo(3).Within(.001f));
                arrow.Launch(Vector2.zero, Vector2.right, 10, 10, 2, .05f, "weapon.bow", _ => releases++);
                Assert.That(arrow.IsPiercing, Is.False); arrow.Advance(.25f);
                Assert.That(a.CurrentHealth, Is.EqualTo(80)); Assert.That(b.CurrentHealth, Is.EqualTo(90)); Assert.That(releases, Is.EqualTo(2));
            }
            finally { foreach (var go in objects) Object.DestroyImmediate(go); }
        }

        [Test] public void LocalizedNamesAndNarrationDescribeStageAndNotHistoricalChinesePursuit()
        {
            var table = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_ko.asset");
            Assert.That(table.GetEntry("weapon.bow.name").Value, Is.EqualTo("활"));
            Assert.That(table.GetEntry("weapon.bow.evolved.name").Value, Is.EqualTo("각궁"));
            Assert.That(table.GetEntry("weapon.sword.long.name").Value, Is.EqualTo("쌍룡검"));
            Assert.That(table.GetEntry("tutorial.wihwado.narration").Value, Does.Contain("1388"));
            Assert.That(table.GetEntry("tutorial.wihwado.fiction_notice").Value, Does.Contain("각색"));
            Assert.That(table.GetEntry("tutorial.wihwado.narration").Value, Does.Contain("2분"));
            Assert.That(table.GetEntry("tutorial.wihwado.narration").Value, Does.Contain("100명"));
            Assert.That(table.GetEntry("tutorial.wihwado.pursuit_hint"), Is.Not.Null);
            Assert.That(table.GetEntry("tutorial.wihwado.battle_hint"), Is.Not.Null);
        }
    }
}
