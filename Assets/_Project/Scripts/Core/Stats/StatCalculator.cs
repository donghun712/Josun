using System;
using System.Collections.Generic;

namespace Joseon.Core.Stats
{
    public static class StatCalculator
    {
        /// <summary>
        /// Applies modifiers in the documented order:
        /// (base + flat sum) * (1 + additive-percent sum) * multiplicative product.
        /// </summary>
        public static float Calculate(
            float baseValue,
            StatType stat,
            IReadOnlyList<StatModifier> modifiers)
        {
            if (modifiers == null)
            {
                throw new ArgumentNullException(nameof(modifiers));
            }

            var flat = 0f;
            var additivePercent = 0f;
            var multiplicative = 1f;

            for (var i = 0; i < modifiers.Count; i++)
            {
                var modifier = modifiers[i];
                if (modifier.Stat != stat)
                {
                    continue;
                }

                switch (modifier.Operation)
                {
                    case StatModifierOperation.Flat:
                        flat += modifier.Value;
                        break;
                    case StatModifierOperation.AdditivePercent:
                        additivePercent += modifier.Value;
                        break;
                    case StatModifierOperation.Multiplicative:
                        multiplicative *= modifier.Value;
                        break;
                    default:
                        throw new ArgumentOutOfRangeException();
                }
            }

            return (baseValue + flat) * (1f + additivePercent) * multiplicative;
        }
    }
}

