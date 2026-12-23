using System;
using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Gameplay.Persistence
{
    [Serializable]
    public sealed class NationalTreasureArtDefinition
    {
        public string id, resourcePath, officialName, provider, photoDescription, licenseCode, sourcePage, imageUrl, retrievedAt;
        public string status;
        public string copyrightHolder, photoSourcePage;
        public string artKind;
        public bool userAuthorizedSubstitute, independentCreationConfirmed;
        public bool IsFeatureBasedSubstitute => artKind == "feature-based-substitute";
    }
    // Visual manifest is separate from the stable 353-item/save-ID text catalog.
    public static class NationalTreasureArtCatalog
    {
        [Serializable] private sealed class Manifest { public int schemaVersion; public NationalTreasureArtDefinition[] entries; }
        private static Dictionary<string, NationalTreasureArtDefinition> byId;
        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private static readonly Queue<string> recent = new Queue<string>();
        public const int MaximumCachedTextures = 24;
        public static int CachedTextureCount => textures.Count;
        public static int AvailableCount { get { EnsureLoaded(); return byId.Count; } }
        public static bool IsAllowedLicense(string code) => code == "A" || code == "E" || code == "A/F" || code == "E/F" || code == "PD-Art";
        // ORIGINAL is provenance for newly generated art, not a licence for a third-party photo.
        public static bool IsAllowedSource(NationalTreasureArtDefinition entry)
        {
            if (entry == null) return false;
            if (!entry.IsFeatureBasedSubstitute) return entry.licenseCode != "ORIGINAL" && IsAllowedLicense(entry.licenseCode);
            return entry.licenseCode == "ORIGINAL" && entry.userAuthorizedSubstitute && entry.independentCreationConfirmed
                && string.IsNullOrEmpty(entry.imageUrl) && string.IsNullOrEmpty(entry.photoSourcePage)
                && !string.IsNullOrEmpty(entry.photoDescription) && !string.IsNullOrEmpty(entry.sourcePage)
                && entry.sourcePage.StartsWith("https://", StringComparison.Ordinal);
        }
        public static NationalTreasureArtDefinition Get(string id)
        { EnsureLoaded(); return id != null && byId.TryGetValue(id, out var item) ? item : null; }
        private static void EnsureLoaded()
        {
            if (byId != null) return;
            byId = new Dictionary<string, NationalTreasureArtDefinition>();
            var json = Resources.Load<TextAsset>("Collectibles/NationalTreasureArtManifest");
            if (json == null) return;
            var manifest = JsonUtility.FromJson<Manifest>(json.text);
            if (manifest == null || manifest.schemaVersion != 1 || manifest.entries == null) return;
            foreach (var entry in manifest.entries)
                if (entry != null && entry.status == "reviewed" && NationalTreasureCatalog.ContainsId(entry.id)
                    && IsAllowedSource(entry) && !string.IsNullOrEmpty(entry.resourcePath)
                    && System.Text.RegularExpressions.Regex.IsMatch(entry.resourcePath,
                        "^Collectibles/PixelArt/" + System.Text.RegularExpressions.Regex.Escape(entry.id) + "_v[1-9][0-9]*$"))
                    byId.TryAdd(entry.id, entry);
        }
        public static Texture2D LoadTexture(string id)
        {
            var entry = Get(id); if (entry == null) return null;
            if (textures.TryGetValue(id, out var cached)) return cached;
            var loaded = Resources.Load<Texture2D>(entry.resourcePath);
            if (loaded == null) return null;
            while (textures.Count >= MaximumCachedTextures && recent.Count > 0)
            {
                var oldest = recent.Dequeue();
                if (textures.Remove(oldest, out var previous) && previous != null) Resources.UnloadAsset(previous);
            }
            textures.Add(id, loaded); recent.Enqueue(id); return loaded;
        }
        public static void ReleaseTextures()
        {
            foreach (var texture in textures.Values) if (texture != null) Resources.UnloadAsset(texture);
            textures.Clear(); recent.Clear();
        }
    }
}
