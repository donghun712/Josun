using System;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    // The full authoring library references every motion sheet. Combat only needs
    // those dependencies when a selected skin actually changes a renderer.
    [Serializable]
    public sealed class CombatSkinIndex
    {
        [Serializable] public sealed class Entry
        {
            public string group, id;
            public bool isDefault, hasChanges;
        }
        public Entry[] entries;
        private static CombatSkinIndex cached;
        public static CombatSkinIndex Load()
        {
            if (cached != null) return cached;
            var text = Resources.Load<TextAsset>("Cosmetics/CombatSkinIndex");
            return cached = text == null ? null : JsonUtility.FromJson<CombatSkinIndex>(text.text);
        }
        public bool HasVisualChanges(string group, string selected)
        {
            var defaultChanged = false;
            foreach (var entry in entries)
            {
                if (entry.group != group) continue;
                if (entry.id == selected) return entry.hasChanges;
                if (entry.isDefault) defaultChanged = entry.hasChanges;
            }
            return defaultChanged;
        }
    }
}
