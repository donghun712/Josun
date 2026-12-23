using Joseon.Gameplay.Data;
using Joseon.Gameplay.Stage;
using NUnit.Framework;

namespace Joseon.Core.Tests
{
    public sealed class WaveTimelineTests
    {
        private static readonly WaveSegmentData[] Segments =
        {
            new WaveSegmentData("Start", 0f, 1f, 10, 1f, 1f, 1f, 1f),
            new WaveSegmentData("Middle", 60f, 0.5f, 20, 1.2f, 1.1f, 1.1f, 1f),
            new WaveSegmentData("Final", 120f, 0.25f, 30, 1.5f, 1.2f, 1.3f, 2f)
        };

        [Test]
        public void Advance_CrossesEverySkippedWaveBoundary()
        {
            var timeline = new WaveTimeline(180f, Segments);

            var tick = timeline.Advance(135f);

            Assert.That(tick.WaveChanged, Is.True);
            Assert.That(tick.TransitionsCrossed, Is.EqualTo(2));
            Assert.That(timeline.CurrentWaveIndex, Is.EqualTo(2));
            Assert.That(timeline.CurrentSegment.DebugName, Is.EqualTo("Final"));
            Assert.That(timeline.RemainingSeconds, Is.EqualTo(45f));
        }

        [Test]
        public void Advance_ReportsCompletionExactlyOnce()
        {
            var timeline = new WaveTimeline(180f, Segments);

            var completion = timeline.Advance(999f);
            var afterCompletion = timeline.Advance(10f);

            Assert.That(completion.CompletedThisTick, Is.True);
            Assert.That(afterCompletion.CompletedThisTick, Is.False);
            Assert.That(timeline.IsComplete, Is.True);
            Assert.That(timeline.ElapsedSeconds, Is.EqualTo(180f));
        }

        [Test]
        public void Advance_WithZeroDeltaDoesNotMoveStageTime()
        {
            var timeline = new WaveTimeline(180f, Segments);
            timeline.Advance(10f);

            var tick = timeline.Advance(0f);

            Assert.That(tick.PreviousSeconds, Is.EqualTo(10f));
            Assert.That(tick.CurrentSeconds, Is.EqualTo(10f));
            Assert.That(tick.WaveChanged, Is.False);
        }

        [Test]
        public void Constructor_RejectsUnsortedWaveStarts()
        {
            var invalid = new[]
            {
                new WaveSegmentData("Start", 0f, 1f, 10, 1f, 1f, 1f, 1f),
                new WaveSegmentData("Late", 90f, 1f, 10, 1f, 1f, 1f, 1f),
                new WaveSegmentData("Backwards", 60f, 1f, 10, 1f, 1f, 1f, 1f)
            };

            Assert.Throws<System.ArgumentException>(() => new WaveTimeline(180f, invalid));
        }

        [Test]
        public void TimedEvent_TriggersWhenFrameCrossesBoundary()
        {
            var timedEvent = new TimedStageEvent(180f);

            Assert.That(timedEvent.TryTrigger(175f, 179.9f), Is.False);
            Assert.That(timedEvent.TryTrigger(179.9f, 183f), Is.True);
            Assert.That(timedEvent.HasTriggered, Is.True);
        }

        [Test]
        public void TimedEvent_TriggersOnlyOnce()
        {
            var timedEvent = new TimedStageEvent(180f);

            Assert.That(timedEvent.TryTrigger(180f, 180f), Is.True);
            Assert.That(timedEvent.TryTrigger(180f, 181f), Is.False);
        }

        [Test]
        public void TenMinuteTimeline_CrossesIntoFinalSegmentAndCompletesAtSixHundredSeconds()
        {
            var segments = new WaveSegmentData[10];
            for (var i = 0; i < segments.Length; i++)
            {
                segments[i] = new WaveSegmentData(
                    "Temporary " + (i + 1), i * 60f, 1f, 10, 1f, 1f, 1f, 1f);
            }

            var timeline = new WaveTimeline(600f, segments);
            var lateTick = timeline.Advance(545f);

            Assert.That(lateTick.TransitionsCrossed, Is.EqualTo(9));
            Assert.That(timeline.CurrentWaveIndex, Is.EqualTo(9));
            Assert.That(timeline.RemainingSeconds, Is.EqualTo(55f));
            Assert.That(timeline.Advance(55f).CompletedThisTick, Is.True);
            Assert.That(timeline.ElapsedSeconds, Is.EqualTo(600f));
        }

        [Test]
        public void TenMinuteTimeline_SimulatesEverySixtiethSecondWithoutMissingEvents()
        {
            var segments = new WaveSegmentData[10];
            for (var i = 0; i < segments.Length; i++)
                segments[i] = new WaveSegmentData("임시 " + (i + 1), i * 60f, 1f, 10 + i, 1f, 1f, 1f, 1f);
            var timeline = new WaveTimeline(600f, segments);
            var miniBoss = new TimedStageEvent(180f);
            var secondMiniBoss = new TimedStageEvent(360f);
            var secondMiniBossTriggerCount = 0;
            var transitions = 0;
            var miniBossTriggered = false;
            var completionCount = 0;

            for (var frame = 0; frame < 36010; frame++)
            {
                var tick = timeline.Advance(1f / 60f);
                transitions += tick.TransitionsCrossed;
                if (miniBoss.TryTrigger(tick.PreviousSeconds, tick.CurrentSeconds)) miniBossTriggered = true;
                if (secondMiniBoss.TryTrigger(tick.PreviousSeconds, tick.CurrentSeconds)) secondMiniBossTriggerCount++;
                if (tick.CompletedThisTick) completionCount++;
            }

            Assert.That(miniBossTriggered, Is.True);
            Assert.That(secondMiniBossTriggerCount, Is.EqualTo(1));
            Assert.That(transitions, Is.EqualTo(9));
            Assert.That(completionCount, Is.EqualTo(1));
            Assert.That(timeline.ElapsedSeconds, Is.EqualTo(600f));
        }
    }
}
