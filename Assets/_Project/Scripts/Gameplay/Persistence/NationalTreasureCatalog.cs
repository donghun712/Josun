using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Joseon.Gameplay.Persistence
{
    // Keep the original three numeric values stable; saves contain collectible IDs, not bonus types.
    public enum CollectibleBonusKind { Attack = 0, Health = 1, MoveSpeed = 2, Defense = 3, Luck = 4, Experience = 5,
        AttackSpeed = 6, Area = 7, Duration = 8, Magnetism = 9, Currency = 10, ProjectileSpeed = 11 }

    [Serializable]
    public sealed class NationalTreasureDefinition
    {
        public string id;
        public string officialName;
        public string region;
        public string designationCode;
        public string regionCode;
        public string sourceUrl;
        public int bonusKind;
        public float bonus;
        public bool IsSpecial => int.TryParse(DesignationNumber, out var number) && number >= 1 && number <= 10;

        // Use the source designation, never the catalog slot (which changes after gaps/subnumbers).
        public string DesignationNumber
        {
            get
            {
                if (designationCode == null || designationCode.Length != 13 ||
                    !int.TryParse(designationCode.Substring(0, 6), out var number) || number <= 0 ||
                    !int.TryParse(designationCode.Substring(9, 2), out var subnumber)) return string.Empty;
                return number.ToString(CultureInfo.InvariantCulture) +
                    (subnumber == 0 ? string.Empty : "-" + subnumber.ToString(CultureInfo.InvariantCulture));
            }
        }

        public string DisplayName => (DesignationNumber.Length == 0 ? "국보" : "국보 제" + DesignationNumber + "호") +
            " · " + officialName.Trim();
    }

    public static class NationalTreasureCatalog
    {
        [Serializable]
        private sealed class Snapshot
        {
            public int schemaVersion;
            public string retrievedAt;
            public string provider;
            public string sourceUrl;
            public int officialRecordCount;
            public bool includesImages;
            public NationalTreasureDefinition[] entries;
        }

        private static Snapshot snapshot;
        private static readonly Dictionary<string, int> IndexById = new Dictionary<string, int>();

        public static int Count { get { EnsureLoaded(); return snapshot.entries.Length; } }
        public static int OfficialRecordCount { get { EnsureLoaded(); return snapshot.officialRecordCount; } }
        public static string RetrievedAt { get { EnsureLoaded(); return snapshot.retrievedAt; } }
        public static string Provider { get { EnsureLoaded(); return snapshot.provider; } }
        public static string SourceUrl { get { EnsureLoaded(); return snapshot.sourceUrl; } }

        public static NationalTreasureDefinition Get(int index)
        {
            EnsureLoaded();
            if (index < 0 || index >= snapshot.entries.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return snapshot.entries[index];
        }

        public static bool ContainsId(string id)
        {
            EnsureLoaded();
            return id != null && IndexById.ContainsKey(id);
        }

        public static bool TryGetIndex(string id, out int index)
        {
            EnsureLoaded();
            index = -1;
            return id != null && IndexById.TryGetValue(id, out index);
        }

        public static float GetBonus(ProfileSaveData profile, int kind)
        {
            var total = 0f;
            for (var i = 0; i < Count; i++)
                if (Get(i).bonusKind == kind && profile.HasCollectible(i)) total += Get(i).bonus;
            return Mathf.Min(CollectibleRewardRules.Active.maximumBonusPerStat, total);
        }

        private static void EnsureLoaded()
        {
            if (snapshot != null) return;
            var asset = Resources.Load<TextAsset>("Collectibles/NationalTreasureCatalog");
            if (asset == null) throw new InvalidOperationException("National treasure text catalog is missing.");
            var loaded = JsonUtility.FromJson<Snapshot>(asset.text);
            if (loaded == null || loaded.schemaVersion != 1 || loaded.includesImages || loaded.entries == null ||
                loaded.entries.Length == 0 || loaded.officialRecordCount < loaded.entries.Length)
                throw new InvalidOperationException("National treasure catalog is invalid.");
            var indices = new Dictionary<string, int>();
            for (var i = 0; i < loaded.entries.Length; i++)
            {
                var item = loaded.entries[i];
                if (item == null || string.IsNullOrWhiteSpace(item.id) || string.IsNullOrWhiteSpace(item.officialName) ||
                    string.IsNullOrWhiteSpace(item.sourceUrl) || item.bonusKind < 0 || item.bonusKind > (int)CollectibleBonusKind.Experience ||
                    float.IsNaN(item.bonus) || float.IsInfinity(item.bonus) || item.bonus < 0f ||
                    !indices.TryAdd(item.id, i))
                    throw new InvalidOperationException("National treasure catalog contains incomplete or duplicate records.");
            }
            IndexById.Clear();
            foreach (var pair in indices) IndexById.Add(pair.Key, pair.Value);
            snapshot = loaded;
        }
    }
}
