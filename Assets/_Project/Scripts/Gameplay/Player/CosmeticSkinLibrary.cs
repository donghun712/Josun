using System;
using System.Linq;
using Joseon.Gameplay.Persistence;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    public sealed class CosmeticSkinLibrary : ScriptableObject
    {
        public const string ResourcePath = "Cosmetics/Library";
        [SerializeField] private CosmeticSkinDefinition[] skins = Array.Empty<CosmeticSkinDefinition>();
        public CosmeticSkinDefinition[] Skins => skins;
        public void Configure(CosmeticSkinDefinition[] entries) => skins = entries;
        public static CosmeticSkinLibrary Load() => Resources.Load<CosmeticSkinLibrary>(ResourcePath);
        public CosmeticSkinDefinition[] ForGroup(string group) => skins.Where(s => s != null && s.GroupId == group).ToArray();
        public CosmeticSkinDefinition Selected(ProfileSaveData profile, string group)
        {
            var id = profile?.GetSelectedSkin(group);
            return skins.FirstOrDefault(s => s != null && s.GroupId == group && s.Id == id) ?? skins.FirstOrDefault(s => s != null && s.GroupId == group && s.IsDefault);
        }
        public static string GroupFor(string templateId)
        {
            if (templateId.StartsWith("character.yisunsin.")) return "character.yisunsin";
            return templateId.EndsWith(".mounted", StringComparison.Ordinal) ? templateId.Substring(0, templateId.Length - 8) : templateId;
        }
        public void Validate()
        {
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (var skin in skins) { if (skin == null || !ids.Add(skin.Id)) throw new InvalidOperationException("Missing/duplicate skin definition."); skin.Validate(); }
            foreach (var group in skins.Select(s => s.GroupId).Distinct())
            {
                var entries = ForGroup(group); if (entries.Count(s => s.IsDefault) != 1) throw new InvalidOperationException("One default skin is required: " + group);
                var required = entries.Single(s => s.IsDefault).Profiles.Select(p => p.Template.Id).ToArray();
                foreach (var skin in entries) foreach (var context in required)
                    if (skin.ForTemplate(context) == null) throw new InvalidOperationException("Skin must include every movement/mounted/refit context: " + skin.Id + "/" + context);
            }
        }
    }
}
