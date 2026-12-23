using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public sealed class QualityAudioImportPolicy : AssetPostprocessor
    {
        public override uint GetVersion() => 1;
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/_Project/Resources/PrototypeAudio/Quality/")) return;
            var importer=(AudioImporter)assetImporter;
            var sample=importer.defaultSampleSettings;
            sample.loadType=AudioClipLoadType.DecompressOnLoad;
            // PCM prevents a codec boundary click in seamless environmental loops.
            sample.compressionFormat=assetPath.Contains("/Ambient_") ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
            sample.quality=.85f; sample.sampleRateSetting=AudioSampleRateSetting.OverrideSampleRate; sample.sampleRateOverride=44100;
            importer.defaultSampleSettings=sample; importer.forceToMono=true;
        }
    }
}
