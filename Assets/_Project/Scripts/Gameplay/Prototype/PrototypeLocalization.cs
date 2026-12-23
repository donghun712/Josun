using System;
using System.Collections.Generic;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace Joseon.Gameplay.Prototype
{
    public static class PrototypeLocalization
    {
        public const string TableName = "Prototype UI";

        private static readonly Dictionary<string, string> cache = new Dictionary<string, string>();
        private static Locale cachedLocale;

        public static string Get(string key, string fallback)
        {
            fallback = ContentDisplayNames.Clean(fallback);
            if (string.IsNullOrWhiteSpace(key)) return fallback;

            var settings = LocalizationSettings.GetInstanceDontCreateDefault();
            if (settings == null) return fallback;

            try
            {
                var locale = LocalizationSettings.SelectedLocale;
                if (locale != cachedLocale)
                {
                    cachedLocale = locale;
                    cache.Clear();
                }

                if (cache.TryGetValue(key, out var cached)) return cached;
                var localized = LocalizationSettings.StringDatabase.GetLocalizedString(TableName, key);
                localized = ContentDisplayNames.Clean(localized);
                if (string.IsNullOrWhiteSpace(localized)) return fallback;
                cache[key] = localized;
                return localized;
            }
            catch
            {
                return fallback;
            }
        }

        public static string Format(string key, string fallback, params object[] arguments)
        {
            return string.Format(Get(key, fallback), arguments);
        }

        public static void ClearCache()
        {
            cachedLocale = null;
            cache.Clear();
        }
    }
}
