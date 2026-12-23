using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    // Dedicated, scene-owned music sources; never share voices with combat/cinematics.
    [DisallowMultipleComponent]
    public sealed class PrototypeAmbientAudio : MonoBehaviour
    {
        private AudioSource source;
        private AudioSource introSource;
        private AudioClip loop;
        private AudioClip intro;
        private bool ownsLoop;
        private bool isCombat;
        private bool stageConfigured;
        private CombatSoundBus combatSounds;
        private float musicGain = 1f;
        public const string CombatMusicResource = StageMusicCatalog.DefaultLoop;
        public const float MusicVolume = .22f;
        public const double ScheduleLeadSeconds = .25;
        public bool HasLoop => source != null && source.loop && loop != null;
        public AudioClip CurrentClip => loop;
        public AudioSource PlaybackSource => source;
        public AudioClip IntroClip => intro;
        public AudioSource IntroSource => introSource;
        public StageMusicTheme Theme { get; private set; }
        public string CurrentResource { get; private set; }
        public double ScheduledLoopStartDsp { get; private set; }
        public bool UsesCombatMusic => loop != null && !ownsLoop;

        private void Awake()
        {
            if (source != null) return;
            EntryTiming.Mark("music-awake.begin");
            source = CreateSource(true);
            isCombat = GetComponent<CombatPrototypeController>() != null;
            loop = isCombat ? Resources.Load<AudioClip>(CombatMusicResource) : null;
            CurrentResource = isCombat ? CombatMusicResource : string.Empty;
            ownsLoop = loop == null;
            if (ownsLoop) loop = CreateLoop();
            EntryTiming.Mark("music-awake.end");
            source.clip = loop;
        }

        private void Start()
        {
            if (isCombat) combatSounds = GetComponent<CombatSoundBus>();
        }

        // Called only after the controller resolves campaign/balance-test stage data in Start.
        // Awake must not guess from an old inspector stage or play a burst of the default BGM.
        public void ConfigureForStage(Joseon.Gameplay.Data.StageEnvironmentData environment, bool isNaval)
        {
            if (source == null) Awake();
            var theme = StageMusicCatalog.Resolve(environment, isNaval);
            if (stageConfigured && Theme == theme) return;
            StopPlayback();
            ReleaseOwnedLoop();
            Theme = theme;
            CurrentResource = StageMusicCatalog.LoopResource(theme);
            loop = Resources.Load<AudioClip>(CurrentResource);
            intro = theme == StageMusicTheme.Default ? null : Resources.Load<AudioClip>(StageMusicCatalog.IntroResource(theme));
            if (loop == null)
            {
                Debug.LogWarning("Stage music missing; using the original combat track: " + CurrentResource, this);
                CurrentResource = CombatMusicResource;
                loop = Resources.Load<AudioClip>(CurrentResource);
                intro = null;
                Theme = StageMusicTheme.Default;
            }
            ownsLoop = loop == null;
            if (ownsLoop) loop = CreateLoop();
            source.clip = loop;
            if (intro != null && introSource == null) introSource = CreateSource(false);
            if (introSource != null) introSource.clip = intro;
            stageConfigured = true;
            if (isActiveAndEnabled && Application.isPlaying) StartPlayback();
        }

        private AudioSource CreateSource(bool looping)
        {
            var voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.loop = looping;
            voice.spatialBlend = 0f;
            voice.volume = LocalOptions.Music * .1f * MusicVolume * musicGain;
            return voice;
        }

        private void StartPlayback()
        {
            if (source == null || source.clip == null) return;
            StopPlayback();
            if (intro == null || introSource == null) { source.Play(); return; }
            // DSP scheduling is independent of timeScale, and joins at exact clip sample duration.
            var start = AudioSettings.dspTime + ScheduleLeadSeconds;
            ScheduledLoopStartDsp = start + intro.samples / (double)intro.frequency;
            introSource.PlayScheduled(start);
            introSource.SetScheduledEndTime(ScheduledLoopStartDsp);
            source.PlayScheduled(ScheduledLoopStartDsp);
        }

        private void StopPlayback()
        {
            if (source != null) source.Stop();
            if (introSource != null) introSource.Stop();
            ScheduledLoopStartDsp = 0;
        }

        private void OnEnable() { if (!isCombat || stageConfigured) StartPlayback(); }
        private void Update()
        {
            if (combatSounds == null) return;
            var target = Mathf.Min(combatSounds.BossMusicGain,combatSounds.IsPlayerFeedbackActive ? .82f : 1f);
            var gain = Mathf.MoveTowards(musicGain, target, Time.unscaledDeltaTime * (target < musicGain ? 6f : 1.1f));
            if (gain != musicGain) SetGain(gain);
        }

        private void SetGain(float gain)
        {
            musicGain = gain;
            if (source != null) source.volume = LocalOptions.Music * .1f * MusicVolume * gain;
            if (introSource != null) introSource.volume = LocalOptions.Music * .1f * MusicVolume * gain;
        }

        private void OnDisable()
        {
            StopPlayback();
            SetGain(1f);
        }

        private void OnDestroy()
        {
            StopPlayback();
            ReleaseOwnedLoop();
        }

        private void ReleaseOwnedLoop()
        {
            // Imported resources are shared across scenes; only destroy locally synthesized audio.
            if (ownsLoop && loop != null)
            {
                if (Application.isPlaying) Destroy(loop); else DestroyImmediate(loop);
            }
            ownsLoop = false;
        }

        private static AudioClip CreateLoop()
        {
            const int sampleRate = 22050;
            const float beatDuration = 0.5f;
            var notes = new[] { 62, -1, 69, 67, 64, -1, 67, 69, 71, 69, 67, -1, 64, 67, 62, -1 };
            var bassNotes = new[] { 38, 43, 45, 38 };
            var samples = new float[(int)(sampleRate * notes.Length * beatDuration)];
            for (var i = 0; i < samples.Length; i++)
            {
                var time = i / (float)sampleRate;
                var beat = Mathf.Min(notes.Length - 1, (int)(time / beatDuration));
                var local = time - beat * beatDuration;
                var envelope = Mathf.Min(1f, local / 0.012f) * Mathf.Exp(-local * 9f) *
                               Mathf.Clamp01((beatDuration - local) / 0.04f);
                var frequency = notes[beat] < 0 ? 0f : 440f * Mathf.Pow(2f, (notes[beat] - 69) / 12f);
                var melody = frequency == 0f ? 0f :
                    (Mathf.Sin(2f * Mathf.PI * frequency * local) +
                     0.25f * Mathf.Sin(4f * Mathf.PI * frequency * local)) * envelope * 0.12f;
                var bar = beat / 4;
                var barTime = time - bar * 4f * beatDuration;
                var bassFrequency = 440f * Mathf.Pow(2f, (bassNotes[bar] - 69) / 12f);
                var bassEnvelope = Mathf.Sin(Mathf.PI * barTime / (4f * beatDuration));
                samples[i] = melody + Mathf.Sin(2f * Mathf.PI * bassFrequency * barTime) * bassEnvelope * 0.045f;
            }
            var clip = AudioClip.Create("Temporary Original Ambient Loop", samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
