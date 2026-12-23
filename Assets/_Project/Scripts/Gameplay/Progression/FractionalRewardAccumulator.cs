using System;

namespace Joseon.Gameplay.Progression
{
    // Run-local fractional rewards survive successive pickups, never save migration.
    public sealed class FractionalRewardAccumulator
    {
        public double Remainder { get; private set; }
        public void Clear() => Remainder = 0;
        public int Consume(int amount, float multiplier)
        {
            if (amount < 0 || float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier < 0)
                throw new ArgumentOutOfRangeException(nameof(amount));
            // Serialized/displayed bonuses use at most six decimals. Strip float
            // representation noise without rounding each individual pickup reward.
            var rate = Math.Round((double)multiplier, 6, MidpointRounding.AwayFromZero);
            var total = Remainder + amount * rate;
            var whole = Math.Floor(total + 0.000000001d);
            if (whole > int.MaxValue) throw new OverflowException("Reward exceeds integer storage.");
            Remainder = Math.Max(0, total - whole);
            return (int)whole;
        }
    }
}
