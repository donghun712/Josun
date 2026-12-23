using System;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Stage;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    // Only 29 land WaveData.healthMultiplier arrays change. No scene regeneration,
    // enemy identity/stat edits, weapon buffs, boss edits or naval changes.
    public static class StandardCampaignBalanceBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private const string Baseline = "Reports/Standard_Balance_Before_20261019.json";
        [Serializable] private sealed class Snapshot { public string date = "2026-10-19"; public StageRow[] stages; public string interpretation; }
        [Serializable] private sealed class StageRow
        {
            public string id; public bool naval; public float[] healthMultipliers, infantryHealth;
            public float openingSwordDamage, openingArrowDamage, firstBossHealth, secondBossHealth, finalBossHealth;
            public float ordinaryXpUpperEstimate; public int expectedLevelAtFullCollection;
            public SegmentRow[] segments;
        }
        [Serializable] private sealed class SegmentRow
        {
            public int minute, populationCap; public float interval, pressureIndex, expectedSpawnOpportunities, averageEnemyHealth, expectedXp;
        }
        [MenuItem("Joseon/Apply Standard Campaign One-Hit Baseline")]
        public static void ApplyFromCommandLine()
        {
            Directory.CreateDirectory("Reports");
            if (!File.Exists(Baseline)) File.WriteAllText(Baseline, JsonUtility.ToJson(Capture(), true));
            var count = 0;
            foreach (var stage in Stages())
            {
                if (stage.IsNavalStage) continue;
                var index = Enumerable.Range(2, 30).Single(i => TemporaryStageCatalog.Id(i) == stage.RawId);
                var segments = stage.Wave.Segments;
                if (segments.Length != StandardCampaignBalance.Minutes) throw new InvalidOperationException("Unexpected wave layout: " + stage.RawId);
                var so = new SerializedObject(stage.Wave); var rows = so.FindProperty("segments");
                for (var minute = 0; minute < rows.arraySize; minute++)
                    rows.GetArrayElementAtIndex(minute).FindPropertyRelative("healthMultiplier").floatValue =
                        StandardCampaignBalance.HealthMultiplier(TemporaryStageCatalog.Chapter(index), TemporaryStageCatalog.StageNumber(index), minute);
                so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(stage.Wave); count++;
            }
            if (count != 29) throw new InvalidOperationException("Expected 29 land campaign waves, got " + count);
            AssetDatabase.SaveAssets(); ExportCurrent();
            Debug.Log("Standard campaign baseline: 29 land health curves changed; original weapons, XP, spawn cadence/caps, damage/speed, bosses, tutorial, sandbox and naval content preserved.");
        }
        public static void ExportCurrent() => File.WriteAllText("Reports/Standard_Balance_After_20261019.json", JsonUtility.ToJson(Capture(), true));
        private static PrototypeStageData[] Stages() => AssetDatabase.FindAssets("t:PrototypeStageData", new[] { Root })
            .Select(g => AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(s => s.RawId.StartsWith("stage.chapter", StringComparison.Ordinal)).OrderBy(s => s.RawId).ToArray();
        private static Snapshot Capture()
        {
            var sword = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_Sword.asset");
            var bow = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + "Weapon_Bow.asset");
            var power = AssetDatabase.LoadAssetAtPath<PassiveData>(Root + "Passive_AttackPower.asset");
            // Minimal profiles still receive their starter weapon collection entries.
            // Archer unlock grants no additional attack collection stat; sword's +1% is retained.
            var profile = new ProfileSaveData(); profile.Normalize();
            var collection = TemporaryCollectibleCatalog.GetAttackMultiplier(profile);
            return new Snapshot {
                interpretation = "Authored-data estimates, not real playthroughs. Full XP upper estimate assumes every spawn opportunity succeeds and every enemy is killed/collected, excludes initial enemies, bosses, passives/account XP and chests. Spawn caps, target geometry, death and collection losses reduce actual results. Weapon damage includes starter character/passive and default sword collection; no account purchases or extra collections. Naval shown unchanged, not calibrated by land policy.",
                stages = Stages().Select(stage => {
                    var rows = stage.Wave.Segments.Select((s, i) => {
                        var duration = (i + 1 < stage.Wave.Segments.Length ? stage.Wave.Segments[i + 1].StartSeconds : stage.Wave.DurationSeconds) - s.StartSeconds;
                        var sum = s.EnemyWeights.Where(e => e.Weight > 0 && e.Enemy != null).Sum(e => e.Weight);
                        var opportunities = duration / s.SpawnInterval;
                        var avgHealth = s.EnemyWeights.Where(e => e.Weight > 0 && e.Enemy != null).Sum(e => e.Weight / sum * e.Enemy.MaxHealth * s.HealthMultiplier);
                        var xp = s.EnemyWeights.Where(e => e.Weight > 0 && e.Enemy != null).Sum(e => e.Weight / sum * Mathf.Max(1, Mathf.RoundToInt(e.Enemy.ExperienceValue * s.ExperienceMultiplier)));
                        return new SegmentRow { minute = i, interval = s.SpawnInterval, populationCap = s.MaximumAliveEnemies,
                            pressureIndex = WaveBalanceAnalyzer.CalculatePressureIndex(s), expectedSpawnOpportunities = opportunities, averageEnemyHealth = avgHealth, expectedXp = opportunities * xp };
                    }).ToArray();
                    var totalXp = rows.Sum(r => r.expectedXp); var curve = stage.ExperienceCurve.CreateRuntimeCurve(); var level = 1; var remaining = totalXp;
                    while (level < 200 && remaining >= curve.GetRequiredExperience(level)) remaining -= curve.GetRequiredExperience(level++);
                    return new StageRow { id = stage.RawId, naval = stage.IsNavalStage, segments = rows,
                        healthMultipliers = stage.Wave.Segments.Select(s => s.HealthMultiplier).ToArray(),
                        infantryHealth = stage.Wave.Segments.Select(s => stage.Infantry.MaxHealth * s.HealthMultiplier).ToArray(),
                        openingSwordDamage = sword.Damage * TemporaryCharacterCatalog.Get(0).AttackMultiplier * (1 + power.EffectValue) * collection,
                        openingArrowDamage = bow.Damage * TemporaryCharacterCatalog.Get(2).AttackMultiplier * collection,
                        firstBossHealth = stage.Wave.MiniBossEvent.Enemy.MaxHealth,
                        secondBossHealth = stage.Wave.SecondMiniBossEvent.Enemy.MaxHealth, finalBossHealth = stage.Wave.MainBossEvent.Enemy.MaxHealth,
                        ordinaryXpUpperEstimate = totalXp, expectedLevelAtFullCollection = level };
                }).ToArray()
            };
        }
        public static void BuildFromCommandLine()
        { ExportCurrent(); MotionSoundPolishBuilder.ExportSnapshot(); PrototypeWindowsBuild.BuildFromCommandLine(); }
    }
}
