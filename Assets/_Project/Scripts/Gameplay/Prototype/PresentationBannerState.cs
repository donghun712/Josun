using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public enum StagePresentationCue { Arrival, MiniBoss, MainBoss, Evolution, Cleared, Defeated }
    public sealed class PresentationBannerState
    {
        public StagePresentationCue Cue { get; private set; }
        public float Remaining { get; private set; }
        public bool IsActive => Remaining > 0f;
        public static int Priority(StagePresentationCue cue) => cue switch
        { StagePresentationCue.Cleared or StagePresentationCue.Defeated => 4, StagePresentationCue.MainBoss => 3, StagePresentationCue.Evolution => 2, StagePresentationCue.MiniBoss => 1, _ => 0 };
        public bool Show(StagePresentationCue cue, bool chapterFinale = false)
        {
            if (IsActive && Priority(cue) < Priority(Cue)) return false;
            Cue = cue; Remaining = chapterFinale && cue == StagePresentationCue.MainBoss ? 3.6f : cue == StagePresentationCue.Arrival ? 3.2f : 1.8f; return true;
        }
        public void Advance(float scaledSeconds) => Remaining = Mathf.Max(0f, Remaining - Mathf.Max(0f, scaledSeconds));
        public string TitleKey => "presentation." + Cue.ToString().ToLowerInvariant();
    }
}
