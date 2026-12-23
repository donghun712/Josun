using System;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    [CreateAssetMenu(menuName = "Joseon/Cosmetics/Skin Definition")]
    public sealed class CosmeticSkinDefinition : ScriptableObject
    {
        [SerializeField] private string id, displayName, groupId;
        [SerializeField] private bool isDefault;
        [SerializeField] private CosmeticSkinProfile[] profiles = Array.Empty<CosmeticSkinProfile>();
        public string Id => id;
        public string DisplayName => displayName;
        public string GroupId => groupId;
        public bool IsDefault => isDefault;
        public CosmeticSkinProfile[] Profiles => profiles;
        public void Configure(string key, string label, string group, bool original, CosmeticSkinProfile[] contexts)
        { id = key; displayName = label; groupId = group; isDefault = original; profiles = contexts ?? Array.Empty<CosmeticSkinProfile>(); }
        public CosmeticSkinProfile ForTemplate(string templateId)
        { foreach (var p in profiles) if (p != null && p.Template != null && p.Template.Id == templateId) return p; return null; }
        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(displayName) || string.IsNullOrWhiteSpace(groupId) || profiles.Length == 0)
                throw new InvalidOperationException("Incomplete skin definition: " + name);
            var keys = new System.Collections.Generic.HashSet<string>();
            foreach (var p in profiles)
            {
                if (p == null) throw new InvalidOperationException("Missing skin profile: " + id);
                p.Validate();
                if (CosmeticSkinLibrary.GroupFor(p.Template.Id) != groupId || !keys.Add(p.Template.Id))
                    throw new InvalidOperationException("Wrong or repeated skin context: " + id);
            }
        }
    }
}
