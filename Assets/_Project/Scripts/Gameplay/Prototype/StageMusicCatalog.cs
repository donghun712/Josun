using Joseon.Gameplay.Data;

namespace Joseon.Gameplay.Prototype
{
    public enum StageMusicTheme { Default, Snow, Palace, Naval }

    // Resolve from the actual loaded environment, not a saved index or enemy faction.
    // This also covers naval balance tests and stages added later with these themes.
    public static class StageMusicCatalog
    {
        public const string DefaultLoop = "PrototypeAudio/Honor_at_the_Frozen_Gate";
        public const string Root = "PrototypeAudio/StageMusic/";
        public static StageMusicTheme Resolve(StageEnvironmentData environment, bool isNaval) =>
            isNaval ? StageMusicTheme.Naval : environment == null ? StageMusicTheme.Default : Resolve(environment.Theme);
        public static StageMusicTheme Resolve(TemporaryEnvironmentTheme theme) => theme switch
        {
            TemporaryEnvironmentTheme.WinterFort => StageMusicTheme.Snow,
            TemporaryEnvironmentTheme.PalaceCourtyard or TemporaryEnvironmentTheme.NightCourtyard => StageMusicTheme.Palace,
            TemporaryEnvironmentTheme.NavalSea => StageMusicTheme.Naval,
            _ => StageMusicTheme.Default
        };
        public static string LoopResource(StageMusicTheme theme) => theme == StageMusicTheme.Default ? DefaultLoop : Root + theme + "_Loop";
        public static string IntroResource(StageMusicTheme theme) => theme == StageMusicTheme.Default ? string.Empty : Root + theme + "_Intro";
    }
}
