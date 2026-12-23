using System;
using System.Collections.Generic;
using Joseon.Gameplay.Persistence;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    // UI-only crop using the very same silhouette runs as the live character.
    // The source PNGs can be opaque sheets: never draw their raw rectangle in a card.
    public static class PlayerPortraitCatalog
    {
        [Serializable] private sealed class Mask { public string[] names; public int[] runOffsets, runs; }
        private static readonly Dictionary<(Sprite, CosmeticSkinProfile, CosmeticSkinProfile), Sprite> cache = new Dictionary<(Sprite, CosmeticSkinProfile, CosmeticSkinProfile), Sprite>();
        public static Sprite Get(int index, ProfileSaveData profile = null)
        {
            var group = "character." + new[] { "sword", "spear", "bow", "matchlock" }[index];
            var weapon = TemporaryCharacterCatalog.Get(index).StartingWeaponId;
            return Get(PlayerAnimationCatalog.FrontPortrait(index), group, group, weapon, profile);
        }
        public static Sprite Hero(ProfileSaveData profile = null) => Get(MountedAnimationCatalog.GetResource("MountedMotion/Mounted_YiSeongGye_v4").Walk[0][0],
            "character.yiseonggye", "character.yiseonggye.mounted", "weapon.sword.long", profile);

        private static Sprite Get(Sprite frame, string group, string context, string weaponId, ProfileSaveData selections)
        {
            if (frame == null) return null;
            var library = CosmeticSkinLibrary.Load();
            var body = library?.Selected(selections, group)?.ForTemplate(context);
            var weapon = library?.Selected(selections, weaponId)?.ForTemplate(weaponId);
            return Create(frame, body, weapon, context.EndsWith(".mounted", StringComparison.Ordinal) ? "Mounted rider" : "Player Motion Silhouette");
        }

        public static Sprite Create(Sprite frame, CosmeticSkinProfile body, CosmeticSkinProfile weapon, string rendererName = "Player Motion Silhouette")
        {
            var key = (frame, body, weapon);
            if (cache.TryGetValue(key, out var sprite)) return sprite;
            if (cache.Count >= 16) Clear();
            var root = frame.texture.name.StartsWith("Mounted_", StringComparison.Ordinal) ? "MountedMotion/" : "PlayerMotion/";
            var text = Resources.Load<TextAsset>(root + frame.texture.name + "_Metrics");
            if (text == null) return frame;
            var metrics = JsonUtility.FromJson<Mask>(text.text); var index = Array.IndexOf(metrics.names, frame.name);
            if (index < 0) return frame;
            var bodyMapping = body?.MappingFor(frame.texture); var weaponMapping = weapon?.MappingFor(frame.texture);
            var bodyTint = body == null ? Color.white : body.ColorForRenderer(rendererName);
            var weaponTint = weapon == null ? Color.white : weapon.ColorForRenderer(rendererName);
            Texture2D composite = null;
            try
            {
                var source = frame.texture;
                if (bodyMapping != null || weaponMapping != null || bodyTint != Color.white || weaponTint != Color.white)
                    source = composite = CosmeticAtlasComposer.Compose(source, bodyMapping?.replacement, weaponMapping?.replacement,
                        weaponMapping?.overlayMask, bodyTint, weaponTint, bodyMapping?.overlayMask);
                var pixels = CosmeticAtlasComposer.ReadPixels(source);
                var width = Mathf.RoundToInt(frame.rect.width); var height = Mathf.RoundToInt(frame.rect.height);
                var output = new Color32[width*height];
                for (var i = metrics.runOffsets[index]; i < metrics.runOffsets[index+1]; i += 3)
                {
                    var y = metrics.runs[i]; if (y < 0 || y >= height) continue;
                    for (var x = Mathf.Max(0, metrics.runs[i+1]); x < Mathf.Min(width, metrics.runs[i+2]); x++)
                        output[y*width+x] = pixels[(Mathf.RoundToInt(frame.rect.y)+y)*source.width+Mathf.RoundToInt(frame.rect.x)+x];
                }
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) {
                    name = "Player portrait " + frame.name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                texture.SetPixels32(output); texture.Apply();
                sprite = Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one*.5f, height, 0, SpriteMeshType.FullRect);
                sprite.name = texture.name; sprite.hideFlags = HideFlags.DontSave; cache[key] = sprite; return sprite;
            }
            finally { if (composite != null) Release(composite); }
        }

        public static void Clear()
        { foreach (var sprite in cache.Values) if (sprite != null) { Release(sprite.texture); Release(sprite); } cache.Clear(); }
        private static void Release(UnityEngine.Object value)
        { if (Application.isPlaying) UnityEngine.Object.Destroy(value); else UnityEngine.Object.DestroyImmediate(value); }
    }
}
