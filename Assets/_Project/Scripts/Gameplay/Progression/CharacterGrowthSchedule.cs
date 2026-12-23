using System;

namespace Joseon.Gameplay.Progression
{
    public static class CharacterGrowthSchedule
    {
        public const float TemporaryBonus = 0.03f;
        public static int NewMilestones(int previousLevel, int currentLevel)
        {
            if (previousLevel < 1 || currentLevel < previousLevel) throw new ArgumentOutOfRangeException(nameof(currentLevel));
            return currentLevel / 5 - previousLevel / 5;
        }
    }
}
