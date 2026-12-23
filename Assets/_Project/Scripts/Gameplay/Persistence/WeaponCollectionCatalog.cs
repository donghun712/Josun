using System;
using System.Collections.Generic;
using Joseon.Gameplay.Prototype;
using UnityEngine;

namespace Joseon.Gameplay.Persistence
{
    [Serializable]
    public sealed class WeaponCollectibleDefinition
    {
        public string id;
        public string nameLocalizationKey;
        public string fallbackName;
        public string iconId;
        public bool isEvolved;
        public int[] bonusKinds;
        public string[] relatedPassiveIds;
        public string DisplayName => ContentDisplayNames.Clean(PrototypeLocalization.Get(nameLocalizationKey, fallbackName));
        public const float BonusPerStat = .01f;
    }

    // Separate from treasures: character unlocks grant starter entries; other entries require five runs.
    public static class WeaponCollectionCatalog
    {
        [Serializable] private sealed class Snapshot { public int schemaVersion; public WeaponCollectibleDefinition[] entries; }
        private static WeaponCollectibleDefinition[] entries;
        private static readonly Dictionary<string, int> indices = new Dictionary<string, int>();
        public static int Count { get { EnsureLoaded(); return entries.Length; } }
        public static WeaponCollectibleDefinition Get(int index)
        {
            EnsureLoaded();
            if (index < 0 || index >= entries.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return entries[index];
        }
        public static bool TryGetIndex(string id, out int index)
        { EnsureLoaded(); index = -1; return id != null && indices.TryGetValue(id, out index); }
        public static float GetBonus(ProfileSaveData profile, CollectibleBonusKind kind)
        {
            if (profile == null) return 0f;
            var total = 0f;
            for (var i = 0; i < Count; i++)
                if (profile.HasWeaponCollectible(i) && Array.IndexOf(Get(i).bonusKinds, (int)kind) >= 0)
                    total += WeaponCollectibleDefinition.BonusPerStat;
            return total;
        }
        public static int[] Find(string query, bool acquiredOnly, ProfileSaveData profile)
        {
            var text = (query ?? string.Empty).Trim(); var matches = new List<int>();
            for (var i = 0; i < Count; i++)
            {
                var entry = Get(i);
                if (acquiredOnly && (profile == null || !profile.HasWeaponCollectible(i))) continue;
                if (text.Length == 0 || entry.DisplayName.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    entry.fallbackName.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    entry.id.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0) matches.Add(i);
            }
            return matches.ToArray();
        }
        public static void ClearCache() { entries = null; indices.Clear(); }
        private static void EnsureLoaded()
        {
            if (entries != null) return;
            var asset = Resources.Load<TextAsset>("Collectibles/WeaponCollectionCatalog");
            var snapshot = asset == null ? null : JsonUtility.FromJson<Snapshot>(asset.text);
            if (snapshot == null || snapshot.schemaVersion != 1 || snapshot.entries == null || snapshot.entries.Length == 0)
                throw new InvalidOperationException("Weapon collection catalog is missing or invalid.");
            var validated = new Dictionary<string, int>();
            for (var i = 0; i < snapshot.entries.Length; i++)
            {
                var item = snapshot.entries[i];
                if (item == null || string.IsNullOrWhiteSpace(item.id) || string.IsNullOrWhiteSpace(item.fallbackName) ||
                    string.IsNullOrWhiteSpace(item.nameLocalizationKey) || string.IsNullOrWhiteSpace(item.iconId) ||
                    item.bonusKinds == null || item.bonusKinds.Length == 0 || !validated.TryAdd(item.id, i))
                    throw new InvalidOperationException("Weapon collection has incomplete or duplicate entries.");
                var kinds = new HashSet<int>();
                foreach (var kind in item.bonusKinds)
                    if (!Enum.IsDefined(typeof(CollectibleBonusKind), kind) || !kinds.Add(kind))
                        throw new InvalidOperationException("Weapon collection has invalid or repeated stat bonuses.");
            }
            indices.Clear(); foreach (var pair in validated) indices.Add(pair.Key, pair.Value);
            entries = snapshot.entries;
        }
    }
}
