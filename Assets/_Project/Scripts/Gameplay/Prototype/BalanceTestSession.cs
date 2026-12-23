using System;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    // Deliberately outside the campaign catalog and profile: restarting keeps this
    // run context, returning to the menu discards it. No unlock or purchase is saved.
    public static class BalanceTestSession
    {
        public const string ResourcePath = "BalanceTest/Stage_Lv30";
        public const int StartingLevel = 30;
        public static bool Active { get; private set; }
        public static int CharacterIndex { get; private set; }
        public static bool NavalMode { get; private set; }
        public static PrototypeStageData Stage => StageFor(NavalMode);
        public static PrototypeStageData StageFor(bool navalMode) => Resources.Load<PrototypeStageData>(navalMode ? "BalanceTest/Stage_Naval_Lv30" : ResourcePath);

        public static void Begin(int characterIndex, bool navalMode = false)
        {
            if (characterIndex < 0 || characterIndex >= TemporaryCharacterCatalog.Count)
                throw new ArgumentOutOfRangeException(nameof(characterIndex));
            CharacterIndex = characterIndex;
            NavalMode = navalMode;
            Active = true;
        }

        public static void End() { Active = false; CharacterIndex = 0; NavalMode = false; }
    }
}
