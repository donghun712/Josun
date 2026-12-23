using System.Globalization;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    // A pooled, view-only notification. Never changes health, hit cadence or RNG.
    public sealed class FloatingDamageNumber : MonoBehaviour
    {
        public const float Lifetime = .65f;
        public const float CharacterSize = .035f;
        // TextMesh stores vertex colors at eight-bit precision.
        public static readonly Color Purple = (Color)new Color32(196, 102, 255, 255);
        private TextMesh text, shadow;
        private static GameObject glyphPrefab;
        private Vector3 start;
        private Color tint;
        private float age, drift;
        public bool IsActive { get; private set; }
        public float Amount { get; private set; }
        public string DisplayText => text == null ? "" : text.text;
        public Color DisplayColor => text == null ? Color.clear : text.color;
        public static Color ColorForDamage(float amount) => amount >= 100 ? Purple : amount >= 50 ? Color.red : amount >= 10 ? Color.yellow : Color.white;
        public static string FormatDamage(float amount) => amount >= 1 ? System.Math.Floor(amount).ToString("0", CultureInfo.InvariantCulture) : amount.ToString("0.###", CultureInfo.InvariantCulture);

        public void Show(Vector3 position, float amount, int sequence)
        {
            EnsureText(); IsActive = true; gameObject.SetActive(true); age = 0; Amount = amount;
            var offset = (sequence % 7 - 3) * .055f;
            start = position + new Vector3(offset, .42f, 0); drift = offset * .65f;
            transform.position = start; transform.rotation = Quaternion.identity; transform.localScale = Vector3.one;
            var scale = transform.lossyScale; transform.localScale = new Vector3(1 / Mathf.Max(.001f, Mathf.Abs(scale.x)), 1 / Mathf.Max(.001f, Mathf.Abs(scale.y)), 1);
            text.text = shadow.text = FormatDamage(amount); tint = ColorForDamage(amount); text.color = tint; shadow.color = new Color(0, 0, 0, .85f);
        }
        public void Advance(float seconds)
        {
            if (!IsActive || seconds <= 0) return;
            age += seconds; var t = Mathf.Clamp01(age / Lifetime);
            transform.position = start + new Vector3(drift * t, .55f * t, 0);
            var alpha = 1 - Mathf.Clamp01((t - .45f) / .55f);
            text.color = new Color(tint.r, tint.g, tint.b, alpha); shadow.color = new Color(0, 0, 0, alpha * .85f);
            if (t >= 1) Hide();
        }
        public void Hide() { IsActive = false; gameObject.SetActive(false); }
        private void EnsureText()
        {
            if (text != null) return;
            if (glyphPrefab == null) glyphPrefab = Resources.Load<GameObject>("Presentation/DamageGlyph");
            TextMesh Mesh(string name, int order, Vector3 offset)
            {
                var child = Instantiate(glyphPrefab, transform, false);
                child.name = name;
                child.transform.localPosition = offset;
                child.GetComponent<MeshRenderer>().sortingOrder = order;
                return child.GetComponent<TextMesh>();
            }
            shadow = Mesh("Damage number shadow", 32759, new Vector3(.012f, -.012f, 0));
            text = Mesh("Damage number text", 32760, Vector3.zero);
        }
    }
}
