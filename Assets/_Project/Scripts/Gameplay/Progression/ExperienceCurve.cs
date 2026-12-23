using System;
using System.Collections.Generic;

namespace Joseon.Gameplay.Progression
{
    public sealed class ExperienceCurve
    {
        private readonly int[] requirements;
        private readonly double quadraticGrowth;

        public ExperienceCurve(IReadOnlyList<int> levelRequirements, float quadraticGrowth = 4f)
        {
            if (float.IsNaN(quadraticGrowth) || float.IsInfinity(quadraticGrowth) || quadraticGrowth < 0)
                throw new ArgumentOutOfRangeException(nameof(quadraticGrowth));
            this.quadraticGrowth = quadraticGrowth;
            if (levelRequirements == null || levelRequirements.Count == 0)
            {
                throw new ArgumentException("At least one level requirement is needed.", nameof(levelRequirements));
            }

            requirements = new int[levelRequirements.Count];
            for (var i = 0; i < requirements.Length; i++)
            {
                if (levelRequirements[i] < 1)
                {
                    throw new ArgumentOutOfRangeException(nameof(levelRequirements));
                }

                requirements[i] = levelRequirements[i];
            }
        }

        public int GetRequiredExperience(int currentLevel)
        {
            if (currentLevel < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(currentLevel));
            }

            if (currentLevel <= requirements.Length) return requirements[currentLevel - 1];
            // Preserve authored early levels; never plateau when the short table ends.
            var extra = (double)currentLevel - requirements.Length;
            var last = requirements[requirements.Length - 1];
            var step = requirements.Length > 1 ? Math.Max(1, last - requirements[requirements.Length - 2]) : 1;
            return (int)Math.Min(int.MaxValue, last + step * extra + quadraticGrowth * extra * extra);
        }
    }
}
