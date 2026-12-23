using System;
using System.Collections.Generic;

namespace Joseon.Gameplay.Persistence
{
    [Serializable]
    public sealed class WeaponCollectionProgress
    {
        public string weaponId;
        // At most five stable run tokens per weapon. Retries cannot count the same run twice.
        public List<string> runIds = new List<string>();
    }

    public static class WeaponCollectionRules
    {
        public const int RequiredRuns = 5;
        public static int CharacterIndex(string weaponId)
        {
            for (var i = 0; i < TemporaryCharacterCatalog.Count; i++)
                if (TemporaryCharacterCatalog.Get(i).StartingWeaponId == weaponId) return i;
            return -1;
        }
    }
}
