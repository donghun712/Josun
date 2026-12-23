using UnityEngine;
using UnityEngine.Rendering;

namespace Joseon.Gameplay.Weapons
{
    // Visual-only flight: MatchlockWeapon still resolves damage instantly, once per shot.
    public sealed class MatchlockShotVisual : MonoBehaviour
    {
        public const float Lifetime = .24f;
        private LineRenderer outline, tracer;
        private SpriteRenderer bullet, bulletRim, glint, flash;
        private Vector2 origin, direction;
        private float distance, elapsed;
        public bool IsVisible { get; private set; }
        public Vector2 BulletPosition => bullet == null ? origin : (Vector2)bullet.transform.position;
        public Vector2 Origin => origin;
        public float Distance => distance;

        public void Show(Vector2 start, Vector2 forward, float length)
        {
            EnsureRenderers(); origin = start; direction = forward.sqrMagnitude < .001f ? Vector2.right : forward.normalized;
            distance = Mathf.Max(.05f, length); elapsed = 0f; IsVisible = true; Render();
        }
        private void EnsureRenderers()
        {
            if (bullet != null) return;
            var group = gameObject.AddComponent<SortingGroup>(); group.sortingOrder = 30005; group.sortAtRoot = true;
            outline = Line("Shot dark outline", .09f, 0); tracer = Line("Shot golden tracer", .025f, 1);
            bulletRim = Disc("Lead ball dark rim", 3); bullet = Disc("Bright matchlock bullet", 4);
            glint = Disc("Lead ball glint", 5); flash = Disc("Muzzle flash", 2);
        }
        private LineRenderer Line(string name, float width, int order)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>(); line.transform.SetParent(transform, false);
            line.sharedMaterial = WeaponEffectVisual.LineMaterial; line.useWorldSpace = false; line.positionCount = 2;
            line.widthMultiplier = width; line.sortingOrder = order; return line;
        }
        private SpriteRenderer Disc(string name, int order)
        {
            var sprite = new GameObject(name).AddComponent<SpriteRenderer>(); sprite.transform.SetParent(transform, false);
            sprite.sprite = WeaponEffectVisual.DiscSprite; sprite.sortingOrder = order; return sprite;
        }
        private void Update() => Advance(Time.deltaTime);
        // Keep a fired shot anchored in world space even while the owner moves.
        private void LateUpdate() { if (IsVisible) Place(); }
        public void Advance(float deltaTime)
        {
            if (!IsVisible || deltaTime <= 0f) return;
            elapsed += deltaTime; if (elapsed >= Lifetime) { Hide(); return; } Render();
        }
        private void Place()
        {
            transform.position = origin; transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            transform.localScale = Vector3.one;
            var scale = transform.lossyScale;
            transform.localScale = new Vector3(1f / Mathf.Max(.001f, Mathf.Abs(scale.x)), 1f / Mathf.Max(.001f, Mathf.Abs(scale.y)), 1f);
        }
        private void Render()
        {
            Place(); var phase = elapsed / Lifetime; var head = distance * Mathf.Clamp01(phase / .65f);
            var tail = Mathf.Max(0f, head - Mathf.Min(.65f, distance)); var alpha = 1f - phase;
            outline.enabled = tracer.enabled = bullet.enabled = bulletRim.enabled = glint.enabled = true;
            outline.SetPosition(0, Vector3.right * tail); outline.SetPosition(1, Vector3.right * head);
            tracer.SetPosition(0, Vector3.right * tail); tracer.SetPosition(1, Vector3.right * head);
            outline.startColor = outline.endColor = new Color(.12f, .07f, .02f, alpha);
            tracer.startColor = new Color(1f, .45f, .04f, alpha * .5f); tracer.endColor = new Color(1f, .92f, .4f, alpha);
            bullet.transform.localPosition = bulletRim.transform.localPosition = Vector3.right * head;
            bullet.transform.localScale = new Vector3(.22f, .22f, 1f); bulletRim.transform.localScale = new Vector3(.29f, .29f, 1f);
            bullet.color = new Color(.85f, .91f, .96f, alpha); bulletRim.color = new Color(.12f, .15f, .19f, alpha);
            glint.transform.localPosition = Vector3.right * head + new Vector3(-.035f, .035f, 0);
            glint.transform.localScale = new Vector3(.065f, .065f, 1); glint.color = new Color(1, 1, 1, alpha);
            flash.enabled = phase < .4f; flash.transform.localScale = new Vector3(.55f, .4f, 1f) * (1f - phase);
            flash.color = new Color(1f, .85f, .25f, Mathf.Clamp01(1f - phase * 2.5f));
        }
        public void Hide()
        {
            IsVisible = false; if (bullet == null) return;
            outline.enabled = tracer.enabled = bullet.enabled = bulletRim.enabled = glint.enabled = flash.enabled = false;
        }
        private void OnDisable() => Hide();
    }
}
