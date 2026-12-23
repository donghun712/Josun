using System;
using System.Collections.Generic;
using Joseon.Gameplay.Data;
using UnityEngine;

namespace Joseon.Gameplay.Stage
{
    public readonly struct WaveBalanceSegment
    {
        public WaveBalanceSegment(int index, float duration, int spawnOpportunities, float pressureIndex)
        {
            Index = index;
            Duration = duration;
            SpawnOpportunities = spawnOpportunities;
            PressureIndex = pressureIndex;
        }

        public int Index { get; }
        public float Duration { get; }
        public int SpawnOpportunities { get; }
        public float PressureIndex { get; }
    }

    public sealed class WaveBalanceSummary
    {
        public WaveBalanceSummary(WaveBalanceSegment[] segments, string[] warnings)
        {
            Segments = segments ?? Array.Empty<WaveBalanceSegment>();
            Warnings = warnings ?? Array.Empty<string>();
        }

        public WaveBalanceSegment[] Segments { get; }
        public string[] Warnings { get; }
        public int TotalSpawnOpportunities
        {
            get
            {
                var total = 0;
                for (var i = 0; i < Segments.Length; i++) total += Segments[i].SpawnOpportunities;
                return total;
            }
        }
        public bool IsValid => Warnings.Length == 0;
    }

    public static class WaveBalanceAnalyzer
    {
        public const float MaximumPressureIndex = 4000f;
        public static float SafeSpawnInterval(float interval, int population, float damage, float speed)
        {
            var pressure = population * damage * speed / Mathf.Max(0.05f, interval);
            return pressure <= MaximumPressureIndex ? interval : population * damage * speed / (MaximumPressureIndex * 0.99f);
        }

        public static WaveBalanceSummary Analyze(float durationSeconds, IReadOnlyList<WaveSegmentData> segments)
        {
            if (!FinitePositive(durationSeconds)) throw new ArgumentOutOfRangeException(nameof(durationSeconds));
            if (segments == null || segments.Count == 0) throw new ArgumentException("At least one wave segment is required.", nameof(segments));

            var metrics = new WaveBalanceSegment[segments.Count];
            var warnings = new List<string>();
            var previousPressure = 0f;
            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[i];
                if (!FinitePositive(segment.SpawnInterval) || segment.SpawnInterval < 0.05f ||
                    segment.MaximumAliveEnemies <= 0 || !FinitePositive(segment.HealthMultiplier) ||
                    !FinitePositive(segment.SpeedMultiplier) || !FinitePositive(segment.DamageMultiplier) ||
                    !FinitePositive(segment.ExperienceMultiplier) || float.IsNaN(segment.StartSeconds) ||
                    float.IsInfinity(segment.StartSeconds) || segment.StartSeconds < 0f || segment.StartSeconds >= durationSeconds)
                {
                    warnings.Add($"Temporary wave {i + 1} has invalid numeric values.");
                    continue;
                }
                var end = i + 1 < segments.Count ? segments[i + 1].StartSeconds : durationSeconds;
                var segmentDuration = Mathf.Max(0f, end - segment.StartSeconds);
                var spawnOpportunities = Mathf.Max(0, Mathf.CeilToInt(segmentDuration / segment.SpawnInterval));
                var pressure = CalculatePressureIndex(segment);
                metrics[i] = new WaveBalanceSegment(i, segmentDuration, spawnOpportunities, pressure);

                if (i == 0 && !Mathf.Approximately(segment.StartSeconds, 0f))
                    warnings.Add("The first temporary wave must start at 0 seconds.");
                if (end <= segment.StartSeconds)
                    warnings.Add($"Temporary wave {i + 1} has no playable duration.");
                if (i > 0 && pressure + 0.01f < previousPressure)
                    warnings.Add($"Temporary wave {i + 1} pressure decreases unexpectedly.");
                if (pressure > MaximumPressureIndex)
                    warnings.Add($"Temporary wave {i + 1} pressure exceeds the prototype safety budget.");
                previousPressure = pressure;
            }

            return new WaveBalanceSummary(metrics, warnings.ToArray());
        }

        private static bool FinitePositive(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);

        public static float CalculatePressureIndex(WaveSegmentData segment)
        {
            var frequency = 1f / Mathf.Max(0.05f, segment.SpawnInterval);
            return segment.MaximumAliveEnemies * segment.DamageMultiplier * segment.SpeedMultiplier * frequency;
        }
    }
}
