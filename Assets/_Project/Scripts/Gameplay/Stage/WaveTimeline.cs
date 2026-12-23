using System;
using System.Collections.Generic;
using Joseon.Gameplay.Data;

namespace Joseon.Gameplay.Stage
{
    public readonly struct WaveTickResult
    {
        public WaveTickResult(
            float previousSeconds,
            float currentSeconds,
            int previousWaveIndex,
            int currentWaveIndex,
            int transitionsCrossed,
            bool completedThisTick)
        {
            PreviousSeconds = previousSeconds;
            CurrentSeconds = currentSeconds;
            PreviousWaveIndex = previousWaveIndex;
            CurrentWaveIndex = currentWaveIndex;
            TransitionsCrossed = transitionsCrossed;
            CompletedThisTick = completedThisTick;
        }

        public float PreviousSeconds { get; }
        public float CurrentSeconds { get; }
        public int PreviousWaveIndex { get; }
        public int CurrentWaveIndex { get; }
        public int TransitionsCrossed { get; }
        public bool WaveChanged => TransitionsCrossed > 0;
        public bool CompletedThisTick { get; }
    }

    public sealed class WaveTimeline
    {
        private readonly float durationSeconds;
        private readonly WaveSegmentData[] segments;
        private bool completionReported;

        public WaveTimeline(float durationSeconds, IReadOnlyList<WaveSegmentData> segments)
        {
            if (durationSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(durationSeconds));
            if (segments == null || segments.Count == 0) throw new ArgumentException("At least one wave segment is required.", nameof(segments));

            this.durationSeconds = durationSeconds;
            this.segments = new WaveSegmentData[segments.Count];
            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[i];
                if (segment.StartSeconds < 0f || segment.StartSeconds >= durationSeconds)
                    throw new ArgumentOutOfRangeException(nameof(segments), "Wave start must be inside the stage duration.");
                if (i == 0 && segment.StartSeconds != 0f)
                    throw new ArgumentException("The first wave must start at zero.", nameof(segments));
                if (i > 0 && segment.StartSeconds <= this.segments[i - 1].StartSeconds)
                    throw new ArgumentException("Wave starts must be strictly increasing.", nameof(segments));
                this.segments[i] = segment;
            }

            CurrentWaveIndex = 0;
        }

        public float ElapsedSeconds { get; private set; }
        public float DurationSeconds => durationSeconds;
        public float RemainingSeconds => Math.Max(0f, durationSeconds - ElapsedSeconds);
        public int CurrentWaveIndex { get; private set; }
        public int WaveCount => segments.Length;
        public bool IsComplete => ElapsedSeconds >= durationSeconds;
        public WaveSegmentData CurrentSegment => segments[CurrentWaveIndex];

        public WaveTickResult Advance(float deltaSeconds)
        {
            if (deltaSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(deltaSeconds));

            var previousSeconds = ElapsedSeconds;
            var previousWaveIndex = CurrentWaveIndex;
            ElapsedSeconds = Math.Min(durationSeconds, ElapsedSeconds + deltaSeconds);

            while (CurrentWaveIndex + 1 < segments.Length &&
                   segments[CurrentWaveIndex + 1].StartSeconds <= ElapsedSeconds)
            {
                CurrentWaveIndex++;
            }

            var completedThisTick = IsComplete && !completionReported;
            if (completedThisTick) completionReported = true;
            return new WaveTickResult(
                previousSeconds,
                ElapsedSeconds,
                previousWaveIndex,
                CurrentWaveIndex,
                CurrentWaveIndex - previousWaveIndex,
                completedThisTick);
        }
    }
}
