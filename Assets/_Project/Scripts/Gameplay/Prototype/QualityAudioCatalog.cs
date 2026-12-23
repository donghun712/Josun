using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public static class QualityAudioCatalog
    {
        public const string Root = "PrototypeAudio/Quality/";
        public const int Variants = 2;
        public static AudioClip Load(CombatSoundCue cue, int variant = 0)
            => Resources.Load<AudioClip>(Root + cue + "_" + (variant % Variants));
        public static AudioClip Step(string surface, int variant)
            => Resources.Load<AudioClip>(Root + "Step_" + surface + "_" + (variant % 3));
        public static AudioClip Hoof(int variant)
            => Resources.Load<AudioClip>(Root + "Hoof_" + (variant % 3));
        public static AudioClip Ambient(string theme)
            => Resources.Load<AudioClip>(Root + "Ambient_" + theme);
    }
}
