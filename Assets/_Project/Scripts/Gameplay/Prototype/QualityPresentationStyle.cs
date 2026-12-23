using System;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    // One art-direction contract shared by world actors, scenery, UI and authoring previews.
    [Serializable]
    public sealed class QualityPresentationStyle
    {
        public float actorSaturation = .90f, actorContrast = 1.035f, actorBrightness = 1.045f, innerInk = .16f;
        public float scenerySaturation = .86f, sceneryContrast = 1.025f, sceneryBrightness = 1.02f;
        public float footShadowOpacity = .25f, contactCorrectionLimit = .055f;
        public int maximumDecorativeFlames = 48, maximumAreaParticles = 72;
        private static QualityPresentationStyle current;
        public static QualityPresentationStyle Current => current ??= Load();
        private static readonly bool baseline = (Debug.isDebugBuild || Application.isEditor) && Array.Exists(Environment.GetCommandLineArgs(), a => a == "--quality-baseline");
        public static bool Baseline => baseline;
        public static Vector4 ActorParameters => Baseline ? new Vector4(1, 1, 1, 0) : new Vector4(Current.actorSaturation, Current.actorContrast, Current.actorBrightness, Current.innerInk);
        private static QualityPresentationStyle Load()
        {
            var file = Resources.Load<TextAsset>("Presentation/Style");
            return file == null ? new QualityPresentationStyle() : JsonUtility.FromJson<QualityPresentationStyle>(file.text);
        }
        public static void ApplyActorMaterial(Material material) { if (material != null) material.SetVector("_ArtStyle", ActorParameters); }
        public static readonly Color Ink = new Color(.055f, .065f, .06f, 1);
        public static readonly Color Paper = new Color(.89f, .86f, .74f, 1);
        public static readonly Color Brass = new Color(.83f, .69f, .43f, 1);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void FramePacing()
        { QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60; }
    }
}
