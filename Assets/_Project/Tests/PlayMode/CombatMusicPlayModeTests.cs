using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Joseon.Core.Tests
{
    public sealed class CombatMusicPlayModeTests
    {
        private string previousPath;
        [SetUp] public void IsolateSave()
        {
            BalanceTestSession.End();
            previousPath = ProfileSaveService.EditorTestSavePath;
            ProfileSaveService.EditorTestSavePath = Path.Combine(Path.GetTempPath(), "JoseonStageMusicQA", System.Guid.NewGuid().ToString("N"), "profile.json");
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            BalanceTestSession.End(); Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            ProfileSaveService.EditorTestSavePath = previousPath;
        }
        private static void SelectFixture(int index)
        {
            var previousStages = string.Join(",", Enumerable.Range(2, System.Math.Max(0, index - 2)).Select(i => "\"" + TemporaryStageCatalog.Id(i) + "\""));
            var json = "{\"schemaVersion\":9,\"selectedStageIndex\":" + index + ",\"selectedCharacterIndex\":0,\"clearedStageIds\":[" + previousStages + "]}";
            ProfileSaveService.CreateDefault().Save(JsonUtility.FromJson<ProfileSaveData>(json));
        }
        [UnityTest] public IEnumerator CombatSceneUsesProvidedLoopWithoutReplacingFrontendOrDestroyingSharedClip()
        {
            SelectFixture(2);
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat");
            var music = Object.FindFirstObjectByType<PrototypeAmbientAudio>(); var clip = Resources.Load<AudioClip>(PrototypeAmbientAudio.CombatMusicResource);
            Assert.That(music.UsesCombatMusic, Is.True); Assert.That(music.CurrentClip, Is.SameAs(clip)); Assert.That(music.HasLoop, Is.True);
            var source = music.PlaybackSource; Assert.That(source.clip, Is.SameAs(clip)); Assert.That(source.loop, Is.True);
            var feedbackMixer = music.GetComponent<CombatSoundBus>();
            Assert.That(feedbackMixer, Is.Not.Null);
            Assert.That(feedbackMixer.OwnsSource(source), Is.False, "Combat voices must never reuse the imported music source.");
            Assert.That(source.spatialBlend, Is.Zero); Assert.That(source.volume, Is.EqualTo(.22f));
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>(); controller.SetPaused(true);
            yield return null; Assert.That(source.clip, Is.SameAs(clip));
            music.enabled = false; Assert.That(source.isPlaying, Is.False);
            music.enabled = true; Assert.That(source.clip, Is.SameAs(clip));
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype");
            Assert.That(clip != null, Is.True); Assert.That(Resources.Load<AudioClip>(PrototypeAmbientAudio.CombatMusicResource), Is.SameAs(clip));
            Assert.That(Object.FindObjectsByType<PrototypeAmbientAudio>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindFirstObjectByType<PrototypeAmbientAudio>().UsesCombatMusic, Is.False);
        }

        [UnityTest] public IEnumerator CampaignMusicUsesActualStageWithScheduledIntroSurvivesPauseAndStopsBothSources()
        {
            foreach (var index in new[] { 7, 12, 21, 27, 2 })
            {
                SelectFixture(index); Time.timeScale = 1f;
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
                var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
                var music = controller.GetComponent<PrototypeAmbientAudio>();
                var expected = StageMusicCatalog.Resolve(controller.Environment, controller.IsNavalStage);
                Assert.That(music.Theme, Is.EqualTo(expected));
                Assert.That(music.CurrentResource, Is.EqualTo(StageMusicCatalog.LoopResource(expected)));
                Assert.That(music.CurrentClip, Is.SameAs(Resources.Load<AudioClip>(music.CurrentResource)));
                Assert.That(music.HasLoop, Is.True); Assert.That(music.UsesCombatMusic, Is.True);
                var bus = controller.GetComponent<CombatSoundBus>();
                Assert.That(bus.OwnsSource(music.PlaybackSource), Is.False);
                Assert.That(music.PlaybackSource.volume, Is.EqualTo(PrototypeAmbientAudio.MusicVolume));
                if (expected != StageMusicTheme.Default)
                {
                    Assert.That(music.IntroClip, Is.Not.Null); Assert.That(music.IntroSource.loop, Is.False);
                    Assert.That(bus.OwnsSource(music.IntroSource), Is.False);
                    var scheduled = music.ScheduledLoopStartDsp;
                    Assert.That(scheduled, Is.GreaterThan(AudioSettings.dspTime));
                    Assert.That(scheduled-AudioSettings.dspTime, Is.LessThan(music.IntroClip.length + .5));
                    music.ConfigureForStage(controller.Environment, controller.IsNavalStage);
                    Assert.That(music.ScheduledLoopStartDsp, Is.EqualTo(scheduled), "Same-stage configure must not restart the intro.");
                    controller.DismissStageIntro(); controller.SetPaused(true); yield return null;
                    Assert.That(music.ScheduledLoopStartDsp, Is.EqualTo(scheduled), "Pause and choice UI must not reset the music clock.");
                }
                var shared = music.CurrentClip;
                music.enabled = false;
                Assert.That(music.PlaybackSource.isPlaying, Is.False);
                if (music.IntroSource != null) Assert.That(music.IntroSource.isPlaying, Is.False);
                Assert.That(music.ScheduledLoopStartDsp, Is.Zero);
                music.enabled = true; Assert.That(music.CurrentClip, Is.SameAs(shared));
                Time.timeScale = 1f;
            }
            yield return SceneManager.LoadSceneAsync("Frontend_Prototype"); yield return null;
            var frontend = Object.FindFirstObjectByType<PrototypeAmbientAudio>();
            Assert.That(frontend.UsesCombatMusic, Is.False); Assert.That(frontend.IntroSource, Is.Null);
            Assert.That(Object.FindObjectsByType<PrototypeAmbientAudio>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }

        [UnityTest] public IEnumerator NavalBalanceTestUsesSeaMusicInsteadOfSavedLandStage()
        {
            SelectFixture(27); BalanceTestSession.Begin(0, true);
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            Assert.That(controller.IsBalanceTestStage, Is.True);
            Assert.That(controller.GetComponent<PrototypeAmbientAudio>().Theme, Is.EqualTo(StageMusicTheme.Naval));
        }

        private static readonly string Review = System.Environment.GetCommandLineArgs().Contains("--visual-suite")
            ? "Reports/R18/Visual" : "Reports/R16";
        private static void CaptureReview(string file)
        {
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(Review,file+".png"),image.EncodeToPNG()); }
            finally { Object.Destroy(image); }
        }

        private static CombatPrototypeController FreezeFixture()
        {
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            controller.DismissStageIntro();
            controller.enabled = false;
            foreach (var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)) enemy.enabled=false;
            foreach (var component in controller.PlayerHealth.GetComponents<MonoBehaviour>())
                if (component is IWeaponRuntime || component is PlayerMotor) component.enabled=false;
            return controller;
        }

        [UnityTest] public IEnumerator NativeEncounterBilingualLayout()
        {
            if (!System.Environment.GetCommandLineArgs().Contains("--encounter-review")) Assert.Ignore("Private desktop only");
            Directory.CreateDirectory(Review);
            var resize = typeof(Joseon.Gameplay.PlayModeTests.UpgradeCardPresentationPlayModeTests)
                .GetMethod("SetCaptureResolution",BindingFlags.Static|BindingFlags.NonPublic);
            var settings = new PrototypeSettingsService(ProfileSaveService.CreateDefault());
            var audit = new System.Collections.Generic.List<string>{"stage,language,width,height,event,active,x,y,widthPx,overflow"};
            try
            {
                foreach (int language in new[]{0,1})
                {
                    resize.Invoke(null,new object[]{800,450});
                    for(int i=2;i<=31;i++)
                    {
                        SelectFixture(i);
                        settings.SetLanguage(language);
                        Time.timeScale=1;
                        yield return SceneManager.LoadSceneAsync("Sandbox_Combat");
                        yield return null;
                        var controller=FreezeFixture();
                        Assert.That(controller.SelectedStageIndex,Is.EqualTo(i));
                        var hud=Object.FindFirstObjectByType<CombatPrototypeHud>();
                        var timeline=(Joseon.Gameplay.Stage.WaveTimeline)typeof(CombatPrototypeController)
                            .GetField("waveTimeline",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(controller);
                        if(i==2 || i==12 || i==21 || i==27) yield return new WaitForSecondsRealtime(2.6f);
                        foreach(int n in new[]{1,2,3})
                        foreach(int delta in new[]{-4,1})
                        {
                            int start=n==3?540:(n==1?224:462)+(i-2)%5*2;
                            timeline.Advance(start+delta-timeline.ElapsedSeconds);
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            var rect=hud.EncounterRect;
                            audit.Add($"{i},{language},{Screen.width},{Screen.height},{n},{controller.Encounter.Active},{rect.x},{rect.y},{rect.width},{hud.EncounterOverflows}");
                            Assert.That(controller.Encounter.Number,Is.EqualTo(n));
                            Assert.That(rect.width,Is.GreaterThan(0),$"stage {i}");
                            Assert.That(rect.xMin,Is.GreaterThanOrEqualTo(0));
                            Assert.That(rect.xMax,Is.LessThanOrEqualTo(Screen.width));
                            if((i==2 || i==12 || i==21 || i==27) && (n==1 && delta<0 || delta>0))
                                CaptureReview($"Hud-{i}-{language}-{n}-{delta}");
                        }
                    }
                }
            }
            finally
            {
                File.WriteAllLines(Path.Combine(Review,"Layout.csv"),audit);
                settings.SetLanguage(0);
                resize.Invoke(null,new object[]{1280,720});
            }
            Assert.That(audit.Skip(1).All(row=>row.EndsWith(",0")),Is.True);
        }

        [UnityTest] public IEnumerator NativeEncounterBossMix()
        {
            if (!System.Environment.GetCommandLineArgs().Contains("--encounter-review")) Assert.Ignore("Private desktop only");
            Directory.CreateDirectory(Review);
            var rate=Time.captureFramerate;
            var volume=AudioListener.volume;
            foreach(int i in new[]{2,7,27,21})
            {
                SelectFixture(i); Time.timeScale=1;
                yield return SceneManager.LoadSceneAsync("Sandbox_Combat");
                yield return null;
                var controller=FreezeFixture();
                var music=controller.GetComponent<PrototypeAmbientAudio>();
                var rings=controller.GetComponent<PrototypeStageCinematics>();
                yield return new WaitForSecondsRealtime(3f);
                var output=new System.Collections.Generic.List<float>();
                var trace=new System.Collections.Generic.List<string>{"frame,dsp,position,gain,ring"};
                var mini=1f; var main=1f;
                try
                {
                    Time.captureFramerate=60; AudioListener.volume=1;
                    Assert.That(AudioRenderer.Start(),Is.True);
                    if(music.IntroSource!=null) music.IntroSource.Stop();
                    var bgm=music.PlaybackSource;
                    bgm.Stop(); bgm.time=18f; bgm.Play();
                    int channels=AudioSettings.GetConfiguration().speakerMode==AudioSpeakerMode.Mono?1:2;
                    for(int f=0;f<330;f++)
                    {
                        if(f==30 || f==210)
                        {
                            Assert.That(f==30?controller.TrySpawnMiniBoss():controller.TryBeginMainBossPhase(),Is.True);
                            foreach(var enemy in Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None)) enemy.enabled=false;
                        }
                        yield return new WaitForEndOfFrame();
                        float gain=bgm.volume/PrototypeAmbientAudio.MusicVolume;
                        if(f>=30 && f<210) mini=Mathf.Min(mini,gain);
                        if(f>=210) main=Mathf.Min(main,gain);
                        trace.Add($"{f},{AudioSettings.dspTime:F4},{bgm.time:F4},{gain:F4},{rings.IsRingVisible}");
                        if(f==37 || f==220)
                        {
                            Assert.That(rings.IsRingVisible,Is.True);
                            CaptureReview($"Boss-{i}-{f}");
                        }
                        using var buffer=new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame()*channels,Allocator.Temp);
                        Assert.That(AudioRenderer.Render(buffer),Is.True);
                        foreach(float sample in buffer) output.Add(sample);
                    }
                    File.WriteAllLines(Path.Combine(Review,$"Boss-{i}.csv"),trace);
                    WritePcm(Path.Combine(Review,$"Boss-{i}.wav"),output,AudioSettings.outputSampleRate,channels);
                    Assert.That(output.Max(Mathf.Abs),Is.InRange(.01f,.98f));
                    Assert.That(mini,Is.EqualTo(.76f).Within(.04f));
                    Assert.That(main,Is.EqualTo(.62f).Within(.04f));
                    Assert.That(bgm.volume,Is.EqualTo(PrototypeAmbientAudio.MusicVolume).Within(.002f));
                    Assert.That(bgm.time,Is.GreaterThan(23f));
                }
                finally { AudioRenderer.Stop(); Time.captureFramerate=rate; AudioListener.volume=volume; }
            }
        }

        [UnityTest] public IEnumerator NativeRecordCrowdedMusicWeaponAndHitFeedback()
        {
            if (Application.isBatchMode) Assert.Ignore("Requires Unity audio rendering and the Game view.");
            var captureLabel = System.Environment.GetCommandLineArgs().FirstOrDefault(arg => arg == "--mix-before" || arg == "--mix-after");
            var folder = captureLabel == null ? null : Path.Combine("Reports/CombatMix_20261112", captureLabel == "--mix-before" ? "Before" : "After");
            if (System.Environment.GetCommandLineArgs().Contains("--mix-r9")) folder="Reports/R9/Audio";
            if (System.Environment.GetCommandLineArgs().Contains("--encounter-review")) folder=Review;
            if (folder != null) Directory.CreateDirectory(folder);
            SelectFixture(2);
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            controller.DismissStageIntro();
            controller.enabled = false;
            var player = controller.PlayerHealth;
            var origin = (Vector2)player.transform.position;
            player.GetComponent<PlayerMotor>().enabled = false;
            var sword = player.GetComponent<MeleeArcWeapon>();
            sword.enabled = false;
            player.GetComponent<PlayerFacing>().SetFromMovement(Vector2.right);
            var enemies = Object.FindObjectsByType<EnemyActor>(FindObjectsSortMode.None);
            foreach (var enemy in enemies) enemy.enabled = false;
            var target = enemies.First(e => e.Behaviour == Joseon.Gameplay.Data.EnemyBehaviourType.InfantryContact);
            target.GetComponent<Rigidbody2D>().position = origin + Vector2.right;
            target.transform.position = origin + Vector2.right;
            target.Health.Initialize(CombatTeam.Enemy, 500);
            Physics2D.SyncTransforms();

            var music = controller.GetComponent<PrototypeAmbientAudio>();
            var bus = controller.GetComponent<CombatSoundBus>();
            bus.enabled = false; bus.enabled = true;
            var previousVolume = AudioListener.volume;
            var previousCaptureRate = Time.captureFramerate;
            var output = new System.Collections.Generic.List<float>(AudioSettings.outputSampleRate * 8);
            var audible = new System.Collections.Generic.List<string>();
            var visuals = new GameObject("QA overlapping effects");
            try
            {
                Time.captureFramerate = 60;
                AudioListener.volume = 1f;
                Assert.That(AudioRenderer.Start(), Is.True);
                var bgm = music.PlaybackSource;
                bgm.Stop(); bgm.time = 18f; bgm.Play();
                var speakerMode = AudioSettings.GetConfiguration().speakerMode;
                var recordingChannels = speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
                Assert.That(speakerMode, Is.EqualTo(AudioSpeakerMode.Stereo).Or.EqualTo(AudioSpeakerMode.Mono));
                var quietestMusic = bgm.volume;
                for (var frame = 0; frame < 210; frame++)
                {
                    if (frame == 48 || frame == 118)
                    {
                        foreach (var cue in new[] { CombatSoundCue.Sword, CombatSoundCue.Spear, CombatSoundCue.Bow, CombatSoundCue.Matchlock,
                            CombatSoundCue.Fire, CombatSoundCue.Wisp, CombatSoundCue.Explosion, CombatSoundCue.Aura, CombatSoundCue.Volley })
                            bus.TryPlay(cue, origin);
                        Assert.That(bgm.isPlaying, Is.True);
                        Assert.That(bus.ActiveVoiceCount, Is.GreaterThanOrEqualTo(6));
                        var oldHp = target.Health.CurrentHealth;
                        sword.Attack();
                        Assert.That(target.Health.CurrentHealth, Is.LessThan(oldHp));
                        foreach (var cue in new[] { CombatSoundCue.SwordImpact, CombatSoundCue.SpearImpact, CombatSoundCue.ArrowImpact, CombatSoundCue.MatchlockImpact })
                            if (controller.GetComponents<AudioSource>().Any(source => bus.OwnsSource(source) &&
                                source.isPlaying && source.clip != null && source.clip.name.StartsWith(cue.ToString() + "_")))
                                audible.Add(cue.ToString());
                            else if (cue != CombatSoundCue.SwordImpact && bus.TryPlay(cue, origin))
                                audible.Add(cue.ToString());
                    }
                    if (frame == 118)
                    {
                        AddArea(visuals, player.gameObject, origin, 2.3f, false);
                        AddArea(visuals, player.gameObject, origin + Vector2.left * .35f, 1.45f, true);
                        var arrow = new GameObject("QA incoming arrow").AddComponent<EnemyProjectile>();
                        arrow.transform.SetParent(visuals.transform);
                        arrow.Launch(origin + Vector2.up, Vector2.down, 15f, 30f, 1f, .06f, null);
                        var oldHp = player.CurrentHealth;
                        arrow.Advance(.04f);
                        Assert.That(player.CurrentHealth, Is.LessThan(oldHp));
                        Assert.That(controller.GetComponents<AudioSource>().Any(source => bus.OwnsSource(source) &&
                            source.isPlaying && source.clip != null && source.clip.name.StartsWith("PlayerArrowHit_")), Is.True);
                    }
                    yield return new WaitForEndOfFrame();
                    if (frame >= 118) quietestMusic = Mathf.Min(quietestMusic, bgm.volume);
                    if (frame == 120 && folder != null)
                    {
                        var screenshot = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(folder, "OverlappingEffects.png"), screenshot.EncodeToPNG());
                        Object.Destroy(screenshot);
                    }
                    var samples = AudioRenderer.GetSampleCountForCaptureFrame();
                    using var buffer = new NativeArray<float>(samples * recordingChannels, Allocator.Temp);
                    Assert.That(AudioRenderer.Render(buffer), Is.True);
                    foreach (var sample in buffer) output.Add(sample);
                }
                Assert.That(output.Count, Is.GreaterThan(AudioSettings.outputSampleRate * recordingChannels * 3));
                var peak = output.Max(Mathf.Abs);
                Assert.That(peak, Is.InRange(.01f, .98f));
                if (folder != null)
                {
                    WritePcm(Path.Combine(folder, "CombatMix.wav"), output, AudioSettings.outputSampleRate, recordingChannels);
                    File.WriteAllText(Path.Combine(folder, "Capture.txt"),
                        $"Peak={peak:F4}\nImpacts={string.Join(",", audible)}\nQuietestMusicGain={quietestMusic:F4}\nFinalMusicGain={bgm.volume:F4}\n");
                }
                if (captureLabel != "--mix-before")
                {
                    Assert.That(audible.Distinct().Count(), Is.EqualTo(4), "All four impact cues remain available during voice saturation.");
                    Assert.That(quietestMusic, Is.EqualTo(PrototypeAmbientAudio.MusicVolume * .82f).Within(.01f));
                    Assert.That(bgm.volume, Is.EqualTo(PrototypeAmbientAudio.MusicVolume).Within(.001f));
                    Assert.That(bgm.isPlaying, Is.True);
                }
            }
            finally
            {
                AudioRenderer.Stop();
                Time.captureFramerate = previousCaptureRate;
                AudioListener.volume = previousVolume;
                Object.Destroy(visuals);
            }
        }

        private static void AddArea(GameObject parent, GameObject owner, Vector2 center, float radius, bool explosive)
        {
            var area = new GameObject(explosive ? "QA blast" : "QA poison").AddComponent<TimedWeaponArea>();
            area.transform.SetParent(parent.transform);
            area.Launch(owner, center, center, radius, 0f, 1f, 1f, 0f, explosive, Color.white,
                explosive ? "weapon.explosive" : "weapon.fire.evolved", null);
            area.Advance(.02f);
        }

        private static void WritePcm(string path, System.Collections.Generic.List<float> samples, int rate, int channels)
        {
            using var writer = new BinaryWriter(File.Create(path));
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + samples.Count * 2);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16);
            writer.Write((short)1); writer.Write((short)channels); writer.Write(rate); writer.Write(rate * channels * 2);
            writer.Write((short)(channels * 2)); writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(samples.Count * 2);
            foreach (var sample in samples) writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue));
        }

        [UnityTest] public IEnumerator NativeAudioClockTransitionsFromIntroAndKeepsBodyLoopingWhilePaused()
        {
            if (Application.isBatchMode) Assert.Ignore("Requires a native audio device/DSP clock; exercised separately without batchmode.");
            SelectFixture(27);
            yield return SceneManager.LoadSceneAsync("Sandbox_Combat"); yield return null;
            var controller = Object.FindFirstObjectByType<CombatPrototypeController>();
            var music = controller.GetComponent<PrototypeAmbientAudio>();
            music.enabled = false;
            var intro = AudioClip.Create("QA short intro", 4410, 2, 44100, false);
            var body = AudioClip.Create("QA short cyclic body", 8820, 2, 44100, false);
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(PrototypeAmbientAudio).GetField("intro", flags).SetValue(music, intro);
            typeof(PrototypeAmbientAudio).GetField("loop", flags).SetValue(music, body);
            music.IntroSource.clip = intro; music.PlaybackSource.clip = body;
            try
            {
                controller.DismissStageIntro(); controller.SetPaused(true); music.enabled = true;
                var startDsp = AudioSettings.dspTime;
                yield return new WaitForSecondsRealtime(.9f);
                Assert.That(AudioSettings.dspTime, Is.GreaterThan(startDsp + .5));
                Assert.That(music.IntroSource.isPlaying, Is.False);
                Assert.That(music.PlaybackSource.isPlaying, Is.True, "Loop must start after the intro and continue over multiple wraps at timeScale=0.");
                music.enabled = false; Assert.That(music.PlaybackSource.isPlaying, Is.False);
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(music.PlaybackSource.isPlaying, Is.False, "A stopped schedule must not resume later.");
            }
            finally
            {
                music.enabled = false; music.IntroSource.clip = null; music.PlaybackSource.clip = null;
                Object.Destroy(intro); Object.Destroy(body);
            }
        }
    }
}
