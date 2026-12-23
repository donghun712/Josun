using System.Linq;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Core.Tests
{
    public sealed class NavalSupplementalTests
    {
        private GameObject player;
        private static PrototypeStageData Stage => AssetDatabase.LoadAssetAtPath<PrototypeStageData>("Assets/_Project/Data/Prototype/Stage_Chapter04_05.asset");
        private NavalWeapon Create(int direction = 1)
        {
            player = new GameObject("Naval pure component fixture"); player.AddComponent<SpriteRenderer>();
            player.AddComponent<Health>().Initialize(CombatTeam.Player, 250);
            var ship = player.AddComponent<NavalShipVisual>(); ship.Configure(); ship.SetTurtle(); ship.RenderPose(direction, 0, false);
            var arsenal = player.AddComponent<PlayerArsenal>(); arsenal.Initialize(Stage.StartingWeapon, Stage.WeaponPool, Stage.EvolutionPool);
            foreach (var weapon in Stage.WeaponPool) if (!arsenal.HasWeapon(weapon.Id)) arsenal.AcquireOrUpgrade(weapon.Id, true);
            arsenal.RegisterDefinition(Stage.ShipInnateWeapon); arsenal.AcquireOrUpgrade(Stage.ShipInnateWeapon.Id, true);
            return player.GetComponents<NavalWeapon>().Single(w => w.TelemetryId == "weapon.naval.flame");
        }
        [TearDown] public void TearDown() { if (player != null) Object.DestroyImmediate(player); }
        [Test] public void RealControllerPlayerFactoryUsesOnlyTheNavalPreset()
        {
            var root = new GameObject("Naval factory unit fixture");
            try
            {
                var controller = root.AddComponent<CombatPrototypeController>();
                var world = root.AddComponent<StageWorld>(); world.Initialize(Stage.Environment);
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(CombatPrototypeController).GetField("stageData", flags).SetValue(controller, Stage);
                typeof(CombatPrototypeController).GetField("savedProfile", flags).SetValue(controller, new ProfileSaveData());
                typeof(CombatPrototypeController).GetField("stageWorld", flags).SetValue(controller, world);
                var setup = (System.Collections.IEnumerator)typeof(CombatPrototypeController)
                    .GetMethod("CreatePlayer", flags).Invoke(controller, null);
                while (setup.MoveNext()) Assert.That(controller.PlayerProgression, Is.Null);
                player = controller.PlayerHealth.gameObject;
                Assert.That(controller.PlayerProgression.gameObject, Is.SameAs(player));
                Assert.That(player.GetComponent<NavalShipVisual>(), Is.Not.Null);
                Assert.That(player.GetComponent<PlayerSpriteFacingVisual>(), Is.Null); Assert.That(player.GetComponent<PlayerAttackVisual>(), Is.Null);
                Assert.That(player.GetComponent<PlayerArsenal>().ActiveWeaponCount, Is.EqualTo(3));
                var p = player.GetComponent<Joseon.Gameplay.Progression.PlayerProgression>();
                Assert.That(p.IsNaval, Is.True); Assert.That(p.Loadout.Passives, Is.Empty); Assert.That(p.IsMounted, Is.False);
                Assert.That(player.GetComponent<Health>().MaxHealth, Is.EqualTo(250));
                Assert.That(player.GetComponent<PlayerMotor>().MoveSpeed, Is.EqualTo(4.6f).Within(.0001f));
                Assert.That(player.GetComponent<CircleCollider2D>().radius, Is.EqualTo(.75f)); Assert.That(player.transform.localScale, Is.EqualTo(Vector3.one));
            }
            finally { Object.DestroyImmediate(root); }
        }
        [TestCase(1)] [TestCase(3)] [TestCase(5)]
        public void FlameBudgetStaysTwentyFivePercentAtAllRanks(int level)
        {
            var fire = Create(); var arsenal = player.GetComponent<PlayerArsenal>();
            foreach (var w in player.GetComponents<NavalWeapon>()) if (w != fire) w.SetLevel(level);
            arsenal.MultiplyAllDamage(1.3f); arsenal.MultiplyAllCooldown(1f / 1.3f);
            var dps = player.GetComponents<NavalWeapon>().Where(w => w != fire).Sum(w => w.Damage *
                (w.TelemetryId == "weapon.naval.archers" ? w.ArrowCount * w.BatteryCount : w.TelemetryId == "weapon.naval.cannon" ? w.BatteryCount : 1) / w.Cooldown);
            Assert.That(fire.Damage * 4 / fire.Cooldown / dps, Is.EqualTo(.25f).Within(.001f));
        }
        [Test] public void RepeatedChunksKeepContinuousWaterShader()
        {
            player = new GameObject("Naval map fixture"); var p = player.AddComponent<PrototypeArenaPresentation>(); p.Build(Stage.Environment);
            var ground = p.EnvironmentRoot.GetComponentsInChildren<SpriteRenderer>().Where(r => r.name == "Generated Ground Material").ToArray();
            Assert.That(ground.Length, Is.EqualTo(9)); Assert.That(ground.All(r => r.sharedMaterial.shader.name == "Joseon/NavalOcean"), Is.True);
            p.UpdateVisibleChunks(new Vector2(1000, -1000)); Assert.That(p.ChunkCount, Is.EqualTo(9));
        }
        [TestCase(true)] [TestCase(false)]
        public void TestLauncherIsOptInAndDevelopmentOnly(bool development)
        {
            Assert.That(PrototypeLaunchOptions.AllowsNavalTest(new[] { "game.exe", "--naval-test" }, development), Is.EqualTo(development));
            Assert.That(PrototypeLaunchOptions.AllowsNavalTest(new[] { "game.exe" }, development), Is.False);
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void FlameOnlyHitsAheadOfMouthInEveryDirection(int direction)
        {
            var fire = Create(direction); var ship = player.GetComponent<NavalShipVisual>();
            var front = new GameObject("Forward fixture"); var back = new GameObject("Rear fixture");
            try
            {
                front.transform.position = ship.Mouth + ship.BowDirection * 1.4f; back.transform.position = ship.Mouth - ship.BowDirection * 1.4f;
                foreach (var target in new[] { front, back }) { target.AddComponent<CircleCollider2D>().radius = .2f; target.AddComponent<Health>().Initialize(CombatTeam.Enemy, 1000); }
                Physics2D.SyncTransforms(); fire.Advance(.01f);
                Assert.That(front.GetComponent<Health>().CurrentHealth, Is.LessThan(1000)); Assert.That(back.GetComponent<Health>().CurrentHealth, Is.EqualTo(1000));
            }
            finally { Object.DestroyImmediate(front); Object.DestroyImmediate(back); }
        }
        [Test] public void IslandsBlockActualFlameDamage()
        {
            var fire = Create(); var world = new GameObject("Obstacle fixture"); world.AddComponent<StageWorld>().Initialize(Stage.Environment);
            var target = new GameObject("Target behind island");
            try
            {
                var island = StageWorld.Current.Traversal.Obstacles.First(o => o.Kind == StageObstacleKind.NavalIsland).Footprint;
                player.transform.position = island.center + Vector2.left * (island.width * .5f + 2);
                target.transform.position = island.center + Vector2.right * (island.width * .5f + 1);
                target.AddComponent<CircleCollider2D>().radius = .2f; var hp = target.AddComponent<Health>(); hp.Initialize(CombatTeam.Enemy, 1000);
                fire.MultiplyRange(4); Physics2D.SyncTransforms(); fire.Advance(.01f);
                Assert.That(hp.CurrentHealth, Is.EqualTo(1000)); Assert.That(fire.IsFlaming, Is.True, "Breath remains visible even when an island blocks damage.");
            }
            finally { Object.DestroyImmediate(target); Object.DestroyImmediate(world); }
        }
    }
}
