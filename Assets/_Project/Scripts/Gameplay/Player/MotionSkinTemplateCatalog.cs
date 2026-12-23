using System;
using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    public sealed class MotionSkinTemplateCatalog : ScriptableObject
    {
        public const string ResourcePath = "MotionTemplates/Catalog";
        [SerializeField] private MotionSkinTemplate[] templates = Array.Empty<MotionSkinTemplate>();
        public IReadOnlyList<MotionSkinTemplate> Templates => templates;
        public MotionSkinTemplate Find(string id) => Array.Find(templates, t => t != null && t.Id == id);
        public void Configure(MotionSkinTemplate[] entries) => templates = entries;
        public static MotionSkinTemplateCatalog Load() => Resources.Load<MotionSkinTemplateCatalog>(ResourcePath);
        public void Validate()
        {
            var ids = new HashSet<string>();
            foreach (var template in templates)
            {
                if (template == null || !ids.Add(template.Id)) throw new InvalidOperationException("Repeated or missing motion template.");
                template.Validate();
            }
            foreach (var template in templates)
                if (!string.IsNullOrEmpty(template.SharedMotionId) && Find(template.SharedMotionId) == null)
                    throw new InvalidOperationException("Missing shared motion " + template.SharedMotionId);
        }
    }
}
