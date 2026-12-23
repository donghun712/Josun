using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    // Visual adapter only. It never accesses health, weapon stats, colliders,
    // attack events, transforms, animator speed or progression/save services.
    [DefaultExecutionOrder(2000)]
    public sealed class CosmeticSkinBinder : MonoBehaviour
    {
        private CosmeticSkinProfile profile;
        private CosmeticSkinProfile characterLayer, weaponLayer;
        private bool layered;
        private readonly Dictionary<(Texture2D, Texture2D, Texture2D, Texture2D, Texture2D, Color, Color), Texture2D> composites = new Dictionary<(Texture2D, Texture2D, Texture2D, Texture2D, Texture2D, Color, Color), Texture2D>();
        private Renderer[] renderers;
        private MaterialPropertyBlock block;
        private readonly Dictionary<(Sprite, Texture2D), Sprite> copies = new Dictionary<(Sprite, Texture2D), Sprite>();
        private readonly Dictionary<Sprite, Sprite> originals = new Dictionary<Sprite, Sprite>();
        private readonly Dictionary<Renderer, Texture> originalTextures = new Dictionary<Renderer, Texture>();
        private readonly Dictionary<Renderer, Texture> appliedTextures = new Dictionary<Renderer, Texture>();
        private readonly HashSet<SpriteRenderer> touchedSprites = new HashSet<SpriteRenderer>();
        private readonly Dictionary<Renderer, Color> originalColors = new Dictionary<Renderer, Color>();
        private readonly Dictionary<Renderer, Color> appliedColors = new Dictionary<Renderer, Color>();
        private static readonly int MainTexture = Shader.PropertyToID("_MainTex"), Tint = Shader.PropertyToID("_Color");
        public CosmeticSkinProfile Profile => profile;
        public void Bind(CosmeticSkinProfile skin)
        {
            skin?.Validate(); Clear(); profile = skin; renderers = GetComponentsInChildren<Renderer>(true); ApplyVisuals();
        }
        public void BindLayers(CosmeticSkinProfile character, CosmeticSkinProfile weapon)
        {
            character?.Validate(); weapon?.Validate(); Clear(); layered = true;
            characterLayer = character; weaponLayer = weapon; profile = character ?? weapon; InvalidateHierarchy(); ApplyVisuals();
        }
        public void InvalidateHierarchy() => renderers = null;
        private void LateUpdate() { if (profile != null) ApplyVisuals(); }
        private void OnTransformChildrenChanged() => renderers = null;
        public void ApplyVisuals()
        {
            if (profile == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            if (renderers == null)
            {
                var scope = GetComponent<CosmeticWeaponVisualBinding>(); var selected = new List<Renderer>();
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                    if (!layered || r.GetComponentInParent<CosmeticWeaponVisualBinding>() == scope) selected.Add(r);
                renderers = selected.ToArray();
                if (layered) foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    if (t.GetComponentInParent<CosmeticWeaponVisualBinding>() != scope) continue;
                    var relay = t.GetComponent<CosmeticHierarchyRelay>() ?? t.gameObject.AddComponent<CosmeticHierarchyRelay>(); relay.Owner = this;
                }
            }
            foreach (var renderer in renderers)
            {
                if (renderer == null) continue;
                renderer.GetPropertyBlock(block);
                Texture2D canonical = null;
                if (renderer is SpriteRenderer spriteRenderer)
                {
                    var source = spriteRenderer.sprite;
                    if (source != null && originals.TryGetValue(source, out var original)) source = original;
                    canonical = source == null ? null : source.texture;
                    // A hidden source SpriteRenderer stays intact: body metrics and
                    // pose identifiers remain the canonical original frame.
                    if (source != null && !spriteRenderer.forceRenderingOff)
                    {
                        var replacement = Replacement(source.texture, renderer.name);
                        if (replacement != null)
                        {
                            var key = (source, replacement);
                            if (!copies.TryGetValue(key, out var sprite))
                            {
                                sprite = Sprite.Create(replacement, source.rect, source.pivot / source.rect.size, source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                                sprite.name = source.name; copies[key] = sprite; originals[sprite] = source;
                            }
                            spriteRenderer.sprite = sprite;
                            touchedSprites.Add(spriteRenderer);
                        }
                    }
                }
                else
                {
                    var source = block.GetTexture(MainTexture) as Texture2D;
                    if (source == null && renderer.sharedMaterial != null) source = renderer.sharedMaterial.mainTexture as Texture2D;
                    // Recover the source if the driver did not repaint this paused frame.
                    if (appliedTextures.TryGetValue(renderer, out var appliedTexture) && source == appliedTexture)
                        source = originalTextures[renderer] as Texture2D;
                    canonical = source;
                    var replacement = Replacement(source, renderer.name);
                    if (replacement != null)
                    { originalTextures[renderer] = source; appliedTextures[renderer] = replacement; block.SetTexture(MainTexture, replacement); }
                    else
                    {
                        if (appliedTextures.TryGetValue(renderer, out var stale) && block.GetTexture(MainTexture) == stale)
                            block.SetTexture(MainTexture, source);
                        originalTextures.Remove(renderer); appliedTextures.Remove(renderer);
                    }
                }
                foreach (var tint in TintSlots())
                {
                    if (layered && IsMotion(canonical)) continue;
                    if (!renderer.name.StartsWith(tint.rendererPrefix, System.StringComparison.Ordinal)) continue;
                    var current = block.HasColor(Tint) ? block.GetColor(Tint) : renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty(Tint) ? renderer.sharedMaterial.GetColor(Tint) : Color.white;
                    if (!appliedColors.TryGetValue(renderer, out var applied) || current != applied) originalColors[renderer] = current;
                    var value = originalColors[renderer] * tint.tint;
                    appliedColors[renderer] = value; block.SetColor(Tint, value);
                }
                renderer.SetPropertyBlock(block);
            }
        }
        public void Clear()
        {
            if (block == null) block = new MaterialPropertyBlock();
            var targets = new HashSet<Renderer>(GetComponentsInChildren<Renderer>(true));
            foreach (var renderer in originalTextures.Keys) targets.Add(renderer);
            foreach (var renderer in originalColors.Keys) targets.Add(renderer);
            foreach (var renderer in touchedSprites) targets.Add(renderer);
            foreach (var renderer in targets)
            {
                if (renderer == null) continue;
                if (renderer is SpriteRenderer sr && sr.sprite != null && originals.TryGetValue(sr.sprite, out var original)) sr.sprite = original;
                renderer.GetPropertyBlock(block);
                if (appliedTextures.TryGetValue(renderer, out var appliedTexture) && block.GetTexture(MainTexture) == appliedTexture && originalTextures.TryGetValue(renderer, out var texture))
                    block.SetTexture(MainTexture, texture);
                if (appliedColors.TryGetValue(renderer, out var appliedColor) && block.GetColor(Tint) == appliedColor && originalColors.TryGetValue(renderer, out var color))
                    block.SetColor(Tint, color);
                renderer.SetPropertyBlock(block);
            }
            foreach (var sprite in copies.Values) if (sprite != null) { if (Application.isPlaying) Destroy(sprite); else DestroyImmediate(sprite); }
            copies.Clear(); originals.Clear(); originalTextures.Clear(); appliedTextures.Clear(); touchedSprites.Clear(); originalColors.Clear(); appliedColors.Clear(); profile = null;
            foreach (var texture in composites.Values) { if (Application.isPlaying) Destroy(texture); else DestroyImmediate(texture); }
            composites.Clear(); characterLayer = weaponLayer = null; layered = false;
        }
        private IEnumerable<CosmeticRendererTint> TintSlots()
        {
            if (!layered) { foreach (var t in profile.Tints) yield return t; yield break; }
            if (characterLayer != null) foreach (var t in characterLayer.Tints) yield return t;
            if (weaponLayer != null) foreach (var t in weaponLayer.Tints) yield return t;
        }
        private bool IsMotion(Texture2D source) => IsMotion(characterLayer, source) || IsMotion(weaponLayer, source);
        private static bool IsMotion(CosmeticSkinProfile layer, Texture2D source)
        {
            if (layer == null || source == null) return false;
            foreach (var slot in layer.Template.TextureSlots)
                if (slot.role == "motion.atlas" && (slot.source == source || (slot.runtimeTextureName == source.name && slot.source.width == source.width && slot.source.height == source.height))) return true;
            return false;
        }
        private Texture2D Replacement(Texture2D source, string rendererName)
        {
            if (!layered) return profile.ReplacementFor(source);
            if (source == null) return null;
            var body = characterLayer?.ReplacementFor(source); var weapon = weaponLayer?.ReplacementFor(source);
            if (!IsMotion(source)) return weapon ?? body;
            var bodyTint = characterLayer == null ? Color.white : characterLayer.ColorForRenderer(rendererName);
            var weaponTint = weaponLayer == null ? Color.white : weaponLayer.ColorForRenderer(rendererName);
            if (body == null && weapon == null && bodyTint == Color.white && weaponTint == Color.white) return null;
            var bodyMask = characterLayer?.MappingFor(source)?.overlayMask;
            if (weapon == null && bodyTint == Color.white && bodyMask == null) return body;
            var mask = weaponLayer?.MappingFor(source)?.overlayMask;
            var key = (source, body, weapon, mask, bodyMask, bodyTint, weaponTint);
            if (!composites.TryGetValue(key, out var result)) composites[key] = result = CosmeticAtlasComposer.Compose(source, body, weapon, mask, bodyTint, weaponTint, bodyMask);
            return result;
        }
        private void OnDisable() => Clear();
        private void OnDestroy() => Clear();
    }
}
