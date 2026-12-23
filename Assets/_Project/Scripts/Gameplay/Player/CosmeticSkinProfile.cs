using System;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    [Serializable] public sealed class CosmeticTextureReplacement
    {
        public Texture2D source, replacement;
        public string runtimeTextureName;
        public Texture2D overlayMask;
    }
    [Serializable] public sealed class CosmeticRendererTint
    {
        public string rendererPrefix;
        public Color tint = Color.white;
    }
    [CreateAssetMenu(menuName = "Joseon/Cosmetics/Skin Profile")]
    public sealed class CosmeticSkinProfile : ScriptableObject
    {
        [SerializeField] private MotionSkinTemplate template;
        [SerializeField] private CosmeticTextureReplacement[] textures = Array.Empty<CosmeticTextureReplacement>();
        [SerializeField] private CosmeticRendererTint[] tints = Array.Empty<CosmeticRendererTint>();
        public MotionSkinTemplate Template => template;
        public CosmeticTextureReplacement[] Textures => textures;
        public CosmeticRendererTint[] Tints => tints;
        public bool HasChanges => textures.Length > 0 || tints.Length > 0;
        public Color ColorForRenderer(string rendererName)
        { var color = Color.white; foreach (var tint in tints) if (rendererName.StartsWith(tint.rendererPrefix, StringComparison.Ordinal)) color *= tint.tint; return color; }
        public CosmeticTextureReplacement MappingFor(Texture2D source)
        {
            if (source == null) return null;
            // Different source atlases may intentionally share a replacement. Resolve
            // by source identity/alias, never by the replacement (and its wrong mask).
            foreach (var pair in textures) if (pair != null && pair.source == source) return pair;
            foreach (var pair in textures)
            {
                if (pair == null || pair.source == null || pair.replacement == null) continue;
                if ((pair.runtimeTextureName == "$weapon.flame" && source == Weapons.WeaponEffectVisual.FlameSprite.texture) ||
                    (pair.runtimeTextureName == "$weapon.disc" && source == Weapons.WeaponEffectVisual.DiscSprite.texture) ||
                    (pair.runtimeTextureName == "$weapon.ironball" && source == Prototype.NavalProjectileArt.OriginalTexture) ||
                    ((string.IsNullOrEmpty(pair.runtimeTextureName) ? pair.source.name : pair.runtimeTextureName) == source.name &&
                     source.width == pair.source.width && source.height == pair.source.height)) return pair;
            }
            return null;
        }
        public void Configure(MotionSkinTemplate motion, CosmeticTextureReplacement[] replacements, CosmeticRendererTint[] colors = null)
        { template = motion; textures = replacements ?? Array.Empty<CosmeticTextureReplacement>(); tints = colors ?? Array.Empty<CosmeticRendererTint>(); }
        public void Validate()
        {
            if (template == null) throw new InvalidOperationException("A skin requires a motion template.");
            template.Validate();
            var keys = new System.Collections.Generic.HashSet<string>();
            foreach (var pair in textures)
            {
                if (pair == null || pair.source == null || pair.replacement == null || pair.source.width != pair.replacement.width || pair.source.height != pair.replacement.height)
                    throw new InvalidOperationException("Skin atlas dimensions must match the source.");
                var name = string.IsNullOrEmpty(pair.runtimeTextureName) ? pair.source.name : pair.runtimeTextureName;
                if (!keys.Add(name)) throw new InvalidOperationException("Duplicate skin texture mapping.");
                var permitted = false;
                foreach (var slot in template.TextureSlots)
                    if (slot.source == pair.source && slot.runtimeTextureName == name) permitted = true;
                if (!permitted) throw new InvalidOperationException("Texture is outside the selected motion template.");
                if (pair.overlayMask != null && (pair.overlayMask.width != pair.source.width || pair.overlayMask.height != pair.source.height))
                    throw new InvalidOperationException("Weapon overlay mask dimensions must match the motion atlas.");
                if ((template.Kind == MotionTemplateKind.Ship || template.Id.StartsWith("enemy.ship.")) && !pair.replacement.isReadable)
                    throw new InvalidOperationException("Ship skin textures require Read/Write for unchanged hull projection measurements.");
            }
            var tintKeys = new System.Collections.Generic.HashSet<string>();
            foreach (var color in tints)
            {
                var permitted = false;
                foreach (var prefix in template.TintRendererPrefixes) if (color != null && color.rendererPrefix == prefix) permitted = true;
                if (!permitted || !tintKeys.Add(color.rendererPrefix) || float.IsNaN(color.tint.r) || float.IsNaN(color.tint.g) || float.IsNaN(color.tint.b) || float.IsNaN(color.tint.a) ||
                    float.IsInfinity(color.tint.r) || float.IsInfinity(color.tint.g) || float.IsInfinity(color.tint.b) || float.IsInfinity(color.tint.a) || Mathf.Abs(color.tint.a - 1f) > .0001f)
                    throw new InvalidOperationException("Only the template's visual RGB tint slots may be changed.");
            }
        }
        public Texture2D ReplacementFor(Texture2D source)
            => MappingFor(source)?.replacement;
    }
}
