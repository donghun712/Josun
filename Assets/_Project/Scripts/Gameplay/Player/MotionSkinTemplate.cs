using System;
using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    public enum MotionTemplateKind { Character, MountedCharacter, Ship, Enemy, Weapon }
    public enum CosmeticMotionState { Idle, Walk, Attack, Effect }

    [Serializable] public sealed class CosmeticFrameTemplate
    {
        public string name;
        public Texture2D texture;
        public Rect rect;
        public Vector2 pivotPixels;
        public float pixelsPerUnit;
        public float normalizedTime;
        public float bodyHeightPixels;
        public bool hasWeaponSocket;
        public Vector2 weaponGripPixels, weaponForward;
        public float weaponLengthPixels;
        public Sprite CreateSprite() => Sprite.Create(texture, rect, pivotPixels / rect.size, pixelsPerUnit, 0, SpriteMeshType.FullRect);
    }

    [Serializable] public sealed class CosmeticMotionClip
    {
        public string id;
        public CosmeticMotionState state;
        public string direction;
        public bool mirrorForLeft;
        public bool loop;
        public float previewSeconds;
        public string phaseLayout;
        public CosmeticFrameTemplate[] frames;
    }

    [Serializable] public sealed class CosmeticTextureSlot
    {
        public Texture2D source;
        public string runtimeTextureName;
        public string role;
    }

    [Serializable] public sealed class CosmeticEffectTrack
    {
        public string name;
        public string states;
        public string reuseRule;
    }

    [CreateAssetMenu(menuName = "Joseon/Cosmetics/Motion Template")]
    public sealed class MotionSkinTemplate : ScriptableObject
    {
        [SerializeField] private string id, displayName;
        [SerializeField] private MotionTemplateKind kind;
        [SerializeField] private string sharedMotionId, playbackDriver;
        [SerializeField] private string applicationNote;
        [SerializeField] private CosmeticMotionClip[] clips = Array.Empty<CosmeticMotionClip>();
        [SerializeField] private CosmeticTextureSlot[] textureSlots = Array.Empty<CosmeticTextureSlot>();
        [SerializeField] private string[] tintRendererPrefixes = Array.Empty<string>();
        [SerializeField] private CosmeticEffectTrack[] effectTracks = Array.Empty<CosmeticEffectTrack>();
        public string Id => id;
        public string DisplayName => displayName;
        public MotionTemplateKind Kind => kind;
        public string SharedMotionId => sharedMotionId;
        public string PlaybackDriver => playbackDriver;
        public string ApplicationNote => applicationNote;
        public IReadOnlyList<CosmeticMotionClip> Clips => clips;
        public IReadOnlyList<CosmeticTextureSlot> TextureSlots => textureSlots;
        public IReadOnlyList<string> TintRendererPrefixes => tintRendererPrefixes;
        public IReadOnlyList<CosmeticEffectTrack> EffectTracks => effectTracks;
        // Templates contain visual source geometry only. Combat remains in existing
        // weapon/motor/health components; no skin has gameplay statistics or hit shapes.
        public bool CosmeticOnly => true;
        public void Configure(string key, string label, MotionTemplateKind type, string shared, string driver,
            string note, CosmeticMotionClip[] sequences, CosmeticTextureSlot[] textures, string[] tintPrefixes, CosmeticEffectTrack[] effects = null)
        {
            id = key; displayName = label; kind = type; sharedMotionId = shared; playbackDriver = driver;
            applicationNote = note; clips = sequences; textureSlots = textures; tintRendererPrefixes = tintPrefixes;
            effectTracks = effects ?? Array.Empty<CosmeticEffectTrack>();
        }
        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(displayName) || string.IsNullOrWhiteSpace(playbackDriver))
                throw new InvalidOperationException("Incomplete cosmetic template identity.");
            var clipIds = new HashSet<string>();
            foreach (var clip in clips)
            {
                if (clip == null || !clipIds.Add(clip.id) || clip.previewSeconds <= 0 || clip.frames == null || clip.frames.Length == 0)
                    throw new InvalidOperationException("Invalid cosmetic clip in " + id);
                var previous = -1f;
                foreach (var f in clip.frames)
                {
                    if (f == null || f.texture == null || string.IsNullOrEmpty(f.name) || f.rect.width <= 0 || f.rect.height <= 0 || f.pixelsPerUnit <= 0 ||
                        f.rect.xMin < -.01f || f.rect.yMin < -.01f || f.rect.xMax > f.texture.width + .01f || f.rect.yMax > f.texture.height + .01f ||
                        f.normalizedTime < previous || f.normalizedTime < 0 || f.normalizedTime >= 1 ||
                        (f.hasWeaponSocket && (f.weaponForward.sqrMagnitude < .001f || f.weaponLengthPixels <= 0)))
                        throw new InvalidOperationException("Invalid visual frame in " + id + "/" + clip.id + ": " + f?.name +
                            " rect=" + f?.rect + " texture=" + f?.texture?.width + "x" + f?.texture?.height + " time=" + f?.normalizedTime +
                            " socket=" + f?.hasWeaponSocket + " length=" + f?.weaponLengthPixels + " forward=" + f?.weaponForward);
                    previous = f.normalizedTime;
                }
            }
            foreach (var slot in textureSlots)
                if (slot == null || slot.source == null || string.IsNullOrWhiteSpace(slot.runtimeTextureName))
                    throw new InvalidOperationException("Missing skin source texture in " + id);
        }
    }

}
