using System.Collections.Generic;
using Joseon.Core.Stats;
using NUnit.Framework;

namespace Joseon.Core.Tests
{
    public sealed class StatCalculatorTests
    {
        [Test]
        public void Calculate_AppliesDocumentedOperationOrder()
        {
            var modifiers = new List<StatModifier>
            {
                new StatModifier(StatType.AttackPower, StatModifierOperation.Flat, 10f),
                new StatModifier(StatType.AttackPower, StatModifierOperation.AdditivePercent, 0.5f),
                new StatModifier(StatType.AttackPower, StatModifierOperation.Multiplicative, 2f),
                new StatModifier(StatType.Defense, StatModifierOperation.Flat, 999f)
            };

            var result = StatCalculator.Calculate(100f, StatType.AttackPower, modifiers);

            Assert.That(result, Is.EqualTo(330f));
        }
    }
}

