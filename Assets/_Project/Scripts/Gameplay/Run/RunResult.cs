using System;

namespace Joseon.Gameplay.Run
{
    public enum RunOutcome
    {
        Cleared,
        Defeated
    }

    public sealed class RunResult
    {
        public RunResult(RunOutcome outcome, float elapsedSeconds, int kills, int level)
        {
            if (elapsedSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
            if (kills < 0) throw new ArgumentOutOfRangeException(nameof(kills));
            if (level < 1) throw new ArgumentOutOfRangeException(nameof(level));

            Outcome = outcome;
            ElapsedSeconds = elapsedSeconds;
            Kills = kills;
            Level = level;
        }

        public RunOutcome Outcome { get; }
        public float ElapsedSeconds { get; }
        public int Kills { get; }
        public int Level { get; }
        public bool IsClear => Outcome == RunOutcome.Cleared;
    }
}
