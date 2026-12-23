using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public static class PrototypeQaRules
    {
        public const float MinimumAverageFps = 50f;
        public const float MaximumP95FrameMilliseconds = 25f;
        public const int MaximumPeakEnemies = 120;
        public const long MaximumPeakGcBytesPerFrame = 65536;

        public static bool IsSupportedResolution(Vector2Int resolution)
        {
            if (resolution.x < 1280 || resolution.y < 720) return false;
            var aspect = resolution.x / (float)resolution.y;
            return Mathf.Abs(aspect - 16f / 9f) <= 0.02f;
        }

        public static bool MeetsPerformanceBudget(
            float averageFps,
            float p95FrameMilliseconds,
            int peakEnemies,
            long peakGcBytesPerFrame)
        {
            return averageFps >= MinimumAverageFps &&
                   p95FrameMilliseconds <= MaximumP95FrameMilliseconds &&
                   peakEnemies <= MaximumPeakEnemies &&
                   peakGcBytesPerFrame <= MaximumPeakGcBytesPerFrame;
        }
    }
}
