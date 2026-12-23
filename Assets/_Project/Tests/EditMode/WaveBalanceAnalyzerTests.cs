using Joseon.Gameplay.Data;
using Joseon.Gameplay.Stage;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using System.Linq;

namespace Joseon.Core.Tests
{
    public sealed class WaveBalanceAnalyzerTests
    {
        [TestCase(0f)] [TestCase(-1f)] [TestCase(float.NaN)] [TestCase(float.PositiveInfinity)]
        public void Analyze_InvalidIntervalIsReportedWithoutOverflow(float interval)
        {
            var summary = WaveBalanceAnalyzer.Analyze(60f, new[] { new WaveSegmentData("임시", 0f, interval, 10, 1f, 1f, 1f, 1f) });
            Assert.That(summary.IsValid, Is.False); Assert.That(summary.Warnings.Single(), Does.Contain("invalid numeric"));
        }

        [Test] public void SafeCadence_OnlyChangesValuesOverExistingBudget()
        {
            Assert.That(WaveBalanceAnalyzer.SafeSpawnInterval(0.14f, 110, 2f, 1.34f), Is.EqualTo(0.14f));
            var interval = WaveBalanceAnalyzer.SafeSpawnInterval(0.11666667f, 120, 3.68f, 1.34f);
            Assert.That(interval, Is.GreaterThan(0.14f));
            Assert.That(120 * 3.68f * 1.34f / interval, Is.EqualTo(3960f).Within(0.01f));
        }

        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)]
        public void AllCampaignStages_KeepFullTimerEventsAndPressureWithinBudget(int chapter)
        {
            for (var stage = 1; stage <= 5; stage++)
            {
                var data = AssetDatabase.LoadAssetAtPath<WaveData>($"Assets/_Project/Data/Prototype/Wave_Chapter{chapter:00}_{stage:00}.asset");
                Assert.That(WaveBalanceAnalyzer.Analyze(data.DurationSeconds, data.Segments).IsValid, Is.True, "Invalid campaign " + chapter + "-" + stage);
                var timeline = data.CreateTimeline(); var completions = 0; var transitions = 0; var events = 0;
                var first = new TimedStageEvent(data.MiniBossEvent.TriggerSeconds); var second = new TimedStageEvent(data.SecondMiniBossEvent.TriggerSeconds);
                for (var seconds = 0; seconds < 650; seconds++)
                {
                    var tick = timeline.Advance(1f); transitions += tick.TransitionsCrossed;
                    if (tick.CompletedThisTick) completions++;
                    if (first.TryTrigger(tick.PreviousSeconds, tick.CurrentSeconds)) events++;
                    if (second.TryTrigger(tick.PreviousSeconds, tick.CurrentSeconds)) events++;
                }
                Assert.That(timeline.ElapsedSeconds, Is.EqualTo(600f)); Assert.That(completions, Is.EqualTo(1));
                Assert.That(events, Is.EqualTo(2)); Assert.That(transitions, Is.EqualTo(9));
                Assert.That(data.Segments.Max(segment => segment.MaximumAliveEnemies), Is.LessThanOrEqualTo(120));
            }
        }

        [Test]
        public void Analyze_CalculatesSegmentDurationsAndSpawnOpportunities()
        {
            var segments = new[]
            {
                new WaveSegmentData("임시 1", 0f, 2f, 10, 1f, 1f, 1f, 1f),
                new WaveSegmentData("임시 2", 60f, 1f, 20, 1.2f, 1.1f, 1.2f, 1.2f)
            };

            var summary = WaveBalanceAnalyzer.Analyze(120f, segments);

            Assert.That(summary.Segments[0].Duration, Is.EqualTo(60f));
            Assert.That(summary.Segments[0].SpawnOpportunities, Is.EqualTo(30));
            Assert.That(summary.Segments[1].SpawnOpportunities, Is.EqualTo(60));
            Assert.That(summary.TotalSpawnOpportunities, Is.EqualTo(90));
            Assert.That(summary.IsValid, Is.True);
        }

        [Test]
        public void Analyze_FlagsUnexpectedPressureDrop()
        {
            var segments = new[]
            {
                new WaveSegmentData("임시 1", 0f, 0.5f, 30, 1f, 1.2f, 2f, 1f),
                new WaveSegmentData("임시 2", 60f, 2f, 10, 1f, 1f, 1f, 1f)
            };

            var summary = WaveBalanceAnalyzer.Analyze(120f, segments);

            Assert.That(summary.IsValid, Is.False);
            Assert.That(summary.Warnings[0], Does.Contain("pressure decreases"));
        }

        [Test]
        public void CalculatePressureIndex_IncreasesWithSpawnFrequencyAndDamage()
        {
            var low = new WaveSegmentData("임시 낮음", 0f, 1f, 10, 1f, 1f, 1f, 1f);
            var high = new WaveSegmentData("임시 높음", 0f, 0.5f, 10, 1f, 1f, 2f, 1f);

            Assert.That(WaveBalanceAnalyzer.CalculatePressureIndex(high),
                Is.GreaterThan(WaveBalanceAnalyzer.CalculatePressureIndex(low)));
        }
    }
}
