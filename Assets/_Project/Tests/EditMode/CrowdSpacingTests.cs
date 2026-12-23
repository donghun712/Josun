using System;
using System.Diagnostics;
using Joseon.Gameplay.Stage;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class CrowdSpacingTests
    {
        [Test] public void EmptyAndSelfOnlySnapshots_DoNotSteer()
        {
            var field = new StageCrowdField();
            Assert.That(field.Separation(1, Vector2.zero, 0.38f), Is.EqualTo(Vector2.zero));
            field.Add(1, Vector2.zero, 0.38f);
            Assert.That(field.Separation(1, Vector2.zero, 0.38f), Is.EqualTo(Vector2.zero));
            field.Clear();
            Assert.That(field.Count, Is.Zero); Assert.That(field.BucketCount, Is.Zero);
        }

        [TestCase(0f)] [TestCase(-1000f)] [TestCase(1000f)]
        public void NearbyPair_SeparatesAcrossSignedBucketBoundary(float offset)
        {
            var field = new StageCrowdField();
            var left = new Vector2(offset - 0.1f, 0f); var right = new Vector2(offset + 0.1f, 0f);
            field.Add(1, left, 0.38f); field.Add(2, right, 0.38f);
            var a = field.Separation(1, left, 0.38f); var b = field.Separation(2, right, 0.38f);
            Assert.That(a.x, Is.LessThan(0f)); Assert.That(b.x, Is.GreaterThan(0f));
            Assert.That((a + b).magnitude, Is.LessThan(0.0001f));
        }

        [Test] public void ExactlyCoincidentPair_UsesOppositeStableDirections()
        {
            var field = new StageCrowdField(); field.Add(13, Vector2.zero, 0.38f); field.Add(91, Vector2.zero, 0.38f);
            var a = field.Separation(13, Vector2.zero, 0.38f); var b = field.Separation(91, Vector2.zero, 0.38f);
            Assert.That(a.magnitude, Is.EqualTo(1f).Within(0.0001f));
            Assert.That((a + b).magnitude, Is.LessThan(0.0001f));
            Assert.That(field.Separation(13, Vector2.zero, 0.38f), Is.EqualTo(a));
        }

        [Test] public void DistantActorsAndClearedSamples_DoNotLeakIntoNewSnapshot()
        {
            var field = new StageCrowdField(); field.Add(1, Vector2.zero, 0.38f); field.Add(2, Vector2.one * 100f, 0.75f);
            Assert.That(field.Separation(1, Vector2.zero, 0.38f), Is.EqualTo(Vector2.zero));
            field.Clear(); field.Add(2, new Vector2(0.1f, 0f), 0.38f);
            Assert.That(field.Separation(2, new Vector2(0.1f, 0f), 0.38f), Is.EqualTo(Vector2.zero));
        }

        [Test] public void DenseFiveHundredActorQuery_HasBoundedWorkAndCorrection()
        {
            var field = new StageCrowdField(); for (var i = 0; i < 500; i++) field.Add(i, Vector2.zero, 0.38f);
            var correction = field.Separation(0, Vector2.zero, 0.38f);
            Assert.That(correction.magnitude, Is.LessThanOrEqualTo(1.0001f));
            Assert.That(field.LastQueryChecks, Is.EqualTo(StageCrowdField.MaximumNeighbourChecks));
        }

        [Test] public void StreamingFiveHundredSamples_RetainsCapacityAndAllocatesNothingAfterWarmup()
        {
            var field = new StageCrowdField();
            void Populate(int offset)
            {
                field.Clear();
                for (var i = 0; i < 500; i++) field.Add(i, new Vector2(i % 25 * 0.65f + offset * 48f, i / 25 * 0.65f), 0.38f);
                for (var i = 0; i < 500; i++) field.Separation(i, new Vector2(i % 25 * 0.65f + offset * 48f, i / 25 * 0.65f), 0.38f);
            }
            Populate(0); Populate(1); var capacity = field.Capacity; var buckets = field.BucketCount;
            var stopwatch = Stopwatch.StartNew();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var offset = -100; offset <= 100; offset++) Populate(offset);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            stopwatch.Stop();
            Assert.That(allocated, Is.Zero); Assert.That(field.Capacity, Is.EqualTo(capacity));
            Assert.That(field.BucketCount, Is.EqualTo(buckets)); Assert.That(field.Count, Is.EqualTo(500));
            UnityEngine.Debug.Log($"[CROWD-STRESS] 201 snapshots x 500 samples/queries, {stopwatch.ElapsedMilliseconds}ms, managed allocation={allocated}, capacity={capacity}, buckets={buckets}");
        }

        [TestCase(0f)] [TestCase(0.81f)]
        public void UnsupportedRadius_IsRejected(float radius)
        { Assert.Throws<ArgumentOutOfRangeException>(() => new StageCrowdField().Add(1, Vector2.zero, radius)); }
    }
}
