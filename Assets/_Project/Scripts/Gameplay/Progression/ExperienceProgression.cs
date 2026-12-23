using System;

namespace Joseon.Gameplay.Progression
{
    public sealed class ExperienceProgression
    {
        private readonly ExperienceCurve curve;

        public ExperienceProgression(ExperienceCurve curve)
        {
            this.curve = curve ?? throw new ArgumentNullException(nameof(curve));
            Level = 1;
        }

        public int Level { get; private set; }
        public int CurrentExperience { get; private set; }
        public int PendingLevelUps { get; private set; }
        public int RequiredExperience => curve.GetRequiredExperience(Level);
        public float NormalizedExperience => (float)CurrentExperience / RequiredExperience;

        public int ExperienceToReachLevel(int targetLevel)
        {
            if (targetLevel < 1) throw new ArgumentOutOfRangeException(nameof(targetLevel));
            if (targetLevel <= Level) return 0;
            var amount = -CurrentExperience;
            for (var level = Level; level < targetLevel; level++)
                amount = checked(amount + curve.GetRequiredExperience(level));
            return amount;
        }

        public int AddExperience(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            CurrentExperience = checked(CurrentExperience + amount);
            var gainedLevels = 0;
            while (CurrentExperience >= RequiredExperience)
            {
                CurrentExperience -= RequiredExperience;
                Level++;
                PendingLevelUps++;
                gainedLevels++;
            }

            return gainedLevels;
        }

        public bool TryConsumePendingLevelUp()
        {
            if (PendingLevelUps == 0)
            {
                return false;
            }

            PendingLevelUps--;
            return true;
        }
    }
}
