using System;
using Joseon.Gameplay.Data;
using UnityEngine;

namespace Joseon.Gameplay.Stage
{
    [Serializable]
    public struct ColdExposureSettings
    {
        [SerializeField] private float accumulationPerSecond, warmingPerSecond, graceSeconds;
        [SerializeField] private float slowThreshold, dangerThreshold, maximumSlowdown;
        [SerializeField] private float damageIntervalSeconds, damageHealthFraction;
        public float AccumulationPerSecond => accumulationPerSecond;
        public float WarmingPerSecond => warmingPerSecond;
        public float GraceSeconds => graceSeconds;
        public float SlowThreshold => slowThreshold;
        public float DangerThreshold => dangerThreshold;
        public float MaximumSlowdown => maximumSlowdown;
        public float DamageIntervalSeconds => damageIntervalSeconds;
        public float DamageHealthFraction => damageHealthFraction;
        public bool IsValid => accumulationPerSecond > 0f && warmingPerSecond > accumulationPerSecond &&
            graceSeconds >= 0f && slowThreshold > 0f && dangerThreshold > slowThreshold && dangerThreshold <= 100f &&
            maximumSlowdown >= 0f && maximumSlowdown <= .5f && damageIntervalSeconds > 0f &&
            damageHealthFraction > 0f && damageHealthFraction <= .1f;
        public static ColdExposureSettings ForWeather(StageWeatherKind weather) => weather == StageWeatherKind.None
            ? default : new ColdExposureSettings {
                accumulationPerSecond = weather == StageWeatherKind.Snow ? .6f : .4f,
                warmingPerSecond = 7f, graceSeconds = 30f, slowThreshold = 50f,
                dangerThreshold = 80f, maximumSlowdown = .15f,
                damageIntervalSeconds = 3f, damageHealthFraction = .01f };
    }

    // Run-only state. Never writes character stats, account data or the environment asset.
    public sealed class ColdExposureState
    {
        public ColdExposureSettings Settings { get; }
        public bool Enabled => Settings.IsValid;
        public float Exposure { get; private set; }
        public float ActiveSeconds { get; private set; }
        public bool IsWarming { get; private set; }
        public bool IsDangerous => Enabled && Exposure >= Settings.DangerThreshold && !IsWarming;
        private float damageSeconds;
        public float MovementMultiplier => !Enabled ? 1f :
            1f - Settings.MaximumSlowdown * Mathf.InverseLerp(Settings.SlowThreshold, 100f, Exposure);
        public ColdExposureState(ColdExposureSettings settings) => Settings = settings;
        public void Reset()
        { Exposure = ActiveSeconds = damageSeconds = 0f; IsWarming = false; }

        // Returns complete environmental damage ticks; crossing the threshold midway
        // through a long frame counts only the time actually spent in danger.
        public int Advance(float seconds, bool warming, bool active)
        {
            if (!Enabled || !active || seconds <= 0f || float.IsNaN(seconds) || float.IsInfinity(seconds)) return 0;
            IsWarming = warming;
            var beforeSeconds = ActiveSeconds; ActiveSeconds += seconds;
            if (warming)
            {
                Exposure = Mathf.Max(0f, Exposure - Settings.WarmingPerSecond * seconds);
                damageSeconds = 0f; // Warmth prevents damage immediately; recovery is not instant.
                return 0;
            }
            var exposedSeconds = Mathf.Max(0f, ActiveSeconds - Settings.GraceSeconds) -
                Mathf.Max(0f, beforeSeconds - Settings.GraceSeconds);
            var untilDanger = Mathf.Max(0f, (Settings.DangerThreshold - Exposure) / Settings.AccumulationPerSecond);
            Exposure = Mathf.Min(100f, Exposure + Settings.AccumulationPerSecond * exposedSeconds);
            if (Exposure < Settings.DangerThreshold) { damageSeconds = 0f; return 0; }
            damageSeconds += Mathf.Max(0f, exposedSeconds - untilDanger);
            var ticks = Mathf.FloorToInt((damageSeconds + .0001f) / Settings.DamageIntervalSeconds);
            damageSeconds = Mathf.Max(0f, damageSeconds - ticks * Settings.DamageIntervalSeconds);
            return ticks;
        }
    }
}
