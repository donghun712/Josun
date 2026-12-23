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
using UnityEngine.Localization.Tables;

namespace Joseon.Core.Tests
{
    public sealed class SaingeomShieldRevisionTests
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private GameObject actor;
        [TearDown] public void Cleanup() { if (actor != null) Object.DestroyImmediate(actor); }
        private RegeneratingShieldWeapon Shield()
        {
            actor = new GameObject("Shield test"); actor.AddComponent<Health>().Initialize(CombatTeam.Player, 100);
            var shield = actor.AddComponent<RegeneratingShieldWeapon>(); shield.Initialize(12); return shield;
        }
        [Test] public void ShieldBlocksOnlyOneAttackThenRegeneratesWithoutStacking()
        {
            var shield = Shield(); var health = actor.GetComponent<Health>(); var request = new DamageRequest(null, CombatTeam.Enemy, 17);
            Assert.That(health.TakeDamage(request, 0).Applied, Is.False); Assert.That(health.CurrentHealth, Is.EqualTo(100));
            Assert.That(shield.IsReady, Is.False); Assert.That(shield.BlockCount, Is.EqualTo(1));
            Assert.That(health.TakeDamage(request, 1).Applied, Is.True); Assert.That(health.CurrentHealth, Is.EqualTo(83));
            shield.Advance(11.99f); Assert.That(shield.IsReady, Is.False);
            shield.Advance(.02f); Assert.That(shield.IsReady, Is.True); Assert.That(shield.RegenerationCount, Is.EqualTo(1));
            shield.Advance(1200); Assert.That(shield.RemainingSeconds, Is.Zero); Assert.That(shield.RegenerationCount, Is.EqualTo(1));
            Assert.That(health.TakeDamage(request, 2).Applied, Is.False); Assert.That(health.TakeDamage(request, 3).Applied, Is.True);
        }
        [Test] public void InvalidOrInvulnerableDamageDoesNotConsumeShieldAndPausedTimerDoesNotAdvance()
        {
            var shield = Shield(); var health = actor.GetComponent<Health>();
            health.Initialize(CombatTeam.Player, 100, .45f);
            Assert.That(health.TakeDamage(new DamageRequest(null, CombatTeam.Player, 10), 0).Applied, Is.False);
            Assert.That(health.TakeDamage(new DamageRequest(null, CombatTeam.Neutral, 10), 0).Applied, Is.False);
            Assert.That(health.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 0), 0).Applied, Is.False);
            Assert.That(shield.IsReady, Is.True);
            health.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 10), 1);
            Assert.That(health.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 10), 1.1f).Applied, Is.False);
            Assert.That(shield.BlockCount, Is.EqualTo(1)); shield.Advance(0); Assert.That(shield.RemainingSeconds, Is.EqualTo(12));
            shield.enabled = false; shield.Advance(100); Assert.That(shield.RemainingSeconds, Is.EqualTo(12));
            Assert.That(health.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 10), 2).Applied, Is.True);
        }
        [Test] public void ShieldConsumesIncomingProjectileWithoutDamageOrRepeatedRelease()
        {
            var shield = Shield(); actor.transform.position = new Vector3(10000, 10000, 0);
            actor.AddComponent<CircleCollider2D>().radius = .2f;
            var shotActor = new GameObject("Shield projectile test");
            try
            {
                var shot = shotActor.AddComponent<Joseon.Gameplay.Enemies.EnemyProjectile>(); var released = 0;
                Physics2D.SyncTransforms();
                shot.Launch((Vector2)actor.transform.position + Vector2.left, Vector2.right, 25, 10, 5, .1f, _ => released++);
                shot.Advance(.2f);
                Assert.That(shot.IsActiveShot, Is.False); Assert.That(released, Is.EqualTo(1));
                Assert.That(actor.GetComponent<Health>().CurrentHealth, Is.EqualTo(100)); Assert.That(shield.BlockCount, Is.EqualTo(1));
                shot.Advance(.2f); shot.Cancel(); Assert.That(released, Is.EqualTo(1));
                shield.Advance(12);
                var result = actor.GetComponent<Health>().TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 25), Time.time + 1f);
                Assert.That(result.Blocked, Is.True); Assert.That(result.Applied, Is.False);
            }
            finally { Object.DestroyImmediate(shotActor); }
        }
        [Test] public void ShieldUpgradeIsAdditiveAndPassiveLayerMultipliesWithoutRefilling()
        {
            var shield = Shield(); Object.DestroyImmediate(shield);
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_Shield.asset");
            var arsenal = actor.AddComponent<PlayerArsenal>(); arsenal.Initialize(data, new WeaponData[0], new WeaponEvolutionData[0]);
            shield = actor.GetComponent<RegeneratingShieldWeapon>(); shield.TryBlock();
            for (var i = 0; i < 4; i++) Assert.That(arsenal.AcquireOrUpgrade(data.Id, false), Is.True);
            Assert.That(shield.IsReady, Is.False); Assert.That(shield.Cooldown, Is.EqualTo(12 / 1.4f).Within(.0001f));
            Assert.That(shield.RemainingSeconds, Is.EqualTo(shield.Cooldown).Within(.0001f));
            arsenal.MultiplyAllCooldown(1 / 1.4f); Assert.That(shield.Cooldown, Is.EqualTo(12 / 1.4f / 1.4f).Within(.0001f));
            Assert.That(arsenal.AcquireOrUpgrade(data.Id, false), Is.False);
            Assert.That(arsenal.ActiveWeaponCount, Is.EqualTo(1)); Assert.That(actor.GetComponents<RegeneratingShieldWeapon>().Length, Is.EqualTo(1));
        }
        [TestCase("weapon.matchlock")] [TestCase("weapon.explosive")]
        [TestCase("weapon.matchlock.evolved")] [TestCase("weapon.explosive.evolved")]
        public void CampaignWeaponGateUnlocksWithImjinEntryAndPreservesLegacyUnlocks(string id)
        {
            var profile = new ProfileSaveData(); profile.Normalize(); Assert.That(WeaponUnlockRules.IsUnlocked(profile, id), Is.False);
            var record = typeof(ProfileSaveData).GetMethod("RecordStageClear", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            for (var i = 2; i < 16; i++) record.Invoke(profile, new object[] { i });
            Assert.That(WeaponUnlockRules.IsUnlocked(profile, id), Is.False);
            record.Invoke(profile, new object[] { 16 }); Assert.That(profile.IsStageUnlocked(17), Is.True);
            Assert.That(WeaponUnlockRules.IsUnlocked(profile, id), Is.True);
            var legacy = JsonUtility.FromJson<ProfileSaveData>("{\"schemaVersion\":7,\"unlockedCharacterMask\":15}"); legacy.Normalize();
            Assert.That(WeaponUnlockRules.IsUnlocked(legacy, id), Is.True);
            Assert.That(WeaponUnlockRules.IsUnlocked(null, id), Is.False);
        }
        [TestCase("weapon.sword")] [TestCase("weapon.spear")] [TestCase("weapon.bow")] [TestCase("weapon.shield")]
        public void NonHistoricalGateWeaponsAreAvailableFromStart(string id) => Assert.That(WeaponUnlockRules.IsUnlocked(new ProfileSaveData(), id), Is.True);
        [Test] public void AllLocalizationAndDataNamesAreCleanAndNewNamesArePresent()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:StringTable", new[] { "Assets/_Project/Localization" }))
                foreach (var entry in AssetDatabase.LoadAssetAtPath<StringTable>(AssetDatabase.GUIDToAssetPath(guid)).Values)
                    Assert.That(entry.Value, Does.Not.Contain("임시 ").And.Not.Contain("Temporary "));
            Assert.That(ContentDisplayNames.Clean("임시 도검 / 활 / 폭발 투척 / 부활"), Is.EqualTo("환도 / 활 / 비격진천뢰 / 부활"));
            foreach (var guid in AssetDatabase.FindAssets("t:WeaponData", new[] { Root.TrimEnd('/') }))
                Assert.That(AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(guid)).ToUpgradeDefinition().Title, Does.Not.Contain("임시"));
            Assert.That(SaingeomSkinCatalog.Sword, Is.Not.Null); Assert.That(PrototypeItemIcons.Get("weapon.sword.saingeom"), Is.Not.Null);
        }
        [Test] public void SwordLv5RemainsHwandoUntilSeparateSaingeomEvolution()
        {
            actor = new GameObject("Sword max upgrade"); actor.AddComponent<PlayerFacing>();
            var sword = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_Sword.asset");
            var recipe = AssetDatabase.LoadAssetAtPath<WeaponEvolutionData>(Root + "Evolution_SwordAttackPower.asset");
            var arsenal = actor.AddComponent<PlayerArsenal>(); arsenal.Initialize(sword, new WeaponData[0], new[] { recipe });
            var item = new LoadoutItemState(sword.ToUpgradeDefinition());
            for (var i = 0; i < 3; i++) { item.TryLevelUp(); arsenal.AcquireOrUpgrade(sword.Id, false); }
            Assert.That(actor.GetComponent<MeleeArcWeapon>().IsSaingeom, Is.False);
            Assert.That(item.DisplayTitle, Does.Contain("환도"));
            var choice = new UpgradeChoice(item.Definition, 4); Assert.That(choice.DisplayTitle, Is.EqualTo("환도"));
            item.TryLevelUp(); arsenal.AcquireOrUpgrade(sword.Id, false);
            Assert.That(item.DisplayTitle, Is.EqualTo("환도")); Assert.That(item.IconId, Is.EqualTo("weapon.sword"));
            Assert.That(actor.GetComponent<MeleeArcWeapon>().IsSaingeom, Is.False);
            Assert.That(recipe.RequiredWeaponLevel, Is.EqualTo(5)); Assert.That(recipe.RequiredPassiveLevel, Is.EqualTo(3));
            Assert.That(arsenal.Evolve(sword.Id, recipe.EvolvedWeapon.Id), Is.True);
            Assert.That(actor.GetComponent<MeleeArcWeapon>().IsSaingeom, Is.True);
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void SwordSkinDoesNotChangeBodyGaitOrOtherStartingWeapons(int index)
        {
            actor = new GameObject("Saingeom character QA"); actor.AddComponent<SpriteRenderer>();
            var definition = TemporaryCharacterCatalog.Get(index);
            actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
            actor.AddComponent<PlayerFacing>(); var visual = actor.AddComponent<PlayerSpriteFacingVisual>(); visual.InitializeForCharacter(definition);
            visual.AdvanceGait(.4f, .1f); var phase = visual.GaitPhase;
            visual.SetSwordSkin(true); Assert.That(visual.UsesSaingeom, Is.EqualTo(index == 0)); Assert.That(visual.GaitPhase, Is.EqualTo(phase));
            foreach (var direction in new[] { Vector2.down, Vector2.up, Vector2.right, Vector2.left })
            {
                actor.GetComponent<PlayerFacing>().SetFromMovement(direction);
                for (var frame = 0; frame < 8; frame++)
                {
                    visual.AdvanceGait(.3f, .1f); visual.ApplyFacing();
                    if (index == 0) { Assert.That(visual.HeldSaingeom.enabled, Is.True); Assert.That(visual.MotionGeometryVertexCount, Is.GreaterThan(0)); }
                }
                visual.CommitSpriteAttack((WeaponBehaviourType)index, direction);
                for (var frame = 0; frame < 3; frame++)
                {
                    visual.AdvanceSpriteAttack(.07f); visual.ApplyFacing();
                    if (index == 0) Assert.That(visual.HeldSaingeom.enabled, Is.True);
                    Assert.That(visual.RenderedBodyHeight, Is.EqualTo(1.15f).Within(.02f));
                    Assert.That(visual.UsesMovingAttackLegs, Is.True);
                }
                visual.CancelSpriteAttack();
            }
        }
        [Test] public void EverySwordWalkAndAttackFrameHasReplacementGeometryAndFiniteHandAnchor()
        {
            var frames = PlayerAnimationCatalog.Walk(0).Concat(PlayerAnimationCatalog.Attack(WeaponBehaviourType.SwordArc))
                .Concat(Resources.LoadAll<Sprite>(TemporaryCharacterCatalog.Get(0).SideWalkResourcePath)).ToArray();
            Assert.That(frames.Length, Is.EqualTo(38));
            foreach (var frame in frames)
            {
                var pose = SaingeomSkinCatalog.Get(frame); Assert.That(pose, Is.Not.Null, frame.name);
                Assert.That(pose.bladeLength, Is.GreaterThan(10)); Assert.That(pose.direction.magnitude, Is.EqualTo(1).Within(.001f));
                Assert.That(pose.guard.x, Is.InRange(0, frame.rect.width)); Assert.That(pose.guard.y, Is.InRange(0, frame.rect.height));
                var mesh = SaingeomSkinCatalog.Body(frame); Assert.That(mesh.vertexCount, Is.GreaterThan(0)); Object.DestroyImmediate(mesh);
            }
        }
    }
}
