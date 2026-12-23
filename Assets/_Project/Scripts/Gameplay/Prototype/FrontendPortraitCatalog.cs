using System;
using System.Collections.Generic;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    // Menu illustrations have their own sources. Combat atlases/masks remain the skin fallback.
    public static class FrontendPortraitCatalog
    {
        public const string Root = "Frontend/Portraits/";
        private static readonly string[] characters = { "Sword_v1", "Spear_v1", "Bow_v1", "Rifle_v1" };
        private static readonly string[] groups = { "character.sword", "character.spear", "character.bow", "character.matchlock" };
        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private static Dictionary<string, Rect> bounds;
        [Serializable] private sealed class BoundsEntry { public string name; public float x, y, width, height; }
        [Serializable] private sealed class BoundsList { public BoundsEntry[] entries; }

        public static Texture2D Character(int index, ProfileSaveData profile = null)
        {
            if (index < 0 || index >= characters.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return UsesDefault(groups[index], profile) && UsesDefault(TemporaryCharacterCatalog.Get(index).StartingWeaponId, profile) ? Load(characters[index]) : null;
        }
        public static Texture2D Hero(ProfileSaveData profile = null) => UsesDefault("character.yiseonggye", profile) && UsesDefault("weapon.sword.long", profile) ? Load("YiSeongGye_Mounted_v1") : null;
        public static Texture2D Panokseon(ProfileSaveData profile = null) => UsesDefault("character.yisunsin", profile) ? Load("Panokseon_Side_v1") : null;
        private static bool UsesDefault(string group, ProfileSaveData profile)
        {
            // With no saved selection the library always resolves the group's default.
            // Its full set of motion sheets is not needed to display the menu illustration.
            if (string.IsNullOrEmpty(profile?.GetSelectedSkin(group))) return true;
            return CosmeticSkinLibrary.Load()?.Selected(profile, group)?.IsDefault != false;
        }
        private static Texture2D Load(string name)
        {
            if (!textures.TryGetValue(name, out var texture)) { texture = Resources.Load<Texture2D>(Root + name); textures[name] = texture; }
            return texture;
        }
        public static Rect Source(string name)
        {
            if (bounds == null)
            {
                bounds = new Dictionary<string, Rect>();
                var asset = Resources.Load<TextAsset>(Root + "Bounds");
                if (asset != null) foreach (var entry in JsonUtility.FromJson<BoundsList>(asset.text).entries)
                    bounds[entry.name] = new Rect(entry.x, entry.y, entry.width, entry.height);
            }
            return bounds.TryGetValue(name, out var source) ? source : new Rect(0, 0, 1, 1);
        }
        private static Material uniform;
        private static void Draw(Rect area, Texture2D texture, bool card = false, int role = 0)
        {
            var source = Source(texture.name + (card ? "_Card" : ""));
            var aspect = texture.width * source.width / (texture.height * source.height);
            var width = Mathf.Min(area.width, area.height * aspect); var height = width / aspect;
            var target = new Rect(area.center.x - width * .5f, area.center.y - height * .5f, width, height);
            if (role == 0) GUI.DrawTextureWithTexCoords(target, texture, source, true);
            else if (Event.current.type == EventType.Repaint)
            {
                if (uniform == null) uniform = new Material(Resources.Load<Shader>("ProductionArt/PortraitUniform")) { hideFlags = HideFlags.DontSave };
                uniform.SetFloat("_UniformRole",role);
                uniform.SetColor("_Tint",GUI.color);
                Graphics.DrawTexture(target,texture,source,0,0,0,0,Color.white,uniform);
            }
        }
        public static void DrawCharacter(Rect area, int index, ProfileSaveData profile, bool card = false)
        {
            var texture = Character(index, profile);
            if (texture != null) Draw(area, texture, card, index); else FrontendTheme.Sprite(area, PlayerPortraitCatalog.Get(index, profile));
        }
        public static void DrawHero(Rect area, ProfileSaveData profile)
        {
            var texture = Hero(profile);
            if (texture != null) Draw(area, texture); else FrontendTheme.Sprite(area, PlayerPortraitCatalog.Hero(profile));
        }
        public static void DrawPanokseon(Rect area, ProfileSaveData profile)
        {
            var texture = Panokseon(profile);
            if (texture != null) { Draw(area, texture); return; }
            // A selected custom hull still uses the side view and its actual replacement/tint.
            var frame = NavalArtCatalog.Hull(false, 1);
            if (frame == null) return;
            var skin = CosmeticSkinLibrary.Load()?.Selected(profile, "character.yisunsin")?.ForTemplate("character.yisunsin.panok");
            var image = skin?.ReplacementFor(frame.texture) ?? frame.texture;
            var previous = GUI.color; GUI.color *= skin == null ? Color.white : skin.ColorForRenderer("Ship hull");
            var source = frame.rect; var scale = Mathf.Min(area.width / source.width, area.height / source.height);
            GUI.DrawTextureWithTexCoords(new Rect(area.center.x - source.width * scale * .5f, area.center.y - source.height * scale * .5f, source.width * scale, source.height * scale), image,
                new Rect(source.x / image.width, source.y / image.height, source.width / image.width, source.height / image.height), true);
            GUI.color = previous;
        }
        public static bool DrawForTemplate(Rect area, string template, ProfileSaveData profile)
        {
            var character = Array.IndexOf(groups, template);
            if (character >= 0) { DrawCharacter(area, character, profile); return true; }
            if (template == "character.yiseonggye.mounted") { DrawHero(area, profile); return true; }
            if (template == "character.yisunsin.panok") { DrawPanokseon(area, profile); return true; }
            return false;
        }
    }
}
