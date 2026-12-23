using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class PrototypeCombatMusicBuilder
    {
        public const string AssetPath = "Assets/_Project/Resources/PrototypeAudio/Honor_at_the_Frozen_Gate.mp3";
        [MenuItem("Joseon/Apply Provided Combat Music")]
        public static void ApplyFromCommandLine()
        {
            AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(AssetPath) as AudioImporter;
            if (importer == null) throw new System.InvalidOperationException("Combat music audio importer missing.");
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = .8f; settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = false;
            importer.defaultSampleSettings = settings; importer.forceToMono = false;
            importer.loadInBackground = true; importer.SaveAndReimport();
            var clip = Resources.Load<AudioClip>(PrototypeAmbientAudio.CombatMusicResource);
            if (clip == null || clip.length <= 0f) throw new System.InvalidOperationException("Combat music failed to import.");
            Debug.Log($"Provided combat music imported: {clip.name}; duration={clip.length:F3}s; channels={clip.channels}; sampleRate={clip.frequency}; streaming; volume=0.22; frontend unchanged.");
        }
    }
}
