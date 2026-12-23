using System.Collections.Generic;
using System.Linq;
using Joseon.Core.Flow;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class ColdExposureTests
    {
        private static StageEnvironmentData Data(int index) => AssetDatabase.LoadAssetAtPath<StageEnvironmentData>(
            $"Assets/_Project/Data/Prototype/Environment_{index:00}.asset");
        private static ColdExposureState Snow() => new ColdExposureState(ColdExposureSettings.ForWeather(StageWeatherKind.Snow));
        [Test] public void OnlyRainMarchAndFourNonFinalSnowMapsEnableCold()
        {
            var enabled = new[] { 3, 27, 28, 29, 30 };
            for (var i = 0; i < 32; i++)
            {
                Assert.That(Data(i).HasColdExposure, Is.EqualTo(enabled.Contains(i)), "Stage " + i);
                Assert.That(Data(i).IsConfigured, Is.True);
            }
        }
        [Test] public void NoClimateLeavesStatsAndExposureUnchanged()
        {
            var state = new ColdExposureState(default);
            Assert.That(state.Advance(10000, false, true), Is.Zero);
            Assert.That(state.Exposure, Is.Zero); Assert.That(state.MovementMultiplier, Is.EqualTo(1));
        }
        [Test] public void GraceUsesOnlyActiveTimeAndHandlesPartialCrossing()
        {
            var state = Snow(); state.Advance(29, false, true); state.Advance(120, false, false);
            Assert.That(state.Exposure, Is.Zero); Assert.That(state.ActiveSeconds, Is.EqualTo(29));
            state.Advance(2, false, true); Assert.That(state.Exposure, Is.EqualTo(.6f).Within(.0001));
        }
        [Test] public void InvalidDeltaCannotCorruptColdState()
        {
            var state = Snow();
            foreach (var delta in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
                Assert.That(state.Advance(delta, false, true), Is.Zero);
            Assert.That(state.Exposure, Is.Zero); Assert.That(state.ActiveSeconds, Is.Zero);
        }
        [TestCase(GameFlowState.LoadingRun)] [TestCase(GameFlowState.LevelUpSelection)]
        [TestCase(GameFlowState.ChestReward)] [TestCase(GameFlowState.ReviveSelection)]
        [TestCase(GameFlowState.Paused)] [TestCase(GameFlowState.RunResult)]
        public void NonPlayingStatesFreezeGaugeAndDamageClock(GameFlowState flow)
        {
            var state = Snow(); state.Advance(167, false, true); var previous = state.Exposure;
            Assert.That(state.Advance(100, true, flow == GameFlowState.Playing), Is.Zero);
            Assert.That(state.Exposure, Is.EqualTo(previous)); Assert.That(state.IsWarming, Is.False);
            Assert.That(state.Advance(1, false, true), Is.Zero);
        }
        [Test] public void SnowBuildsFasterThanRainAndExposureIsCapped()
        {
            var snow = Snow(); var rain = new ColdExposureState(ColdExposureSettings.ForWeather(StageWeatherKind.Rain));
            snow.Advance(180, false, true); rain.Advance(180, false, true);
            Assert.That(snow.Exposure, Is.EqualTo(90).Within(.001)); Assert.That(rain.Exposure, Is.EqualTo(60).Within(.001));
            snow.Advance(1000, false, true); Assert.That(snow.Exposure, Is.EqualTo(100));
            Assert.That(snow.MovementMultiplier, Is.EqualTo(.85f).Within(.0001));
        }
        [Test] public void DamageOnlyCountsSecondsPastTheDangerThreshold()
        {
            var state = Snow(); Assert.That(state.Advance(180, false, true), Is.EqualTo(5));
            Assert.That(state.IsDangerous, Is.True);
        }
        [Test] public void FrameSubdivisionKeepsExposureAndDamageTicksEquivalent()
        {
            var large = Snow(); var small = Snow(); var largeTicks = large.Advance(333.5f, false, true); var smallTicks = 0;
            for (var i = 0; i < 667; i++) smallTicks += small.Advance(.5f, false, true);
            Assert.That(small.Exposure, Is.EqualTo(large.Exposure).Within(.001)); Assert.That(smallTicks, Is.EqualTo(largeTicks));
        }
        [Test] public void WarmthStopsDamageImmediatelyAndRecoversGradually()
        {
            var state = Snow(); state.Advance(500, false, true);
            Assert.That(state.Advance(.1f, true, true), Is.Zero); Assert.That(state.Exposure, Is.EqualTo(99.3f).Within(.001));
            Assert.That(state.IsDangerous, Is.False); Assert.That(state.MovementMultiplier, Is.LessThan(1));
            state.Advance(20, true, true); Assert.That(state.Exposure, Is.Zero); Assert.That(state.MovementMultiplier, Is.EqualTo(1));
        }
        [Test] public void WarmingClearsPartialDamageTicks()
        {
            var state = Snow(); state.Advance(167, false, true); state.Advance(.1f, true, true);
            Assert.That(state.Advance(2, false, true), Is.Zero); Assert.That(state.Advance(1, false, true), Is.EqualTo(1));
        }
        [TestCase(3)] [TestCase(27)] [TestCase(28)] [TestCase(29)] [TestCase(30)]
        public void TorchesAreAccessibleRepeatWithTheMapAndHaveAVisibleRadius(int index)
        {
            var data = Data(index); var traversal = new StageTraversalMap(data); var warmth = new StageWarmthMap(data, traversal);
            Assert.That(data.WarmthSources.Length, Is.EqualTo(5)); Assert.That(data.ColdExposure.IsValid, Is.True);
            foreach (var source in data.WarmthSources)
            {
                Assert.That(source.Radius, Is.EqualTo(4)); Assert.That(traversal.IsWalkable(source.Center, .85f), Is.True);
                foreach (var offset in new[] { Vector2.zero, new Vector2(48, -96), new Vector2(-144, 96) })
                {
                    var query = warmth.Query(source.Center + offset);
                    Assert.That(query.IsWarming, Is.True); Assert.That(query.Distance, Is.EqualTo(0).Within(.001));
                }
            }
            var markers = new List<Vector2>(); warmth.CopyNearbySources(new Vector2(24.2f, 0), markers);
            Assert.That(markers.Any(p => p.x > 24), Is.True, "Neighbor chunk markers must cross a seam.");
        }
        [Test] public void WarmthCrossesRepeatSeamsButCannotPassThroughWalls()
        {
            var data = Object.Instantiate(Data(3));
            try
            {
                ConfigureSources(data, new[] { new Vector2(23, 0) }, false);
                Assert.That(new StageWarmthMap(data, new StageTraversalMap(data)).Query(new Vector2(-24.5f, 0)).IsWarming, Is.True);
                ConfigureSources(data, new[] { new Vector2(2, 0) }, true);
                Assert.That(new StageWarmthMap(data, new StageTraversalMap(data)).Query(Vector2.zero).IsWarming, Is.False);
                ConfigureSources(data, new[] { new Vector2(2, 0), new Vector2(-2, 0) }, true);
                Assert.That(new StageWarmthMap(data, new StageTraversalMap(data)).Query(Vector2.zero).IsWarming, Is.True);
            }
            finally { Object.DestroyImmediate(data); }
        }
        private static void ConfigureSources(StageEnvironmentData data, Vector2[] sources, bool wall)
        {
            var so = new SerializedObject(data); var array = so.FindProperty("warmthSources"); array.arraySize = sources.Length;
            for (var i = 0; i < sources.Length; i++)
            {
                array.GetArrayElementAtIndex(i).FindPropertyRelative("center").vector2Value = sources[i];
                array.GetArrayElementAtIndex(i).FindPropertyRelative("radius").floatValue = 4;
            }
            var obstacles = so.FindProperty("obstaclePlacements"); obstacles.arraySize = wall ? 1 : 0;
            if (wall)
            {
                var item = obstacles.GetArrayElementAtIndex(0); item.FindPropertyRelative("center").vector2Value = Vector2.right;
                item.FindPropertyRelative("size").vector2Value = new Vector2(.3f, 8); item.FindPropertyRelative("kind").intValue = (int)StageObstacleKind.Wall;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        [Test] public void ColdModifierDoesNotCompoundOrOverwriteSpeedUpgradesAndReviveResetsIt()
        {
            var actor = new GameObject("Cold player test"); var controller = new GameObject("Cold controller test");
            try
            {
                var health = actor.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 100);
                var motor = actor.AddComponent<PlayerMotor>(); motor.Initialize(5);
                var cold = controller.AddComponent<PrototypeColdExposure>(); cold.Initialize(Data(27), new StageTraversalMap(Data(27)), health, motor);
                actor.transform.position = new Vector2(6, 6); cold.Advance(210, true);
                Assert.That(motor.MoveSpeed, Is.EqualTo(5)); Assert.That(motor.EffectiveMoveSpeed, Is.EqualTo(4.25f).Within(.001));
                motor.MultiplyMoveSpeed(1.2f); Assert.That(motor.MoveSpeed, Is.EqualTo(6));
                Assert.That(motor.EffectiveMoveSpeed, Is.EqualTo(5.1f).Within(.001));
                cold.enabled = false; var exposure = cold.State.Exposure; cold.Advance(10, true);
                Assert.That(cold.State.Exposure, Is.EqualTo(exposure)); Assert.That(motor.EffectiveMoveSpeed, Is.EqualTo(6));
                cold.enabled = true;
                var hp = health.CurrentHealth; cold.ResetForRevive();
                Assert.That(cold.State.Exposure, Is.Zero); Assert.That(cold.State.ActiveSeconds, Is.Zero);
                Assert.That(motor.EffectiveMoveSpeed, Is.EqualTo(6)); Assert.That(health.CurrentHealth, Is.EqualTo(hp));
            }
            finally { Object.DestroyImmediate(controller); Object.DestroyImmediate(actor); }
        }
        [Test] public void TorchWarmingDoesNotHealHealthAndPausedComponentDoesNotTick()
        {
            var actor = new GameObject("Warming test player"); var controller = new GameObject("Warming test controller");
            try
            {
                var health = actor.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 100); health.TakeEnvironmentalDamage(30, "test");
                var cold = controller.AddComponent<PrototypeColdExposure>(); cold.Initialize(Data(27), new StageTraversalMap(Data(27)), health, null);
                actor.transform.position = new Vector2(6, 6); cold.Advance(100, true);
                var exposure = cold.State.Exposure; cold.Advance(100, false); Assert.That(cold.State.Exposure, Is.EqualTo(exposure));
                actor.transform.position = Data(27).WarmthSources[0].Center; cold.Advance(30, true);
                Assert.That(cold.State.Exposure, Is.Zero); Assert.That(health.CurrentHealth, Is.EqualTo(70));
            }
            finally { Object.DestroyImmediate(controller); Object.DestroyImmediate(actor); }
        }
        [Test] public void EnvironmentalDamageKeepsShieldAndCombatInvulnerabilitySeparate()
        {
            var actor = new GameObject("Cold damage test");
            try
            {
                var health = actor.AddComponent<Health>(); health.Initialize(CombatTeam.Player, 100, .5f); health.MultiplyDamageTaken(.8f);
                var shield = actor.AddComponent<RegeneratingShieldWeapon>(); shield.Initialize(12);
                Assert.That(health.TakeEnvironmentalDamage(10, PrototypeColdExposure.DamageSourceId).Damage, Is.EqualTo(8));
                Assert.That(shield.IsReady, Is.True); Assert.That(shield.BlockCount, Is.Zero);
                Assert.That(health.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 10), 1f).Blocked, Is.True);
                health.TakeEnvironmentalDamage(10, PrototypeColdExposure.DamageSourceId);
                Assert.That(shield.BlockCount, Is.EqualTo(1));
                Assert.That(health.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 10), 1.2f).Applied, Is.False);
                Assert.That(health.TakeDamage(new DamageRequest(null, CombatTeam.Enemy, 10), 1.6f).Applied, Is.True);
                var deaths = 0; health.Died += _ => deaths++;
                health.TakeEnvironmentalDamage(999, PrototypeColdExposure.DamageSourceId); health.TakeEnvironmentalDamage(999, PrototypeColdExposure.DamageSourceId);
                Assert.That(deaths, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [TestCase(3)] [TestCase(27)] [TestCase(28)] [TestCase(29)] [TestCase(30)]
        public void TorchRenderingAddsNoCollidersAndReusesAllNineChunks(int index)
        {
            var actor = new GameObject("Torch scenery test");
            try
            {
                var data = Data(index); var presentation = actor.AddComponent<PrototypeArenaPresentation>(); presentation.Build(data);
                Assert.That(presentation.PerChunkWarmthSourceCount, Is.EqualTo(5));
                Assert.That(presentation.EnvironmentRoot.GetComponentsInChildren<WarmingTorchVisual>().Length, Is.EqualTo(45));
                Assert.That(presentation.EnvironmentRoot.GetComponentsInChildren<BoxCollider2D>().Length, Is.EqualTo(StageObstacleLayout.Create(data).Length * 9));
                var count = presentation.SceneryCount; presentation.UpdateVisibleChunks(new Vector2(96, -144));
                Assert.That(presentation.SceneryCount, Is.EqualTo(count));
                Assert.That(presentation.EnvironmentRoot.GetComponentsInChildren<WarmingTorchVisual>().All(t =>
                    t.GetComponentsInChildren<SpriteRenderer>().All(s => s.sprite != null)), Is.True);
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
