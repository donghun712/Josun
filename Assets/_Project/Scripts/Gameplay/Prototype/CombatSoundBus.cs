using System;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public enum CombatSoundCue
    {
        Sword, Spear, Bow, Matchlock, Wisp, Fire, Throw, Explosion, Aura,
        ShieldBreak, ShieldReady, Cannon, Volley, WoodImpact, Splash,
        EnemyHit, EnemyDefeat, PlayerHit, Experience, Pickup, Chest,
        Evolution, MiniBoss, MainBoss, Clear, Failure,
        SwordImpact, SpearImpact, ArrowImpact, MatchlockImpact, PlayerArrowHit, ColdDamage
    }

    // CC0 material foley, designed into short combat cues. The original generator is
    // retained only as a missing-asset fallback. Variants never use gameplay randomness.
    [DisallowMultipleComponent]
    public sealed class CombatSoundBus : MonoBehaviour
    {
        public const int VoiceCapacity = 12;
        private const int CriticalVoiceReserve = 3;
        private const int ImpactVoiceReserve = 2;
        public static CombatSoundBus Current { get; private set; }
        private readonly AudioSource[] voices = new AudioSource[VoiceCapacity];
        private readonly float[] ends = new float[VoiceCapacity];
        private readonly int[] priorities = new int[VoiceCapacity];
        private readonly float[] nextCue = new float[Enum.GetValues(typeof(CombatSoundCue)).Length];
        private readonly AudioClip[] clips = new AudioClip[Enum.GetValues(typeof(CombatSoundCue)).Length];
        private readonly AudioClip[] alternateClips = new AudioClip[Enum.GetValues(typeof(CombatSoundCue)).Length];
        private readonly bool[] ownsClip = new bool[Enum.GetValues(typeof(CombatSoundCue)).Length];
        private readonly int[] cuePlays = new int[Enum.GetValues(typeof(CombatSoundCue)).Length];
        private Camera listener;
        private bool paused;
        private float playerFeedbackUntil;
        private double bossStart=-10;
        private bool mainEntrance;
        internal float BossMusicGain
        {
            get
            {
                float age=(float)(AudioSettings.dspTime-bossStart);
                float hold=mainEntrance?.42f:.29f;
                float duration=mainEntrance?1.30f:1.05f;
                if(age<0 || age>=duration) return 1;
                float release=Mathf.SmoothStep(0,1,Mathf.InverseLerp(hold,duration,age));
                return Mathf.Lerp(mainEntrance?.62f:.76f,1,release);
            }
        }
        public int PlayedCount { get; private set; }
        public int SuppressedCount { get; private set; }
        public bool IsCombatPaused => paused;
        internal bool IsPlayerFeedbackActive => isActiveAndEnabled && Time.unscaledTime < playerFeedbackUntil;
        public AudioClip Clip(CombatSoundCue cue) => clips[(int)cue];
        public bool OwnsSource(AudioSource source) => source != null && Array.IndexOf(voices, source) >= 0;
        public int ActiveVoiceCount
        { get { var count = 0; foreach (var end in ends) if (end > Time.unscaledTime) count++; return count; } }
        public static CombatSoundBus Ensure(GameObject owner)
        { var bus = owner.GetComponent<CombatSoundBus>(); return bus != null ? bus : owner.AddComponent<CombatSoundBus>(); }
        public static bool Emit(CombatSoundCue cue, Vector3 position, bool allowPaused = false)
            => Current != null && Current.TryPlay(cue, position, allowPaused);
        private void Awake()
        {
            Current = this;
            for (var i = 0; i < voices.Length; i++)
            { voices[i] = gameObject.AddComponent<AudioSource>(); voices[i].playOnAwake = false; voices[i].spatialBlend = 0; }
            EntryTiming.Mark("sound-bank.begin");
            listener = Camera.main;
            for (var i = 0; i < clips.Length; i++)
            {
                clips[i] = QualityAudioCatalog.Load((CombatSoundCue)i);
                alternateClips[i] = QualityAudioCatalog.Load((CombatSoundCue)i, 1);
                ownsClip[i] = clips[i] == null;
                if (ownsClip[i]) clips[i] = Synthesize((CombatSoundCue)i);
                if (i==clips.Length-1) EntryTiming.Mark("sound-bank.last");
            }
        }
        private static bool IsWeaponImpact(CombatSoundCue cue)
            => cue is CombatSoundCue.SwordImpact or CombatSoundCue.SpearImpact or CombatSoundCue.ArrowImpact or CombatSoundCue.MatchlockImpact;

        private static bool IsPlayerFeedback(CombatSoundCue cue)
            => cue is CombatSoundCue.PlayerHit or CombatSoundCue.PlayerArrowHit or CombatSoundCue.ColdDamage or CombatSoundCue.ShieldBreak;

        public static int Priority(CombatSoundCue cue) =>
            IsPlayerFeedback(cue) || cue is CombatSoundCue.Evolution or CombatSoundCue.MiniBoss or CombatSoundCue.MainBoss or
                CombatSoundCue.Clear or CombatSoundCue.Failure ? 3 :
            IsWeaponImpact(cue) || cue is CombatSoundCue.Chest or CombatSoundCue.ShieldReady ? 2 :
            cue is CombatSoundCue.EnemyHit or CombatSoundCue.EnemyDefeat or CombatSoundCue.Experience ? 0 : 1;
        public static float Cooldown(CombatSoundCue cue) => cue switch
        {
            CombatSoundCue.EnemyHit => .08f, CombatSoundCue.EnemyDefeat or CombatSoundCue.Experience => .10f,
            CombatSoundCue.SwordImpact or CombatSoundCue.SpearImpact or CombatSoundCue.ArrowImpact or CombatSoundCue.MatchlockImpact => .10f,
            CombatSoundCue.ColdDamage => .45f,
            CombatSoundCue.Fire or CombatSoundCue.Aura or CombatSoundCue.Wisp => .4f,
            CombatSoundCue.Explosion or CombatSoundCue.Cannon or CombatSoundCue.Volley or CombatSoundCue.WoodImpact or CombatSoundCue.Splash => .12f,
            _ => .06f
        };
        public bool TryPlay(CombatSoundCue cue, Vector3 position, bool allowPaused = false)
        {
            var now = Time.unscaledTime; var key = (int)cue; var priority = Priority(cue);
            if (!isActiveAndEnabled || Time.timeScale <= 0 && !allowPaused || now < nextCue[key])
            { SuppressedCount++; return false; }
            if (listener == null) listener = Camera.main;
            var distance = listener == null ? 0 : Vector2.Distance(position, listener.transform.position);
            var impact = IsWeaponImpact(cue);
            var spatial = impact || priority < 2;
            if (spatial && distance > 22f) { SuppressedCount++; return false; }
            // Keep headroom for confirmed contacts and reserve the first three voices for critical cues.
            var first = priority == 3 ? 0 : CriticalVoiceReserve;
            var limit = priority < 2 ? VoiceCapacity - ImpactVoiceReserve : VoiceCapacity;
            var chosen = -1;
            for (var i = first; i < limit; i++) if (ends[i] <= now) { chosen = i; break; }
            if (chosen < 0) for (var i = first; i < limit; i++)
                if (priorities[i] < priority && (chosen < 0 || ends[i] < ends[chosen])) chosen = i;
            if (chosen < 0) { SuppressedCount++; return false; }
            nextCue[key] = now + Cooldown(cue);
            var voice = voices[chosen]; voice.Stop();
            voice.clip = (++cuePlays[key] % 2 == 0 && alternateClips[key] != null) ? alternateClips[key] : clips[key]; voice.pitch = 1;
            voice.panStereo = listener == null || priority == 3 ? 0 : Mathf.Clamp((position.x - listener.transform.position.x) / 12f, -.65f, .65f);
            var playerFeedback = IsPlayerFeedback(cue);
            var gain = impact ? .20f : playerFeedback ? .30f : priority == 3 ? .24f : priority == 0 ? .055f : .13f;
            voice.volume = LocalOptions.Effects * .1f * gain * (spatial ? Mathf.Lerp(1, .12f, Mathf.Clamp01(distance / 22f)) : 1f);
            if (playerFeedback && voice.volume > 0) playerFeedbackUntil = now + .16f;
            if (voice.volume>0 && (cue==CombatSoundCue.MainBoss || cue==CombatSoundCue.MiniBoss))
            {
                bossStart=AudioSettings.dspTime;
                mainEntrance=cue==CombatSoundCue.MainBoss;
            }
            ends[chosen] = now + voice.clip.length; priorities[chosen] = priority;
            voice.Play(); PlayedCount++; return true;
        }
        private void Update()
        {
            var shouldPause = Time.timeScale <= 0;
            if (shouldPause != paused)
            {
                for (var i = 0; i < voices.Length; i++) if (priorities[i] < 3)
                {
                    if (shouldPause) { if (ends[i] > Time.unscaledTime) voices[i].Pause(); else ends[i] = 0; }
                    else voices[i].UnPause();
                }
                paused = shouldPause;
            }
            if (paused) for (var i = 0; i < ends.Length; i++) if (ends[i] > 0 && priorities[i] < 3) ends[i] += Time.unscaledDeltaTime;
        }
        private void OnDisable()
        {
            foreach (var voice in voices) if (voice != null) voice.Stop();
            Array.Clear(ends, 0, ends.Length);
            playerFeedbackUntil = 0f;
            bossStart=-10;
            paused = false;
        }
        private void OnDestroy()
        {
            if (Current == this) Current = null;
            for (var i = 0; i < clips.Length; i++) if (ownsClip[i] && clips[i] != null)
            { if (Application.isPlaying) Destroy(clips[i]); else DestroyImmediate(clips[i]); }
        }
        public static AudioClip Synthesize(CombatSoundCue cue)
        {
            const int rate = 22050;
            var resonant = cue is CombatSoundCue.Evolution or CombatSoundCue.Chest or CombatSoundCue.ShieldReady or CombatSoundCue.Clear;
            var warning = cue is CombatSoundCue.MiniBoss or CombatSoundCue.MainBoss or CombatSoundCue.Failure;
            var heavy = cue is CombatSoundCue.Cannon or CombatSoundCue.Explosion or CombatSoundCue.Matchlock or CombatSoundCue.WoodImpact;
            var duration = resonant ? .65f : warning ? .70f : heavy ? .34f : cue == CombatSoundCue.Fire ? .30f : .16f;
            var samples = new float[Mathf.CeilToInt(duration * rate)];
            uint seed = 0x9E3779B9u + (uint)cue * 7919u; float low = 0, previous = 0;
            var frequency = cue switch
            {
                CombatSoundCue.Sword => 960f, CombatSoundCue.Spear => 620f, CombatSoundCue.Bow or CombatSoundCue.Volley => 170f,
                CombatSoundCue.Matchlock => 95f, CombatSoundCue.Cannon => 49f, CombatSoundCue.Explosion => 65f,
                CombatSoundCue.PlayerHit => 130f, CombatSoundCue.Experience => 880f, CombatSoundCue.Pickup => 690f,
                CombatSoundCue.ShieldBreak => 540f, CombatSoundCue.Wisp => 470f, CombatSoundCue.Aura => 220f,
                CombatSoundCue.Splash => 320f, CombatSoundCue.WoodImpact => 110f, _ => 330f
            };
            for (var i = 0; i < samples.Length; i++)
            {
                var t = i / (float)rate; var phase = t / duration;
                seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                var noise = (seed & 65535) / 32767.5f - 1;
                low += .10f * (noise - low); var high = noise - previous; previous = noise;
                var attack = Mathf.Clamp01(t / .004f); var tail = Mathf.Clamp01((duration - t) / .018f); float sample;
                if (resonant)
                {
                    var root = cue == CombatSoundCue.ShieldReady ? 550f : cue == CombatSoundCue.Chest ? 440f : 330f; sample = 0;
                    for (var note = 0; note < 3; note++)
                    {
                        var local = t - note * .075f; if (local < 0) continue;
                        var f = root * Mathf.Pow(2, note * (cue == CombatSoundCue.Clear ? 4 : 5) / 12f);
                        sample += (Mathf.Sin(local * f * 2 * Mathf.PI) + .3f * Mathf.Sin(local * f * 5.41f * Mathf.PI)) * Mathf.Exp(-local * 8f) * .20f;
                    }
                }
                else if (warning)
                {
                    var local = Mathf.Repeat(t, .22f); var f = cue == CombatSoundCue.MainBoss ? 65f : cue == CombatSoundCue.MiniBoss ? 82f : 110f;
                    sample = (Mathf.Sin(2 * Mathf.PI * (f * local + 40f * local * local)) * .55f + low * .7f) * Mathf.Exp(-local * 13f) * (1 - phase);
                }
                else if (heavy) sample = (low * 1.25f + high * Mathf.Exp(-t * 70f) * .28f + Mathf.Sin(2 * Mathf.PI * frequency * t * (1 - .35f * phase)) * .45f) * Mathf.Exp(-t * 12f);
                else if (cue is CombatSoundCue.Bow or CombatSoundCue.Volley) sample = (Mathf.Sin(2 * Mathf.PI * frequency * t) * .48f + Mathf.Sin(2 * Mathf.PI * frequency * 2.03f * t) * .2f + high * .12f) * Mathf.Exp(-t * 24f);
                else if (cue is CombatSoundCue.Sword or CombatSoundCue.Spear or CombatSoundCue.Throw) sample = (high * .35f + low * .7f + Mathf.Sin(2 * Mathf.PI * frequency * t) * .10f) * Mathf.Sin(Mathf.PI * phase) * Mathf.Exp(-phase * 2f);
                else if (cue is CombatSoundCue.Fire or CombatSoundCue.Splash) sample = (low * 1.4f + high * .12f) * Mathf.Sin(Mathf.PI * phase) * .8f;
                else sample = (Mathf.Sin(2 * Mathf.PI * frequency * t * (1 + .2f * phase)) * .38f + noise * .08f) * Mathf.Exp(-t * 25f);
                samples[i] = Mathf.Clamp(sample * attack * tail, -.85f, .85f);
            }
            var clip = AudioClip.Create("Original synthesized " + cue, samples.Length, 1, rate, false); clip.SetData(samples, 0); return clip;
        }
    }
}
