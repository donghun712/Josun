using System;
using System.Collections.Generic;
using System.IO;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Progression;
using Joseon.Gameplay.Persistence;
using Joseon.Core.Flow;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    [Serializable]
    public sealed class PrototypeWeaponMetricsData
    {
        public string sourceId;
        public float totalDamage;
        public int hitCount;
        public int killCount;
    }

    [Serializable]
    public sealed class PrototypeDamageTakenMetricsData
    {
        public string sourceId;
        public float totalDamage;
        public int hitCount;
    }

    [Serializable]
    public sealed class PrototypeUpgradeMetricsData
    {
        public string contentId;
        public int resultingLevel;
        public bool evolution;
        public float stageSeconds;
    }

    [Serializable]
    public sealed class PrototypeRunMetricsData
    {
        public string stageId;
        public int selectedStageIndex;
        public string outcome;
        public float elapsedSeconds;
        public int kills;
        public int level;
        public int sampledFrames;
        public int excludedNonPlayingFrames;
        public int peakCrowdSamples;
        public int navigationRebuilds;
        public long crowdQueries;
        public long crowdNeighbourChecks;
        public float averageFps;
        public float p95FrameMilliseconds;
        public float longestFrameMilliseconds;
        public long mainThreadGcAllocatedBytes;
        public long peakMainThreadGcBytesPerFrame;
        public int peakEnemies;
        public int peakExperienceGems;
        public int peakEnemyProjectiles;
        public int peakFieldPickups;
        public int fieldCurrency;
        public int collectibleRewards;
        public int duplicateCollectibles;
        public int duplicateCurrency;
        public float luckMultiplier;
        public string startingWeaponId;
        public PrototypeWeaponMetricsData[] weaponMetrics;
        public PrototypeDamageTakenMetricsData[] damageTakenMetrics;
        public PrototypeUpgradeMetricsData[] upgradeTimeline;
    }

    [RequireComponent(typeof(CombatPrototypeController))]
    public sealed class PrototypeRunTelemetry : MonoBehaviour
    {
        private sealed class DamageAccumulator
        {
            public float Damage;
            public int Hits;
            public int Kills;
        }

        // Accepted samples are below one second. Quarter-millisecond bins bound the
        // live recorder to 16 KB regardless of frame rate or time spent fighting a boss.
        private readonly int[] frameBins = new int[4001];
        private readonly Dictionary<string, DamageAccumulator> weaponMetrics = new Dictionary<string, DamageAccumulator>();
        private readonly Dictionary<string, DamageAccumulator> damageTakenMetrics = new Dictionary<string, DamageAccumulator>();
        private readonly List<PrototypeUpgradeMetricsData> upgradeTimeline = new List<PrototypeUpgradeMetricsData>(32);
        private CombatPrototypeController controller;
        private PlayerProgression subscribedProgression;
        private int sampledFrames;
        private int excludedNonPlayingFrames;
        private int peakCrowdSamples;
        private float sampledSeconds;
        private float longestFrameSeconds;
        private int peakEnemies;
        private int peakExperienceGems;
        private int peakEnemyProjectiles;
        private int peakFieldPickups;
        private long lastAllocatedBytes;
        private long mainThreadGcAllocatedBytes;
        private long peakMainThreadGcBytesPerFrame;
        private bool reportWritten;

        public string LastReportPath => Path.Combine(Path.GetDirectoryName(ProfileSaveService.DefaultSavePath),
            controller != null && controller.IsBalanceTestStage ? "last-balance-test-metrics.json" : "last-run-metrics.json");
        public int SampledFrames => sampledFrames;
        public PrototypeRunMetricsData LastSnapshot { get; private set; }

        private void Awake()
        {
            controller = GetComponent<CombatPrototypeController>();
            lastAllocatedBytes = GC.GetAllocatedBytesForCurrentThread();
        }

        private void OnEnable() => Health.AnyDamaged += OnAnyDamaged;

        private void OnDisable()
        {
            Health.AnyDamaged -= OnAnyDamaged;
            if (subscribedProgression != null) subscribedProgression.ChoiceApplied -= OnChoiceApplied;
        }

        private void Update()
        {
            if (reportWritten || controller == null) return;
            EnsureProgressionSubscription();
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            var frameAllocated = Math.Max(0L, allocated - lastAllocatedBytes);
            lastAllocatedBytes = allocated;
            // Menus and paused level-up selections must not inflate gameplay FPS
            // or mix their allocations into the live-combat frame budget.
            if (controller.CurrentFlowState != GameFlowState.Playing)
            {
                excludedNonPlayingFrames++;
                if (controller.HasRunResult) WriteReport();
                return;
            }
            var delta = Time.unscaledDeltaTime;
            if (delta > 0f && delta < 1f)
            {
                sampledFrames++;
                sampledSeconds += delta;
                longestFrameSeconds = Mathf.Max(longestFrameSeconds, delta);
                frameBins[Mathf.RoundToInt(delta * 4000f)]++;
            }

            mainThreadGcAllocatedBytes += frameAllocated;
            peakMainThreadGcBytesPerFrame = Math.Max(peakMainThreadGcBytesPerFrame, frameAllocated);

            peakEnemies = Mathf.Max(peakEnemies, controller.EnemyCount);
            peakExperienceGems = Mathf.Max(peakExperienceGems, controller.ActiveGems);
            peakEnemyProjectiles = Mathf.Max(peakEnemyProjectiles, controller.ActiveEnemyProjectiles);
            peakFieldPickups = Mathf.Max(peakFieldPickups, controller.ActiveFieldPickups);
            peakCrowdSamples = Mathf.Max(peakCrowdSamples, controller.World?.Crowd == null ? 0 : controller.World.Crowd.Count);
            if (controller.HasRunResult) WriteReport();
        }

        private void EnsureProgressionSubscription()
        {
            if (subscribedProgression != null || controller.PlayerProgression == null) return;
            subscribedProgression = controller.PlayerProgression;
            subscribedProgression.ChoiceApplied += OnChoiceApplied;
        }

        private void OnAnyDamaged(Health target, DamageRequest request, DamageResult result)
        {
            if (controller == null || !result.Applied) return;
            var sourceId = string.IsNullOrWhiteSpace(request.SourceId) ? "unknown" : request.SourceId;
            if (request.SourceTeam == CombatTeam.Player && target.Team == CombatTeam.Enemy)
                AddDamage(weaponMetrics, sourceId, result.Damage, result.Killed);
            else if (target == controller.PlayerHealth && (request.SourceTeam == CombatTeam.Enemy ||
                request.SourceId == PrototypeColdExposure.DamageSourceId))
                AddDamage(damageTakenMetrics, sourceId, result.Damage, result.Killed);
        }

        private void OnChoiceApplied(UpgradeChoice choice)
        {
            var contentId = choice.IsEvolution ? choice.Evolution.EvolvedWeapon.Id.Value : choice.Definition.Id.Value;
            upgradeTimeline.Add(new PrototypeUpgradeMetricsData
            {
                contentId = contentId,
                resultingLevel = choice.IsEvolution ? 1 : choice.NextLevel,
                evolution = choice.IsEvolution,
                stageSeconds = controller == null ? 0f : controller.StageElapsedSeconds
            });
        }

        public PrototypeRunMetricsData CreateSnapshot()
        {
            var result = controller == null ? null : controller.Result;
            return new PrototypeRunMetricsData
            {
                stageId = controller == null ? string.Empty : controller.StageId,
                selectedStageIndex = controller == null ? 0 : controller.SelectedStageIndex,
                startingWeaponId = controller == null ? string.Empty : controller.StartingWeaponId,
                outcome = result == null ? "InProgress" : result.Outcome.ToString(),
                elapsedSeconds = result == null ? (controller == null ? 0f : controller.StageElapsedSeconds) : result.ElapsedSeconds,
                kills = result == null ? (controller == null ? 0 : controller.Kills) : result.Kills,
                level = result == null ? (controller?.PlayerProgression == null ? 1 : controller.PlayerProgression.Level) : result.Level,
                sampledFrames = sampledFrames,
                excludedNonPlayingFrames = excludedNonPlayingFrames,
                peakCrowdSamples = peakCrowdSamples,
                navigationRebuilds = controller.World?.Navigation == null ? 0 : controller.World.Navigation.RebuildCount,
                crowdQueries = controller.World?.Crowd == null ? 0L : controller.World.Crowd.QueryCount,
                crowdNeighbourChecks = controller.World?.Crowd == null ? 0L : controller.World.Crowd.NeighbourChecks,
                averageFps = CalculateAverageFps(sampledFrames, sampledSeconds),
                p95FrameMilliseconds = RecordedPercentile95(),
                longestFrameMilliseconds = longestFrameSeconds * 1000f,
                mainThreadGcAllocatedBytes = mainThreadGcAllocatedBytes,
                peakMainThreadGcBytesPerFrame = peakMainThreadGcBytesPerFrame,
                peakEnemies = peakEnemies,
                peakExperienceGems = peakExperienceGems,
                peakEnemyProjectiles = peakEnemyProjectiles,
                peakFieldPickups = peakFieldPickups,
                fieldCurrency = controller == null ? 0 : controller.RunFieldCurrency,
                collectibleRewards = controller == null ? 0 : controller.RunCollectibles.Count,
                duplicateCollectibles = CountDuplicateCollectibles(),
                duplicateCurrency = controller == null ? 0 : controller.RunDuplicateCurrency,
                luckMultiplier = controller?.PlayerProgression == null ? 1f : controller.PlayerProgression.LuckMultiplier,
                weaponMetrics = BuildWeaponMetrics(),
                damageTakenMetrics = BuildDamageTakenMetrics(),
                upgradeTimeline = upgradeTimeline.ToArray()
            };
        }

        public void WriteReport()
        {
            if (reportWritten || (controller != null && controller.HasPendingResultSave)) return;
            try
            {
                LastSnapshot = CreateSnapshot();
                File.WriteAllText(LastReportPath, JsonUtility.ToJson(LastSnapshot, true));
                reportWritten = true;
                Debug.Log("Temporary run telemetry saved: " + LastReportPath, this);
            }
            catch (Exception exception)
            {
                reportWritten = true;
                Debug.LogWarning("Temporary run telemetry could not be saved: " + exception.Message, this);
            }
        }

        private int CountDuplicateCollectibles()
        {
            var count = 0;
            if (controller != null)
                foreach (var reward in controller.RunCollectibles) if (!reward.IsNew) count++;
            return count;
        }

        public static float CalculateAverageFps(int frames, float seconds) =>
            frames <= 0 || seconds <= 0f ? 0f : frames / seconds;

        private float RecordedPercentile95()
        {
            if (sampledFrames == 0) return 0f;
            var rank = (int)Math.Ceiling(sampledFrames * .95);
            for (var i = 0; i < frameBins.Length; i++)
            {
                rank -= frameBins[i];
                if (rank <= 0) return i * .25f;
            }
            return 0f;
        }

        public static float CalculatePercentile95(IReadOnlyList<float> samples)
        {
            if (samples == null || samples.Count == 0) return 0f;
            var sorted = new float[samples.Count];
            for (var i = 0; i < samples.Count; i++) sorted[i] = samples[i];
            Array.Sort(sorted);
            var index = Mathf.Clamp(Mathf.CeilToInt(sorted.Length * 0.95f) - 1, 0, sorted.Length - 1);
            return sorted[index];
        }

        private static void AddDamage(Dictionary<string, DamageAccumulator> target, string sourceId, float damage, bool killed)
        {
            if (!target.TryGetValue(sourceId, out var accumulator))
            {
                accumulator = new DamageAccumulator();
                target[sourceId] = accumulator;
            }
            accumulator.Damage += damage;
            accumulator.Hits++;
            if (killed) accumulator.Kills++;
        }

        private PrototypeWeaponMetricsData[] BuildWeaponMetrics()
        {
            var keys = new List<string>(weaponMetrics.Keys);
            keys.Sort(StringComparer.Ordinal);
            var result = new PrototypeWeaponMetricsData[keys.Count];
            for (var i = 0; i < keys.Count; i++)
            {
                var value = weaponMetrics[keys[i]];
                result[i] = new PrototypeWeaponMetricsData
                {
                    sourceId = keys[i], totalDamage = value.Damage, hitCount = value.Hits, killCount = value.Kills
                };
            }
            return result;
        }

        public PrototypeWeaponMetricsData[] ResultWeaponDamage()
        {
            var rows = new List<PrototypeWeaponMetricsData>(BuildWeaponMetrics());
            var loadout = controller.PlayerProgression?.Loadout;
            if (loadout != null)
                foreach (var item in loadout.Weapons)
                    if (!weaponMetrics.ContainsKey(item.Id.Value))
                        rows.Add(new PrototypeWeaponMetricsData { sourceId = item.Id.Value });
            rows.Sort((left, right) => {
                var damageOrder = right.totalDamage.CompareTo(left.totalDamage);
                return damageOrder != 0 ? damageOrder : string.CompareOrdinal(left.sourceId, right.sourceId);
            });
            return rows.ToArray();
        }

        private PrototypeDamageTakenMetricsData[] BuildDamageTakenMetrics()
        {
            var keys = new List<string>(damageTakenMetrics.Keys);
            keys.Sort(StringComparer.Ordinal);
            var result = new PrototypeDamageTakenMetricsData[keys.Count];
            for (var i = 0; i < keys.Count; i++)
            {
                var value = damageTakenMetrics[keys[i]];
                result[i] = new PrototypeDamageTakenMetricsData
                {
                    sourceId = keys[i], totalDamage = value.Damage, hitCount = value.Hits
                };
            }
            return result;
        }
    }
}
