using System;
using Joseon.Gameplay.Stage;
using UnityEngine;

namespace Joseon.Gameplay.Data
{
    [Serializable]
    public struct EnemySpawnWeight
    {
        [SerializeField] private EnemyData enemy;
        [SerializeField, Min(0f)] private float weight;
        public EnemySpawnWeight(EnemyData enemy, float weight) { this.enemy = enemy; this.weight = weight; }
        public EnemyData Enemy => enemy;
        public float Weight => weight;
    }

    [Serializable]
    public struct MiniBossEventData
    {
        [SerializeField] private string debugName;
        [SerializeField, Min(0f)] private float triggerSeconds;
        [SerializeField] private EnemyData enemy;
        [SerializeField, Min(1f)] private float spawnDistance;
        [SerializeField] private Vector2 prototypeSize;
        [SerializeField] private Color prototypeColor;

        public string DebugName => debugName;
        public float TriggerSeconds => triggerSeconds;
        public EnemyData Enemy => enemy;
        public float SpawnDistance => spawnDistance;
        public Vector2 PrototypeSize => prototypeSize;
        public Color PrototypeColor => prototypeColor;
        public bool IsConfigured => !string.IsNullOrWhiteSpace(debugName) && enemy != null &&
                                    triggerSeconds >= 0f && spawnDistance >= 1f &&
                                    prototypeSize.x > 0f && prototypeSize.y > 0f;
    }

    [Serializable]
    public struct WaveSegmentData
    {
        [SerializeField] private string debugName;
        [SerializeField, Min(0f)] private float startSeconds;
        [SerializeField, Min(0.05f)] private float spawnInterval;
        [SerializeField, Min(1)] private int maximumAliveEnemies;
        [SerializeField, Min(0.1f)] private float healthMultiplier;
        [SerializeField, Min(0.1f)] private float speedMultiplier;
        [SerializeField, Min(0.1f)] private float damageMultiplier;
        [SerializeField, Min(0.1f)] private float experienceMultiplier;
        [SerializeField] private EnemySpawnWeight[] enemyWeights;

        public WaveSegmentData(
            string name,
            float start,
            float interval,
            int maximumAlive,
            float health,
            float speed,
            float damage,
            float experience,
            EnemySpawnWeight[] composition = null)
        {
            debugName = name;
            startSeconds = start;
            spawnInterval = interval;
            maximumAliveEnemies = maximumAlive;
            healthMultiplier = health;
            speedMultiplier = speed;
            damageMultiplier = damage;
            experienceMultiplier = experience;
            enemyWeights = composition;
        }

        public string DebugName => debugName;
        public float StartSeconds => startSeconds;
        public float SpawnInterval => spawnInterval;
        public int MaximumAliveEnemies => maximumAliveEnemies;
        public float HealthMultiplier => healthMultiplier;
        public float SpeedMultiplier => speedMultiplier;
        public float DamageMultiplier => damageMultiplier;
        public float ExperienceMultiplier => experienceMultiplier;
        public EnemySpawnWeight[] EnemyWeights => enemyWeights;

        // Legacy/tutorial waves have no composition and retain their previous selection rule.
        // Ignore invalid entries and clamp the exclusive upper bound, including a roll of 1.
        public EnemyData SelectEnemy(float normalizedRoll)
        {
            if (enemyWeights == null) return null;
            var total = 0f;
            foreach (var entry in enemyWeights)
                if (entry.Enemy != null && entry.Weight > 0f && !float.IsInfinity(entry.Weight) && !float.IsNaN(entry.Weight)) total += entry.Weight;
            if (total <= 0f || float.IsInfinity(total)) return null;
            var roll = float.IsNaN(normalizedRoll) ? 0f : Mathf.Clamp01(normalizedRoll);
            var threshold = roll * total;
            EnemyData last = null;
            foreach (var entry in enemyWeights)
            {
                if (entry.Enemy == null || entry.Weight <= 0f || float.IsInfinity(entry.Weight) || float.IsNaN(entry.Weight)) continue;
                last = entry.Enemy; threshold -= entry.Weight;
                if (threshold < 0f) return last;
            }
            return last;
        }
    }

    [CreateAssetMenu(menuName = "Joseon/Wave", fileName = "Wave_")]
    public sealed class WaveData : ScriptableObject
    {
        [SerializeField, Min(1f)] private float durationSeconds = 300f;
        [SerializeField, Min(0)] private int initialEnemyCount = 12;
        [SerializeField, Min(1f)] private float minimumSpawnDistance = 9f;
        [SerializeField, Min(1f)] private float maximumSpawnDistance = 12f;
        [SerializeField] private WaveSegmentData[] segments;
        [SerializeField] private MiniBossEventData miniBossEvent;
        [SerializeField] private MiniBossEventData secondMiniBossEvent;
        [SerializeField] private MiniBossEventData mainBossEvent;

        public float DurationSeconds => durationSeconds;
        public int InitialEnemyCount => initialEnemyCount;
        public float MinimumSpawnDistance => minimumSpawnDistance;
        public float MaximumSpawnDistance => maximumSpawnDistance;
        public WaveSegmentData[] Segments => segments;
        public MiniBossEventData MiniBossEvent => miniBossEvent;
        public MiniBossEventData SecondMiniBossEvent => secondMiniBossEvent;
        public MiniBossEventData MainBossEvent => mainBossEvent;
        public bool IsConfigured => durationSeconds > 0f && segments != null && segments.Length > 0 &&
                                    miniBossEvent.IsConfigured && miniBossEvent.TriggerSeconds < durationSeconds &&
                                    mainBossEvent.IsConfigured &&
                                    Mathf.Approximately(mainBossEvent.TriggerSeconds, durationSeconds);

        public WaveTimeline CreateTimeline()
        {
            return new WaveTimeline(durationSeconds, segments);
        }
    }
}
