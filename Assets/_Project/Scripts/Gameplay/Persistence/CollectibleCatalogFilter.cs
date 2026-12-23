using System;
using System.Collections.Generic;

namespace Joseon.Gameplay.Persistence
{
    public static class CollectibleCatalogFilter
    {
        public static int[] Find(string query, bool acquiredOnly, ProfileSaveData profile)
        {
            var results = new List<int>();
            var text = (query ?? string.Empty).Trim();
            for (var i = 0; i < NationalTreasureCatalog.Count; i++)
            {
                if (acquiredOnly && (profile == null || !profile.HasCollectible(i))) continue;
                var entry = NationalTreasureCatalog.Get(i);
                if (text.Length == 0 || (i + 1).ToString("000").Contains(text) ||
                    entry.DisplayName.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    entry.officialName.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    entry.region.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0) results.Add(i);
            }
            return results.ToArray();
        }
    }
}
