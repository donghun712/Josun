using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PrototypePulseVisual : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float speed = 3f;
        [SerializeField, Range(0.35f, 1f)] private float minimumBrightness = 0.72f;
        private SpriteRenderer spriteRenderer;
        private Color baseColor = Color.white;
        private float phase;

        public float CurrentBrightness { get; private set; } = 1f;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            baseColor = spriteRenderer.color;
            phase = Mathf.Abs(GetInstanceID() % 100) * 0.063f;
        }

        private void Update()
        {
            if (spriteRenderer == null || Time.deltaTime <= 0f) return;
            CurrentBrightness = Mathf.Lerp(minimumBrightness, 1f,
                (Mathf.Sin(Time.time * speed + phase) + 1f) * 0.5f);
            spriteRenderer.color = new Color(
                baseColor.r * CurrentBrightness,
                baseColor.g * CurrentBrightness,
                baseColor.b * CurrentBrightness,
                baseColor.a);
        }

        public void SetBaseColor(Color color)
        {
            baseColor = color;
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            spriteRenderer.color = color;
        }
    }
}
