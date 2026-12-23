using System.Collections.Generic;
using System.Linq;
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

namespace Joseon.Core.Tests
{
    public sealed class MountedRevisionTests
    {
        private readonly List<GameObject> actors = new List<GameObject>();
        private const string Root = "Assets/_Project/Data/Prototype/";
        private static T Data<T>(string name) where T : Object => AssetDatabase.LoadAssetAtPath<T>(Root + name + ".asset");
        [TearDown] public void Cleanup() { Time.timeScale = 1f; foreach (var actor in actors) if (actor != null) Object.DestroyImmediate(actor); actors.Clear(); }
        private PlayerSpriteFacingVisual Visual(int character)
        {
            var actor = new GameObject("Mounted test"); actors.Add(actor);
            actor.AddComponent<SpriteRenderer>(); var definition = TemporaryCharacterCatalog.Get(character);
            actor.AddComponent<PrototypeVisual>().Initialize(Resources.Load<Sprite>(definition.SpriteResourcePath), Color.white, 1.15f, 10);
            actor.AddComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var visual = actor.AddComponent<PlayerSpriteFacingVisual>(); visual.InitializeForCharacter(definition); return visual;
        }
        private PlayerProgression Progression(PlayerSpriteFacingVisual visual, int character)
        {
            var actor = visual.gameObject; var motor = actor.AddComponent<PlayerMotor>(); motor.Initialize(5);
            var health = actor.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 100);
            var start = Data<WeaponData>(new[] { "Weapon_Sword", "Weapon_Spear", "Weapon_Bow", "Weapon_Matchlock" }[character]);
            var arsenal = actor.AddComponent<PlayerArsenal>(); arsenal.Initialize(start, new WeaponData[0], new WeaponEvolutionData[0]);
            var progression = actor.AddComponent<PlayerProgression>();
            progression.Initialize(motor, arsenal, health, new ExperienceCurve(new[] { 10 }), start, new WeaponData[0],
                new[] { Data<PassiveData>("Passive_MoveSpeed") }, new WeaponEvolutionData[0]); return progression;
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void EveryClassHasFortyEightCompleteDirectionalPosesAndRealGaitGeometry(int character)
        {
            var clip = MountedAnimationCatalog.Get(character);
            Assert.That(clip.Anchors.names.Length, Is.EqualTo(48));
            Assert.That(clip.Anchors.names.Distinct().Count(), Is.EqualTo(48));
            foreach (var direction in new[] { PlayerVisualDirection.Front, PlayerVisualDirection.Side, PlayerVisualDirection.Back })
            {
                Assert.That(clip.Walk[(int)direction].Length, Is.EqualTo(8)); Assert.That(clip.Attack[(int)direction].Length, Is.EqualTo(8));
                Assert.That(clip.Walk[(int)direction].All(s => s != null), Is.True);
                Assert.That(clip.Attack[(int)direction].All(s => s != null), Is.True);
            }
            var visual = Visual(character); var scale = visual.transform.localScale; visual.Mount();
            Assert.That(visual.IsMounted, Is.True); Assert.That(visual.transform.localScale, Is.EqualTo(scale));
            var meshes = visual.MountedVisual.CachedMeshCount;
            for (var i = 0; i < 8; i++)
            {
                visual.AdvanceGait(MountedSoldierVisual.StrideDistance / 8f, .125f); visual.ApplyFacing();
                Assert.That(visual.MountedVisual.WalkFrame, Is.EqualTo((i + 1) % 8));
                Assert.That(visual.MountedVisual.CachedMeshCount, Is.EqualTo(meshes), "No per-frame mesh churn.");
            }
            Assert.That(visual.HealthBarOffset, Is.GreaterThan(1.1f).And.LessThan(1.5f));
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void MaximumMoveSpeedDoesNotMountUntilHorseEvolutionIsChosenAndPreservesStatsSlotsAndCollision(int character)
        {
            var visual = Visual(character); var progression = Progression(visual, character);
            var actor = visual.gameObject; var collider = actor.AddComponent<CircleCollider2D>(); collider.radius = .4f;
            var scale = actor.transform.localScale; var motor = actor.GetComponent<PlayerMotor>();
            var baseSpeed = motor.MoveSpeed;
            for (var level = 1; level <= 5; level++)
            {
                progression.AddExperience(progression.RequiredExperience);
                var choice = System.Array.FindIndex(progression.Choices, c => c.Definition.Id.Value == "passive.move_speed");
                Assert.That(choice, Is.GreaterThanOrEqualTo(0)); progression.Choose(choice);
                Assert.That(progression.IsMounted, Is.False); Assert.That(visual.IsMounted, Is.False);
                Assert.That(motor.MoveSpeed, Is.EqualTo(baseSpeed * (1f + .1f * level)).Within(.001f));
            }
            Assert.That(progression.Loadout.Passives[0].DisplayTitle, Is.EqualTo("이동 속도"));
            Assert.That(progression.Loadout.Passives[0].IconId, Is.EqualTo(PassiveEvolutionCatalog.MovementId));
            progression.AddExperience(progression.RequiredExperience);
            var evolutionChoice = System.Array.FindIndex(progression.Choices,
                c => c.IsEvolution && c.Evolution.Id.Value == PassiveEvolutionCatalog.HorseEvolutionId);
            Assert.That(evolutionChoice, Is.GreaterThanOrEqualTo(0));
            Assert.That(visual.IsMounted, Is.False, "Displaying the evolution alone must not mount.");
            progression.Choose(evolutionChoice);
            Assert.That(progression.IsMounted, Is.True); Assert.That(visual.IsMounted, Is.True);
            Assert.That(motor.MoveSpeed, Is.EqualTo(baseSpeed * 1.5f).Within(.001f), "Evolution must not reapply the passive bonus.");
            var mounted = visual.MountedVisual; visual.Mount();
            Assert.That(visual.MountedVisual, Is.SameAs(mounted)); Assert.That(actor.GetComponents<MountedSoldierVisual>().Length, Is.EqualTo(1));
            Assert.That(progression.Loadout.Weapons.Count, Is.EqualTo(1)); Assert.That(progression.Loadout.Passives.Count, Is.EqualTo(1));
            Assert.That(progression.Loadout.Passives[0].Id.Value, Is.EqualTo("passive.move_speed"));
            Assert.That(progression.Loadout.Passives[0].DisplayTitle, Is.EqualTo("말 (승마)"));
            Assert.That(progression.Loadout.Passives[0].IconId, Is.EqualTo("passive.move_speed.mounted"));
            Assert.That(progression.Loadout.Passives[0].IsEvolved, Is.True);
            Assert.That(progression.Loadout.GetLevel(new Joseon.Core.Content.ContentId(PassiveEvolutionCatalog.MovementId)), Is.EqualTo(5));
            Assert.That(progression.Loadout.GetLevel(new Joseon.Core.Content.ContentId(PassiveEvolutionCatalog.HorseId)), Is.EqualTo(1));
            Assert.That(collider.radius, Is.EqualTo(.4f)); Assert.That(actor.transform.localScale, Is.EqualTo(scale));
            Assert.That(Visual(character).IsMounted, Is.False, "New run must return to the on-foot character.");
        }
        [Test] public void GlobalMovementBonusesDoNotTriggerMountAndExistingEvolutionRequirementStaysValid()
        {
            var visual = Visual(3); var progression = Progression(visual, 3);
            visual.GetComponent<PlayerMotor>().MultiplyMoveSpeed(3);
            Assert.That(progression.IsMounted, Is.False); Assert.That(visual.IsMounted, Is.False);
            var recipe = Data<WeaponEvolutionData>("Evolution_MatchlockMagnetism");
            Assert.That(recipe.RequiredPassive.Id.Value, Is.EqualTo("passive.move_speed")); Assert.That(recipe.RequiredPassiveLevel, Is.EqualTo(3));
            Assert.That(progression.Loadout.CanApply(Data<PassiveData>("Passive_MoveSpeed").ToUpgradeDefinition()), Is.True);
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void HorseKeepsMovingDuringPrimaryAttackAndPauseFreezesBoth(int character)
        {
            var visual = Visual(character); visual.Mount(); var mount = visual.MountedVisual;
            Assert.That(visual.CommitSpriteAttack((WeaponBehaviourType)character, Vector2.right), Is.True);
            var phase = mount.Phase;
            visual.AdvanceGait(MountedSoldierVisual.StrideDistance / 8f, .1f); visual.ApplyFacing();
            Assert.That(mount.IsAttacking, Is.True); Assert.That(mount.Phase, Is.GreaterThan(phase)); Assert.That(mount.HorseFrameName, Is.EqualTo("walkside_1"));
            Assert.That(visual.CommitSpriteAttack(WeaponBehaviourType.ThrownExplosion, Vector2.right), Is.False);
            phase = mount.Phase; var attack = mount.AttackFrame;
            visual.AdvanceGait(5f, 0); visual.AdvanceSpriteAttack(0); visual.ApplyFacing();
            Assert.That(mount.Phase, Is.EqualTo(phase)); Assert.That(mount.AttackFrame, Is.EqualTo(attack));
            visual.AdvanceGait(0, .3f); visual.ApplyFacing(); Assert.That(mount.IsAttacking, Is.False);
            Assert.That(mount.WalkFrame, Is.Zero); Assert.That(mount.Phase, Is.EqualTo(phase), "Blocked/stopped horse has no phase advance.");
            visual.gameObject.GetComponent<PlayerFacing>().SetFromMovement(Vector2.left); visual.ApplyFacing(); Assert.That(mount.FacingLeft, Is.True);
            visual.gameObject.GetComponent<PlayerFacing>().SetFromMovement(Vector2.up); visual.ApplyFacing(); Assert.That(mount.Direction, Is.EqualTo(PlayerVisualDirection.Back));
        }
        [Test] public void MountedSwordStillChangesToHeldSaingeomWithoutTouchingOtherClasses()
        {
            var visual = Visual(0); visual.SetSwordSkin(true); visual.Mount();
            Assert.That(visual.MountedVisual.HasHeldSaingeom, Is.False, "Travel sword stays sheathed; stirrups are not blades.");
            foreach (var frames in MountedAnimationCatalog.Get(0).Walk)
                foreach (var frame in frames) Assert.That(SaingeomSkinCatalog.Get(frame).bladeLength, Is.Zero);
            visual.CommitSpriteAttack(WeaponBehaviourType.SwordArc, Vector2.right); visual.ApplyFacing();
            Assert.That(visual.MountedVisual.HasHeldSaingeom, Is.True);
            Assert.That(visual.UsesSaingeom, Is.True);
            var archer = Visual(2); archer.Mount(); archer.SetSwordSkin(true);
            Assert.That(archer.UsesSaingeom, Is.False); Assert.That(archer.MountedVisual.HasHeldSaingeom, Is.False);
        }
        [Test] public void MountedAttackUsesActualWeaponDirectionUntilReturnWithoutStoppingGait()
        {
            var visual = Visual(2); visual.Mount();
            visual.CommitSpriteAttack(WeaponBehaviourType.BowProjectile, Vector2.up); visual.ApplyFacing();
            Assert.That(visual.MountedVisual.Direction, Is.EqualTo(PlayerVisualDirection.Back));
            visual.GetComponent<PlayerFacing>().SetFromMovement(Vector2.left);
            visual.AdvanceGait(.45f, .1f); visual.ApplyFacing();
            Assert.That(visual.MountedVisual.Direction, Is.EqualTo(PlayerVisualDirection.Back));
            Assert.That(visual.MountedVisual.HorseFrameName, Is.EqualTo("walkback_1"));
            visual.AdvanceGait(.45f, .25f); visual.ApplyFacing();
            Assert.That(visual.MountedVisual.IsAttacking, Is.False);
            Assert.That(visual.MountedVisual.FacingLeft, Is.True);
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void HoofInbetweensMoveGeometryBetweenKeysWithoutGhostsOrChangingTorso(int character)
        {
            var visual = Visual(character); visual.Mount();
            var filter = visual.transform.Find("Mounted rider").GetComponent<MeshFilter>();
            var mesh = filter.sharedMesh; var before = mesh.vertices;
            visual.AdvanceGait(MountedSoldierVisual.StrideDistance / 16f, .1f); visual.ApplyFacing();
            Assert.That(visual.MountedVisual.WalkFrame, Is.Zero, "Half-step must be a real in-between, not a duplicated next pose.");
            Assert.That(filter.sharedMesh, Is.SameAs(mesh)); var after = mesh.vertices;
            Assert.That(after.Length, Is.EqualTo(before.Length));
            Assert.That(before.Where((point, i) => Vector3.Distance(point, after[i]) > .00001f).Count(), Is.GreaterThan(0));
            for (var i = 0; i < before.Length; i++) if (before[i].y * visual.transform.lossyScale.y > .5f)
                Assert.That(after[i], Is.EqualTo(before[i]), "Do not warp the rider/upper horse (world-space height).");
            var clip = MountedAnimationCatalog.Get(character);
            Assert.That(clip.Anchors.leftHooves.Length, Is.EqualTo(48)); Assert.That(clip.Anchors.rightHooves.Length, Is.EqualTo(48));
        }
        [Test] public void MountedIconAndNamesUseGeneratedArtAndKeepLowerLevelMovementNames()
        {
            Assert.That(ContentDisplayNames.Title("passive.move_speed", 4, "이동 속도"), Is.EqualTo("이동 속도"));
            Assert.That(ContentDisplayNames.Title("passive.move_speed", 5, "이동 속도"), Is.EqualTo("이동 속도"));
            Assert.That(ContentDisplayNames.Icon("passive.move_speed", 5), Is.EqualTo("passive.move_speed"));
            Assert.That(ContentDisplayNames.Title(PassiveEvolutionCatalog.HorseId, 1, "말"), Is.EqualTo("말 (승마)"));
            Assert.That(PrototypeItemIcons.Get("passive.move_speed.mounted"), Is.SameAs(Resources.Load<Texture2D>(HistoricalItemIconCatalog.ResourceRoot + "Horse")));
            Assert.That(PrototypeItemIcons.Get("passive.move_speed"), Is.SameAs(Resources.Load<Texture2D>(HistoricalItemIconCatalog.ResourceRoot + "Jipsin")));
        }
    }
}
