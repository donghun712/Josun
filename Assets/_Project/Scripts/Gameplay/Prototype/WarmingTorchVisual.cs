using Joseon.Gameplay.Weapons;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    // Reuses the game's existing flame sprite and simple timber/iron geometry.
    // No new decorative symbols, textures or per-frame object creation.
    public sealed class WarmingTorchVisual : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer flame;
        [SerializeField] private float phase;
        [SerializeField] private SpriteRenderer warmthLight;
        public void Initialize()
        {
            Timber("Torch timber stake", new Vector2(.16f, .88f), new Vector2(0f, .44f), new Color(.33f, .2f, .1f));
            Timber("Torch plain iron basket", new Vector2(.29f, .16f), new Vector2(0f, .87f), new Color(.17f, .15f, .12f));
            flame = new GameObject("Existing flame effect").AddComponent<SpriteRenderer>();
            flame.transform.SetParent(transform, false); flame.sprite = WeaponEffectVisual.FlameSprite;
            flame.sortingOrder = -21; flame.transform.localPosition = Vector3.up * .91f;
            if (!QualityPresentationStyle.Baseline)
            {
                warmthLight = new GameObject("Subtle ground warmth light").AddComponent<SpriteRenderer>();
                warmthLight.transform.SetParent(transform, false); warmthLight.sprite = WeaponEffectVisual.DiscSprite;
                warmthLight.transform.localScale = new Vector3(3.6f, 1.8f, 1); warmthLight.sortingOrder = -50;
            }
            phase = transform.localPosition.x * .47f + transform.localPosition.y * .81f;
            SpriteDepthVisual.Configure(gameObject, 0f); Refresh(0f);
        }
        private void Timber(string label, Vector2 size, Vector2 center, Color color)
        {
            var part = new GameObject(label); part.transform.SetParent(transform, false); part.transform.localPosition = center;
            part.AddComponent<SpriteRenderer>(); part.AddComponent<PrototypeVisual>().Initialize(color, size, -22);
        }
        public void Refresh(float seconds)
        {
            if (flame == null) return;
            var pulse = 1f + .07f * Mathf.Sin(seconds * 7f + phase) + .03f * Mathf.Sin(seconds * 13f + phase);
            flame.transform.localScale = new Vector3(.62f / pulse, .72f * pulse, 1f);
            flame.color = new Color(1f, 1f, 1f, .94f);
            if (warmthLight != null) warmthLight.color = new Color(1, .52f, .13f, .12f * pulse);
        }
        private void LateUpdate() { if (Time.timeScale > 0f) Refresh(Time.time); }
    }
}
