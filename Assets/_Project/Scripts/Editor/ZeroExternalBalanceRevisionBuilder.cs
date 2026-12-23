using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Stage;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class ZeroExternalBalanceRevisionBuilder
    {
        private const string Root = "Assets/_Project/Data/Prototype/";
        private const string Report = "Reports/ZeroExternalBalance_20261023";
        [Serializable] private sealed class Audit
        {
            public string basis = "NO account/collection bonus, NO character trait/starting passive in raw weapon comparisons. XP estimate is a supply ceiling, not a playthrough prediction.";
            public WeaponRow[] weapons; public StageRow[] stages;
            public string saingeomHash, jujakungHash;
        }
        [Serializable] private sealed class WeaponRow { public string id; public float damage, interval, radius, range, duration, tick, singleActivationProxyDps; public int amount; }
        [Serializable] private sealed class StageRow { public string id; public bool naval; public float[] infantryHealth, damage, interval; public int[] cap; public float bossHealth, xpCeiling; public int levelAt75PercentSupply; }
        public static string Hash(string file)
        { using var sha = SHA256.Create(); return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(Root + file + ".asset"))).Replace("-", ""); }
        public static void ApplyFromCommandLine()
        {
            Directory.CreateDirectory(Report);
            AssertProtected();
            if (!File.Exists(Report + "/Before.json")) File.WriteAllText(Report + "/Before.json", JsonUtility.ToJson(Capture(), true));
            // Keep user's starter one-hit rule and rank-specific upgrade mechanics intact.
            Tune("Weapon_BowEvolved", 27, .65f);
            Tune("Weapon_SpearEvolved", 64, .85f);
            Tune("Weapon_MatchlockEvolved", 110, 1.35f);
            Tune("Weapon_explosiveEvolved", 81, 2.1f);
            Tune("Weapon_fireEvolved", 18, 2.7f, .5f);
            Tune("Weapon_coinsEvolved", 22, 3.8f, .3f);
            Tune("Weapon_KingsAura", 10, .9f);
            foreach (var stage in Stages())
            {
                if (stage.IsNavalStage) continue;
                var index = Enumerable.Range(2, 30).Single(i => TemporaryStageCatalog.Id(i) == stage.RawId);
                var chapter = TemporaryStageCatalog.Chapter(index); var number = TemporaryStageCatalog.StageNumber(index);
                var ordinal = StandardCampaignBalance.StageOrdinal(chapter, number);
                var so = new SerializedObject(stage.Wave); var rows = so.FindProperty("segments");
                for (var minute = 0; minute < rows.arraySize; minute++)
                {
                    var row = rows.GetArrayElementAtIndex(minute);
                    row.FindPropertyRelative("healthMultiplier").floatValue = StandardCampaignBalance.HealthMultiplier(chapter, number, minute);
                    row.FindPropertyRelative("damageMultiplier").floatValue = (.9f + minute * .055f) * (1 + ordinal * .02f);
                    row.FindPropertyRelative("speedMultiplier").floatValue = Mathf.Min(1.24f, .92f + minute * .024f + ordinal * .0028f);
                    var cap = Mathf.Min(120, 22 + minute * 8 + Mathf.RoundToInt(ordinal * .8f));
                    var interval = Mathf.Lerp(1.65f, .38f, minute / 9f) / (1 + ordinal * .008f);
                    row.FindPropertyRelative("maximumAliveEnemies").intValue = cap;
                    row.FindPropertyRelative("spawnInterval").floatValue = WaveBalanceAnalyzer.SafeSpawnInterval(interval, cap, row.FindPropertyRelative("damageMultiplier").floatValue, row.FindPropertyRelative("speedMultiplier").floatValue);
                }
                so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(stage.Wave);
            }
            AssetDatabase.SaveAssets(); AssertProtected();
            File.WriteAllText(Report + "/After.json", JsonUtility.ToJson(Capture(), true));
            Debug.Log("Zero-external balance applied: preserved starter one-hit baseline and two special weapons. 29 land waves continuous; naval remains independent.");
        }
        private static void Tune(string name, float damage, float cooldown, float tick = -1)
        {
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>(Root + name + ".asset"); var so = new SerializedObject(data);
            so.FindProperty("damage").floatValue = damage; so.FindProperty("cooldown").floatValue = cooldown;
            if (tick > 0) so.FindProperty("tickInterval").floatValue = tick;
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(data);
        }
        private static void AssertProtected()
        {
            if (Hash("Weapon_SwordEvolved") != "4FCD21A42D674C5DFE5A3F1E02B858FF7C8FE2322B78B3DB3CEEE559BCD5FB98" ||
                Hash("Weapon_Jujakung") != "539E3FD3357F9EB3642B2E08F6B0C20C337F7153A251181F36F6692554769BCB")
                throw new InvalidOperationException("Protected special weapon data differs; do not silently overwrite it.");
        }
        private static PrototypeStageData[] Stages() => AssetDatabase.FindAssets("t:PrototypeStageData", new[] { Root }).Select(g =>
            AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(g))).Where(s => s.RawId.StartsWith("stage.chapter", StringComparison.Ordinal)).OrderBy(s => s.RawId).ToArray();
        private static Audit Capture()
        {
            return new Audit { saingeomHash = Hash("Weapon_SwordEvolved"), jujakungHash = Hash("Weapon_Jujakung"),
                weapons = AssetDatabase.FindAssets("t:WeaponData", new[] { "Assets/_Project/Data" }).Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g))).OrderBy(w => w.RawId).Select(w => {
                    var interval = w.Cooldown + (w.Behaviour == WeaponBehaviourType.BowProjectile ? w.LeavesFireTrail ? .24f : .12f : w.Behaviour == WeaponBehaviourType.SpearThrust ? .12f : w.Behaviour == WeaponBehaviourType.MatchlockShot ? .32f : 0);
                    return new WeaponRow { id = w.RawId, damage = w.Damage, interval = interval, radius = w.SecondarySize, range = w.Range, duration = w.EffectDuration, tick = w.TickInterval, amount = w.ProjectileCount, singleActivationProxyDps = w.Damage / interval };
                }).ToArray(),
                stages = Stages().Select(s => {
                    var xp = s.Wave.Segments.Select((row, index) => {
                        var weights = row.EnemyWeights; var weight = weights == null ? 0 : weights.Sum(w => w.Weight);
                        var perEnemy = weight <= 0 ? Mathf.Max(1, Mathf.RoundToInt(s.Infantry.ExperienceValue * row.ExperienceMultiplier)) : weights.Sum(w => w.Weight * Mathf.Max(1, Mathf.RoundToInt(w.Enemy.ExperienceValue * row.ExperienceMultiplier))) / weight;
                        var end = index + 1 < s.Wave.Segments.Length ? s.Wave.Segments[index + 1].StartSeconds : s.Wave.DurationSeconds;
                        return Mathf.Max(0, end - row.StartSeconds) / row.SpawnInterval * perEnemy;
                    }).Sum();
                    var left = xp * .75f; var level = 1; var curve = s.ExperienceCurve.CreateRuntimeCurve();
                    while (level < 200 && left >= curve.GetRequiredExperience(level)) left -= curve.GetRequiredExperience(level++);
                    return new StageRow { id = s.RawId, naval = s.IsNavalStage, infantryHealth = s.Wave.Segments.Select(r => s.Infantry.MaxHealth * r.HealthMultiplier).ToArray(),
                        damage = s.Wave.Segments.Select(r => s.Infantry.ContactDamage * r.DamageMultiplier).ToArray(), interval = s.Wave.Segments.Select(r => r.SpawnInterval).ToArray(),
                        cap = s.Wave.Segments.Select(r => r.MaximumAliveEnemies).ToArray(), bossHealth = s.Wave.MainBossEvent.Enemy.MaxHealth, xpCeiling = xp, levelAt75PercentSupply = level };
                }).ToArray() };
        }
    }
}
