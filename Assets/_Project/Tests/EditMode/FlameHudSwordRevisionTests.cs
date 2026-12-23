using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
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
    public sealed class FlameHudSwordRevisionTests
    {
        private GameObject owner, target;
        private static PrototypeStageData Stage => BalanceTestSession.StageFor(true);
        [TearDown] public void Cleanup()
        {
            if (owner != null)
            {
                // Detached projectile roots need explicit edit-mode cleanup.
                foreach (var weapon in owner.GetComponents<NavalWeapon>())
                {
                    typeof(NavalWeapon).GetMethod("OnDisable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(weapon, null);
                    typeof(NavalWeapon).GetMethod("OnDestroy", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(weapon, null);
                }
                Object.DestroyImmediate(owner);
            }
            if (target != null) Object.DestroyImmediate(target);
            Time.timeScale = 1f;
        }

        private NavalWeapon Flame(bool turtle = true, int direction = 1)
        {
            owner = new GameObject("Periodic flame fixture"); owner.AddComponent<SpriteRenderer>();
            owner.AddComponent<Health>().Initialize(CombatTeam.Player, 250);
            var ship = owner.AddComponent<NavalShipVisual>(); ship.Configure(); if (turtle) ship.SetTurtle(); ship.RenderPose(direction, 0, false);
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(Stage.StartingWeapon, Stage.WeaponPool, Stage.EvolutionPool);
            foreach (var data in Stage.WeaponPool) if (!arsenal.HasWeapon(data.Id)) arsenal.AcquireOrUpgrade(data.Id, true);
            arsenal.RegisterDefinition(Stage.ShipInnateWeapon); arsenal.AcquireOrUpgrade(Stage.ShipInnateWeapon.Id, true);
            return owner.GetComponents<NavalWeapon>().Single(w => w.TelemetryId == "weapon.naval.flame");
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void FlameActivatesWithoutNearbyEnemiesAndKeepsItsPeriodicCooldown(int direction)
        {
            var fire = Flame(true, direction);
            fire.Advance(.01f);
            Assert.That(fire.IsFlaming, Is.True);
            Assert.That(fire.FlameTicks, Is.EqualTo(1));
            Assert.That(owner.GetComponentsInChildren<SpriteRenderer>().Count(r => r.name.StartsWith("Mouth flame ") && r.enabled), Is.EqualTo(4));
            fire.Advance(.8f); Assert.That(fire.IsFlaming, Is.False); Assert.That(fire.FlameTicks, Is.EqualTo(4));
            fire.Advance(4.19f); Assert.That(fire.IsFlaming, Is.False);
            fire.Advance(.02f); Assert.That(fire.IsFlaming, Is.True); Assert.That(fire.FlameTicks, Is.EqualTo(1));
        }

        [Test] public void DistantTargetsDoNotReceiveDamageDespiteVisiblePeriodicBreath()
        {
            var fire = Flame(); var ship = owner.GetComponent<NavalShipVisual>();
            target = new GameObject("Out-of-range target"); target.transform.position = ship.Mouth + ship.BowDirection * (fire.Range + 2);
            target.AddComponent<CircleCollider2D>().radius = .1f;
            var hp = target.AddComponent<Health>(); hp.Initialize(CombatTeam.Enemy, 1000);
            Physics2D.SyncTransforms(); fire.Advance(.01f); fire.Advance(.8f);
            Assert.That(hp.CurrentHealth, Is.EqualTo(1000));
            Assert.That(fire.FlameTicks, Is.EqualTo(4));
        }

        [Test] public void PanokseonDoesNotBreatheBeforeEvolution()
        {
            var fire = Flame(false); fire.Advance(10f);
            Assert.That(fire.IsFlaming, Is.False);
            owner.GetComponent<NavalShipVisual>().SetTurtle(); fire.Advance(.01f);
            Assert.That(fire.IsFlaming, Is.True);
        }

        [Test] public void FlameOpacityIsStrongerButStillTranslucentWithFeatheredEdge()
        {
            var fire = Flame(); fire.Advance(.01f);
            var colors = owner.GetComponentInChildren<MeshFilter>().sharedMesh.colors;
            Assert.That(colors[0].a, Is.EqualTo(.47f));
            Assert.That(colors.All(c => c.a >= 0 && c.a <= NavalWeapon.FlameOpacity), Is.True);
            Assert.That(colors.Any(c => c.a == 0), Is.True);
            var combinedMaximum = 1 - (1 - NavalWeapon.FlameConeOpacity) * Mathf.Pow(1 - NavalWeapon.FlameTongueOpacity, 2);
            Assert.That(combinedMaximum, Is.InRange(.5f, NavalWeapon.FlameOpacity));
        }

        [Test] public void NoChoiceArrayIsAValidNonSelectableHudState()
        {
            owner = new GameObject("HUD state fixture"); var progression = owner.AddComponent<PlayerProgression>();
            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(PlayerProgression).GetField("selecting", flags).SetValue(progression, true);
            Assert.That(progression.IsSelecting, Is.True);
            Assert.That(progression.Choices, Is.Null);
            Assert.That(progression.HasSelectableChoices, Is.False);
            progression.Choose(0); Assert.That(progression.Choices, Is.Null);
        }

        [Test] public void HwandoLv5UsesTwentyPercentAdditiveReachButFortyPercentDamageAndSpeed()
        {
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/_Project/Data/Prototype/Weapon_Sword.asset");
            owner = new GameObject("Sword range fixture"); owner.AddComponent<PlayerFacing>();
            var arsenal = owner.AddComponent<PlayerArsenal>(); arsenal.Initialize(data, new WeaponData[0], new WeaponEvolutionData[0]);
            for (var i = 0; i < 4; i++) arsenal.AcquireOrUpgrade(data.Id, false);
            var sword = owner.GetComponent<MeleeArcWeapon>();
            Assert.That(data.LevelUpRangeBonus, Is.EqualTo(.05f));
            Assert.That(sword.Range, Is.EqualTo(1.62f).Within(.0001f));
            Assert.That(sword.ArcDegrees, Is.EqualTo(60));
            Assert.That(sword.Damage, Is.EqualTo(data.Damage * 1.4f).Within(.0001f));
            Assert.That(sword.Cooldown, Is.EqualTo(data.Cooldown / 1.4f).Within(.0001f));
            var special = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/_Project/Data/Prototype/Weapon_SwordEvolved.asset");
            Assert.That(special.Range * SaingeomSpecialStrike.ReachMultiplier, Is.GreaterThan(sword.Range));
            Assert.That(SaingeomSpecialStrike.WaveArcDegrees, Is.GreaterThan(sword.ArcDegrees));
        }

        [TestCase("ko")] [TestCase("en")]
        public void DescriptionsAgreeWithActualRangeAndPeriodicFlame(string locale)
        {
            var table = AssetDatabase.LoadAssetAtPath<StringTable>("Assets/_Project/Localization/Prototype UI_" + locale + ".asset");
            Assert.That(table.GetEntry("weapon.sword.description").Value, Does.Contain("+5%"));
            Assert.That(table.GetEntry("naval.refitting").Value, Is.Not.Empty);
            Assert.That(table.GetEntry("weapon.naval.flame.description").Value, Does.Contain(locale == "ko" ? "적 유무" : "with or without enemies"));
        }
    }
}
