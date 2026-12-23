using System;

namespace Joseon.Gameplay.Stage
{
    public enum TutorialBattlePhase { Pursuit, GoryeoBattle, Complete }

    // Independent of the finite wave timeline: phase two has no time limit or spawn cutoff.
    public sealed class TutorialBattleProgress
    {
        public TutorialBattleProgress(float survivalSeconds, int requiredKills)
        {
            if (survivalSeconds <= 0) throw new ArgumentOutOfRangeException(nameof(survivalSeconds));
            if (requiredKills <= 0) throw new ArgumentOutOfRangeException(nameof(requiredKills));
            SurvivalSeconds = survivalSeconds;
            RequiredKills = requiredKills;
        }
        public float SurvivalSeconds { get; }
        public int RequiredKills { get; }
        public float ElapsedSeconds { get; private set; }
        public float RemainingSurvivalSeconds => Math.Max(0f, SurvivalSeconds - ElapsedSeconds);
        public int BlockerKills { get; private set; }
        public TutorialBattlePhase Phase => ElapsedSeconds < SurvivalSeconds ? TutorialBattlePhase.Pursuit
            : BlockerKills < RequiredKills ? TutorialBattlePhase.GoryeoBattle : TutorialBattlePhase.Complete;
        public void Advance(float seconds)
        {
            if (seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (Phase != TutorialBattlePhase.Complete) ElapsedSeconds += seconds;
        }
        public bool RecordBlockerKill()
        {
            if (Phase != TutorialBattlePhase.GoryeoBattle) return false;
            BlockerKills++;
            return true;
        }
    }
}
