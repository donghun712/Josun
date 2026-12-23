using System.Reflection;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class CombatMusicTests
    {
        [TestCase(TemporaryEnvironmentTheme.RiversideField, StageMusicTheme.Default)]
        [TestCase(TemporaryEnvironmentTheme.PalaceCourtyard, StageMusicTheme.Palace)]
        [TestCase(TemporaryEnvironmentTheme.NightCourtyard, StageMusicTheme.Palace)]
        [TestCase(TemporaryEnvironmentTheme.CoastalCamp, StageMusicTheme.Default)]
        [TestCase(TemporaryEnvironmentTheme.CharredVillage, StageMusicTheme.Default)]
        [TestCase(TemporaryEnvironmentTheme.WinterFort, StageMusicTheme.Snow)]
        [TestCase(TemporaryEnvironmentTheme.NavalSea, StageMusicTheme.Naval)]
        public void LoadedEnvironmentSelectsCorrectMusic(TemporaryEnvironmentTheme environment, StageMusicTheme expected)
            => Assert.That(StageMusicCatalog.Resolve(environment), Is.EqualTo(expected));

        [Test] public void NavalFlagOverridesNullOrOtherEnvironmentAndNullLandKeepsOriginalMusic()
        {
            Assert.That(StageMusicCatalog.Resolve(null, true), Is.EqualTo(StageMusicTheme.Naval));
            Assert.That(StageMusicCatalog.Resolve(null, false), Is.EqualTo(StageMusicTheme.Default));
            Assert.That(StageMusicCatalog.IntroResource(StageMusicTheme.Default), Is.Empty);
        }

        [TestCase(StageMusicTheme.Snow)] [TestCase(StageMusicTheme.Palace)] [TestCase(StageMusicTheme.Naval)]
        public void GameMixPairIsStereoStreamingAndPreservesSampleRate(StageMusicTheme theme)
        {
            foreach (var part in new[] { "Intro", "Loop" })
            {
                var path = "Assets/_Project/Resources/PrototypeAudio/StageMusic/" + theme + "_" + part + ".wav";
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                Assert.That(clip, Is.Not.Null, path);
                Assert.That(clip.channels, Is.EqualTo(2)); Assert.That(clip.frequency, Is.EqualTo(44100));
                Assert.That(clip.length, Is.InRange(part == "Loop" ? 60f : 1f, part == "Loop" ? 160f : 45f));
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
                Assert.That(importer.defaultSampleSettings.sampleRateSetting, Is.EqualTo(AudioSampleRateSetting.PreserveSampleRate));
                Assert.That(importer.forceToMono, Is.False); Assert.That(importer.defaultSampleSettings.preloadAudioData, Is.False);
                Assert.That(importer.loadInBackground, Is.False);
            }
        }

        [Test] public void AllAuthoredStagesHaveResolvableMusicResources()
        {
            var count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:PrototypeStageData", new[] { "Assets/_Project/Data", "Assets/_Project/Resources/BalanceTest" }))
            {
                var stage = AssetDatabase.LoadAssetAtPath<PrototypeStageData>(AssetDatabase.GUIDToAssetPath(guid));
                var theme = StageMusicCatalog.Resolve(stage.Environment, stage.IsNavalStage);
                Assert.That(Resources.Load<AudioClip>(StageMusicCatalog.LoopResource(theme)), Is.Not.Null, stage.Id.Value);
                if (theme != StageMusicTheme.Default) Assert.That(Resources.Load<AudioClip>(StageMusicCatalog.IntroResource(theme)), Is.Not.Null, stage.Id.Value);
                count++;
            }
            Assert.That(count, Is.GreaterThanOrEqualTo(32));
        }

        [Test] public void ProvidedMusicIsImportedAsStereoPreservingStreamingResource()
        {
            var clip = Resources.Load<AudioClip>(PrototypeAmbientAudio.CombatMusicResource);
            Assert.That(clip, Is.Not.Null); Assert.That(clip.length, Is.GreaterThan(0f));
            var importer = (AudioImporter)AssetImporter.GetAtPath("Assets/_Project/Resources/PrototypeAudio/Honor_at_the_Frozen_Gate.mp3");
            Assert.That(importer.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
            Assert.That(importer.forceToMono, Is.False); Assert.That(importer.defaultSampleSettings.preloadAudioData, Is.False);
        }
        [Test] public void FrontendStillUsesItsOwnedPlaceholderAndNonSpatialLoop()
        {
            var owner = new GameObject("Frontend music test");
            try
            {
                var music = owner.AddComponent<PrototypeAmbientAudio>();
                typeof(PrototypeAmbientAudio).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(music, null);
                Assert.That(music.HasLoop, Is.True); Assert.That(music.UsesCombatMusic, Is.False);
                Assert.That(music.CurrentClip.name, Is.EqualTo("Temporary Original Ambient Loop"));
                Assert.That(owner.GetComponent<AudioSource>().spatialBlend, Is.Zero);
                Assert.That(owner.GetComponent<AudioSource>().volume, Is.EqualTo(.22f));
                // Explicit cleanup because EditMode AddComponent does not necessarily invoke lifecycle methods.
                typeof(PrototypeAmbientAudio).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(music, null);
            }
            finally { UnityEngine.Object.DestroyImmediate(owner); }
        }
    }
}
