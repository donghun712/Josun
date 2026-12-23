using System;

namespace Joseon.Gameplay.Stage
{
    // Authored encounter scaling, never dynamic difficulty based on the player's
    // chosen loadout. Early ordinary infantry takes one sword strike / one arrow;
    // spearmen, ranged threats and late waves retain distinct durability.
    public static class StandardCampaignBalance
    {
        public const int Revision = 2;
        public const int Minutes = 10;
        private static readonly float[] health = { .44f, .52f, .62f, .74f, .88f, 1.04f, 1.20f, 1.36f, 1.52f, 1.68f };
        public static float HealthMultiplier(int chapter, int stageNumber, int minute)
        {
            if (chapter < 1 || chapter > 6) throw new ArgumentOutOfRangeException(nameof(chapter));
            if (stageNumber < 1 || stageNumber > 5) throw new ArgumentOutOfRangeException(nameof(stageNumber));
            if (minute < 0 || minute >= Minutes) throw new ArgumentOutOfRangeException(nameof(minute));
            return health[minute] * (1 + StageOrdinal(chapter, stageNumber) * .035f);
        }
        public static int StageOrdinal(int chapter, int number)
        {
            if (chapter < 1 || chapter > 6 || number < 1 || number > 5) throw new ArgumentOutOfRangeException();
            return (chapter - 1) * 5 + number - 1;
        }
    }
}
