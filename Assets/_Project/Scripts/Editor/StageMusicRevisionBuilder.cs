using System;
using System.IO;
using System.Linq;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEngine;

namespace Joseon.Editor
{
    public static class StageMusicRevisionBuilder
    {
        public const string AudioRoot = "Assets/_Project/Resources/PrototypeAudio/StageMusic/";
        [MenuItem("Joseon/Apply Stage Music Revision")]
        public static void ApplyFromCommandLine()
        {
            if (!File.Exists("Reports/StageMusic_20261023/Preparation.json"))
                throw new InvalidOperationException("Run Tools/Prepare-StageMusic.py before importing game music.");
            foreach (var theme in new[] { StageMusicTheme.Snow, StageMusicTheme.Palace, StageMusicTheme.Naval })
            foreach (var part in new[] { "Intro", "Loop" })
            {
                var path = AudioRoot + theme + "_" + part + ".wav";
                if (!File.Exists(path)) throw new InvalidOperationException("Prepared music missing: " + path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) throw new InvalidOperationException("Music importer missing: " + path);
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.Streaming;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = .85f;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                settings.preloadAudioData = false;
                importer.defaultSampleSettings = settings;
                importer.forceToMono = false;
                importer.loadInBackground = false;
                importer.SaveAndReimport();
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null || clip.channels != 2 || clip.frequency != 44100 || clip.length <= 0)
                    throw new InvalidOperationException("Prepared clip failed import validation: " + path);
            }
            AssetDatabase.SaveAssets();
            ExportSnapshot();
            Debug.Log("Stage music imported: snow/palace/naval intro + streamed loop; original combat/frontend tracks retained.");
        }

        public static void ExportSnapshot()
        {
            var rows = AssetDatabase.FindAssets("t:PrototypeStageData", new[] { "Assets/_Project/Data", "Assets/_Project/Resources/BalanceTest" })
                .Select(g => AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(s => s != null).OrderBy(s => s.Id.Value).Select(s => {
                    var theme = StageMusicCatalog.Resolve(s.Environment, s.IsNavalStage);
                    return new StageRow { stageId = s.Id.Value, environment = s.Environment == null ? "None" : s.Environment.Theme.ToString(),
                        theme = theme.ToString(), loopResource = StageMusicCatalog.LoopResource(theme), introResource = StageMusicCatalog.IntroResource(theme) };
                }).ToArray();
            var clips = new[] { StageMusicTheme.Snow, StageMusicTheme.Palace, StageMusicTheme.Naval }
                .SelectMany(t => new[] { StageMusicCatalog.IntroResource(t), StageMusicCatalog.LoopResource(t) })
                .Select(p => { var clip = Resources.Load<AudioClip>(p); return new ClipRow {
                    resource = p, available = clip != null, seconds = clip == null ? 0 : clip.length,
                    sampleRate = clip == null ? 0 : clip.frequency, channels = clip == null ? 0 : clip.channels }; }).ToArray();
            if (clips.Any(c => !c.available)) throw new InvalidOperationException("A stage music resource was not included.");
            Directory.CreateDirectory("Reports/StageMusic_20261023");
            File.WriteAllText("Reports/StageMusic_20261023/Integration.json", JsonUtility.ToJson(new Snapshot { stages = rows, clips = clips }, true));
        }

        public static void BuildFromCommandLine() { ExportSnapshot(); PrototypeWindowsBuild.BuildFromCommandLine(); }
        [Serializable] private sealed class Snapshot
        {
            public string date = "2026-10-23";
            public float sourceVolume = PrototypeAmbientAudio.MusicVolume;
            public string playback = "Scene-owned, two-source DSP-scheduled intro once + cyclic body; unaffected by timeScale; stopped on disable/unload.";
            public bool listeningReviewComplete = false;
            public StageRow[] stages;
            public ClipRow[] clips;
        }
        [Serializable] private sealed class StageRow { public string stageId, environment, theme, loopResource, introResource; }
        [Serializable] private sealed class ClipRow { public string resource; public bool available; public float seconds; public int sampleRate, channels; }
    }
}
