using System;
using UnityEngine;

namespace Joseon.Gameplay.Persistence
{
    [Serializable]
    public sealed class CollectibleRewardRules
    {
        public float fieldDropProbability = 0.001f;
        public float clearOneProbability = 0.25f;
        public float clearTwoProbability = 0.05f;
        public float clearThreeProbability = 0.01f;
        public float clearMaximumProbability = 0.50f;
        public float chestDoubleProbability = 0.20f;
        public float chestTripleProbability = 0.05f;
        public float maximumLuckMultiplier = 3f;
        public int duplicateCurrency = 10;
        public float maximumBonusPerStat = 1f;
        public const float SpecialItemWeight = 0.01f;
        private static CollectibleRewardRules active;

        public static CollectibleRewardRules Active
        {
            get
            {
                if (active != null) return active;
                var asset = Resources.Load<TextAsset>("Collectibles/CollectibleRewardRules");
                if (asset == null) throw new InvalidOperationException("Collectible reward rules are missing.");
                var rules = JsonUtility.FromJson<CollectibleRewardRules>(asset.text);
                if (rules == null) throw new InvalidOperationException("Collectible reward rules are invalid.");
                rules.Validate();
                active = rules;
                return active;
            }
        }

        public void Validate()
        {
            foreach (var rate in new[] { fieldDropProbability, clearOneProbability, clearTwoProbability, clearThreeProbability,
                         clearMaximumProbability, chestDoubleProbability, chestTripleProbability, maximumBonusPerStat })
                if (float.IsNaN(rate) || float.IsInfinity(rate) || rate < 0f || rate > 1f)
                    throw new InvalidOperationException("Invalid collectible/chest probability or bonus limit.");
            if (clearOneProbability + clearTwoProbability + clearThreeProbability > 1f ||
                chestDoubleProbability + chestTripleProbability > 1f || duplicateCurrency < 0 ||
                float.IsNaN(maximumLuckMultiplier) || float.IsInfinity(maximumLuckMultiplier) || maximumLuckMultiplier < 1f)
                throw new InvalidOperationException("Invalid collectible reward policy.");
        }

        public bool ShouldDrop(float luck, float roll) => UnitRoll(roll) < Mathf.Min(1f, fieldDropProbability * Luck(luck));

        public int RollClearCount(float luck, float roll) => RollCount(luck, roll, clearOneProbability, clearTwoProbability, clearThreeProbability, 0, clearMaximumProbability);

        public int RollChestCount(float luck, float roll) => RollCount(luck, roll, 0f, chestDoubleProbability, chestTripleProbability, 1);

        public int RollIndex(float roll) => RollIndexForChapter(roll, 0);

        public static float GetItemWeight(int index) => NationalTreasureCatalog.Get(index).IsSpecial ? SpecialItemWeight : 1f;

        public int RollIndexForChapter(float roll, int chapter, ProfileSaveData profile = null)
        {
            var value = UnitRoll(roll);
            if (chapter < 0 || chapter > TemporaryStageCatalog.ChapterCount) throw new ArgumentOutOfRangeException(nameof(chapter));
            var first = chapter == 0 ? 0 : NationalTreasureCatalog.Count * (chapter - 1) / TemporaryStageCatalog.ChapterCount;
            var end = chapter == 0 ? NationalTreasureCatalog.Count : NationalTreasureCatalog.Count * chapter / TemporaryStageCatalog.ChapterCount;
            var total = WeightSum(first, end, profile);
            // Prefer missing items. When a chapter is complete, allow the remaining global collection.
            if (total <= 0d && profile != null)
            {
                first = 0; end = NationalTreasureCatalog.Count;
                total = WeightSum(first, end, profile);
            }
            // A complete collection keeps the existing duplicate-currency reward behavior.
            if (total <= 0d) { profile = null; total = WeightSum(first, end, null); }
            var target = value * total;
            var last = first;
            for (var i = first; i < end; i++)
            {
                if (profile != null && profile.HasCollectible(i)) continue;
                last = i; target -= GetItemWeight(i);
                if (target < 0d) return i;
            }
            return last;
        }

        private static double WeightSum(int first, int end, ProfileSaveData profile)
        {
            var total = 0d;
            for (var i = first; i < end; i++)
                if (profile == null || !profile.HasCollectible(i)) total += GetItemWeight(i);
            return total;
        }

        private int RollCount(float luck, float roll, float one, float two, float three, int fallback, float maximumProbability = 1f)
        {
            var sum = one + two + three;
            if (sum <= 0f) return fallback;
            var scale = Mathf.Min(Luck(luck), maximumProbability / sum);
            var value = UnitRoll(roll);
            if (value < three * scale) return 3;
            if (value < (three + two) * scale) return 2;
            if (value < sum * scale) return one > 0f ? 1 : fallback;
            return fallback;
        }

        private float Luck(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 1f : Mathf.Clamp(value, 1f, maximumLuckMultiplier);
        private static float UnitRoll(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value));
            return Mathf.Clamp(value, 0f, 0.9999999f);
        }
    }

    public enum CollectibleRewardSource { Field, StageClear, ChapterBoss }

    public readonly struct CollectibleRewardEntry
    {
        public CollectibleRewardEntry(int index, bool isNew, int currency, CollectibleRewardSource source)
        { Index = index; IsNew = isNew; Currency = currency; Source = source; }
        public int Index { get; }
        public bool IsNew { get; }
        public int Currency { get; }
        public CollectibleRewardSource Source { get; }
    }

    public readonly struct CollectibleSaveRecord
    {
        public CollectibleSaveRecord(ProfileSaveData profile, CollectibleRewardEntry reward) { Profile = profile; Reward = reward; }
        public ProfileSaveData Profile { get; }
        public CollectibleRewardEntry Reward { get; }
    }
}
