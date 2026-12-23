using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Persistence;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    [RequireComponent(typeof(SpriteRenderer), typeof(Health))]
    public sealed class PrototypeDamageFlash : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float duration = 0.08f;

        private SpriteRenderer spriteRenderer;
        private Health health;
        private Color baseColor;
        private float restoreAt;

        public bool IsFlashing { get; private set; }

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            health = GetComponent<Health>();
            baseColor = spriteRenderer.color;
            health.Damaged += OnDamaged;
        }

        private void Update()
        {
            if (IsFlashing && Time.unscaledTime >= restoreAt) Restore();
        }

        private void OnDisable()
        {
            Restore();
        }

        private void OnDestroy()
        {
            if (health != null) health.Damaged -= OnDamaged;
        }

        private void OnDamaged(Health _, DamageResult result)
        {
            if (!result.Applied) return;
            Flash(new Color(1f, .35f, .35f));
        }

        internal void Flash(Color tint)
        {
            if (PrototypeAccessibilitySettings.ReducedEffects) return;
            if (!IsFlashing) baseColor = spriteRenderer.color;
            tint.a = baseColor.a;
            spriteRenderer.color = tint;
            restoreAt = Time.unscaledTime + duration;
            IsFlashing = true;
        }

        private void Restore()
        {
            if (spriteRenderer != null) spriteRenderer.color = baseColor;
            IsFlashing = false;
        }
    }
}
