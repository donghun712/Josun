using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    [DefaultExecutionOrder(100)]
    public sealed class CameraFollow2D : MonoBehaviour
    {
        private Transform target;
        private bool bounded;
        private Rect bounds;
        private Camera cameraComponent;
        private float kickUntil, kickStrength;
        private Vector2 kickDirection;
        public void HeavyImpulse(Vector2 direction, float strength)
        {
            if (QualityPresentationStyle.Baseline || Joseon.Gameplay.Persistence.PrototypeAccessibilitySettings.ReducedEffects) return;
            kickDirection = direction.sqrMagnitude > .001f ? direction.normalized : Vector2.right;
            kickStrength = Mathf.Min(.045f, Mathf.Max(kickStrength, strength)); kickUntil = Time.time + .12f;
        }
        private void Awake() => cameraComponent = GetComponent<Camera>();
        public void SetBounds(Rect backgroundBounds) { bounds = backgroundBounds; bounded = true; }
        public void SetUnbounded() => bounded = false;

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            var position = target.position;
            if (Time.time < kickUntil)
            {
                var remaining = (kickUntil - Time.time) / .12f;
                position += (Vector3)kickDirection * (Mathf.Sin(remaining * Mathf.PI * 2) * remaining * kickStrength);
            }
            else kickStrength = 0;
            if (bounded)
            {
                var camera = cameraComponent != null ? cameraComponent : cameraComponent = GetComponent<Camera>();
                var halfHeight = camera.orthographicSize;
                var halfWidth = halfHeight * camera.aspect;
                position.x = halfWidth * 2f >= bounds.width ? bounds.center.x : Mathf.Clamp(position.x, bounds.xMin + halfWidth, bounds.xMax - halfWidth);
                position.y = halfHeight * 2f >= bounds.height ? bounds.center.y : Mathf.Clamp(position.y, bounds.yMin + halfHeight, bounds.yMax - halfHeight);
            }
            transform.position = new Vector3(position.x, position.y, -10f);
        }
    }
}
