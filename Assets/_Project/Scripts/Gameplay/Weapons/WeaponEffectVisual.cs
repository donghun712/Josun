using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;

namespace Joseon.Gameplay.Weapons
{
    // Code-native reusable flames, blast ring and travelling bomb. Independent of actor depth sorting.
    public sealed class WeaponEffectVisual : MonoBehaviour
    {
        private static Sprite discSprite, flameSprite;
        private static Material lineMaterial;
        private SpriteRenderer fill, bomb;
        private readonly SpriteRenderer[] flames = new SpriteRenderer[9];
        private readonly LineRenderer[] sparks = new LineRenderer[12];
        private readonly SpriteRenderer[] smoke = new SpriteRenderer[6];
        private LineRenderer boundary;
        private LineRenderer landing;
        private Vector2 landingPoint;
        public void SetLandingPoint(Vector2 point) => landingPoint=point;
        private float radius;
        private bool explosive;
        private static readonly HashSet<WeaponEffectVisual> activeFields = new HashSet<WeaponEffectVisual>();
        public float ReadabilityOpacity { get; private set; } = 1;
        private float nextDensityCheck;
        private bool visibleField;
        private void OnEnable() => activeFields.Add(this);
        private void OnDisable() { activeFields.Remove(this); visibleField = false; QualityVfxBudget.Release(this); }
        private void UpdateReadability()
        {
            if (Time.unscaledTime < nextDensityCheck) return;
            nextDensityCheck = Time.unscaledTime + .15f;
            var count = 1;
            if (!explosive) foreach (var other in activeFields)
                if (other != null && other != this && other.visibleField && !other.explosive &&
                    Vector2.Distance(transform.position, other.transform.position) < radius + other.radius) count++;
            ReadabilityOpacity = Mathf.Max(.45f, 1 / Mathf.Sqrt(count)) * (PrototypeAccessibilitySettings.ReducedEffects ? .65f : 1);
            if (!explosive) ReadabilityOpacity *= PrototypeAccessibilitySettings.FieldOpacity;
        }
        public bool IsPoison { get; private set; }
        public Color AreaTint => fill == null ? Color.clear : fill.color;
        public int VisiblePoisonMoteCount { get; private set; }
        public bool IsBlastVisible => explosive && boundary != null && boundary.enabled && fill.enabled;
        public int VisibleFlameCount { get; private set; }
        public int VisibleSparkCount { get; private set; }
        public float BlastRingRadius { get; private set; }

        public static Sprite DiscSprite { get { EnsureSprites(); return discSprite; } }
        public static Sprite FlameSprite { get { EnsureSprites(); return flameSprite; } }
        public static Material LineMaterial
        {
            get { if (lineMaterial == null) lineMaterial = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave }; return lineMaterial; }
        }
        private static void EnsureSprites()
        {
            if (discSprite != null) return;
            const int size = 48;
            var disc = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var fire = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
            var circles = new Color[size * size]; var pixels = new Color[size * size];
            for (var y = 0; y < size; y++) for (var x = 0; x < size; x++)
            {
                var p = (new Vector2(x + .5f, y + .5f) / size - Vector2.one * .5f) * 2f;
                var r = p.magnitude; circles[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - r) * 6f));
                var h = (y + .5f) / size; var center = .5f + .08f * Mathf.Sin(h * 7f);
                var width = h < .25f ? .28f * Mathf.Sqrt(h / .25f) : .28f * (1f - h) / .75f;
                var offset = Mathf.Abs((x + .5f) / size - center);
                if (offset <= width)
                    pixels[y * size + x] = offset < width * .4f && h < .58f ? new Color(1f, .95f, .45f, 1f) :
                        offset < width * .72f ? new Color(1f, .63f, .04f, 1f) : new Color(1f, .18f, .02f, .9f);
            }
            disc.SetPixels(circles); disc.Apply(false, true); fire.SetPixels(pixels); fire.Apply(false, true);
            discSprite = Sprite.Create(disc, new Rect(0, 0, size, size), Vector2.one * .5f, size);
            flameSprite = Sprite.Create(fire, new Rect(0, 0, size, size), new Vector2(.5f, .1f), size);
        }
        private SpriteRenderer Renderer(string name, Sprite sprite, int order)
        {
            var actor = new GameObject(name); actor.transform.SetParent(transform, false);
            var renderer = actor.AddComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.sortingOrder = order; return renderer;
        }
        public void Configure(float worldRadius, bool isExplosion, bool isPoison = false)
        {
            EnsureSprites(); radius = worldRadius; explosive = isExplosion;
            IsPoison = isPoison && !isExplosion;
            transform.localScale = Vector3.one;
            var rootRenderer = GetComponent<SpriteRenderer>(); if (rootRenderer != null) rootRenderer.enabled = false;
            var group = GetComponent<SortingGroup>(); if (group == null) group = gameObject.AddComponent<SortingGroup>();
            group.sortingOrder = isExplosion || QualityPresentationStyle.Baseline ? 30002 : 800;
            if (fill == null)
            {
                fill = Renderer("Damage area glow", discSprite, 0); bomb = Renderer("Travelling bomb", discSprite, 3);
                for (var i = 0; i < flames.Length; i++) flames[i] = Renderer("Flame " + i, flameSprite, 2);
                boundary = new GameObject("Damage area boundary").AddComponent<LineRenderer>(); boundary.transform.SetParent(transform, false);
                boundary.sharedMaterial = LineMaterial; boundary.useWorldSpace = false; boundary.loop = true;
                boundary.positionCount = 48; boundary.widthMultiplier = .045f; boundary.sortingOrder = 1;
            }
            if (explosive && sparks[0] == null)
            {
                landing=new GameObject("Friendly landing radius").AddComponent<LineRenderer>();
                landing.transform.SetParent(transform,false);
                landing.sharedMaterial=LineMaterial;
                landing.useWorldSpace=false;
                landing.positionCount=48;
                landing.loop=true;
                landing.sortingOrder=-1;
                for (var i = 0; i < sparks.Length; i++)
                {
                    var ray = new GameObject("Explosion spark " + i).AddComponent<LineRenderer>(); ray.transform.SetParent(transform, false);
                    ray.sharedMaterial = LineMaterial; ray.useWorldSpace = false; ray.positionCount = 2; ray.sortingOrder = 4;
                    sparks[i] = ray;
                }
                for (var i = 0; i < smoke.Length; i++) smoke[i] = Renderer("Explosion smoke " + i, discSprite, 0);
            }
            landingPoint=transform.position;
            Hide();
            nextDensityCheck = 0;
            for (var i = 0; i < 48; i++)
            {
                var angle = i * Mathf.PI * 2f / 48; boundary.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                if (explosive) landing.SetPosition(i,boundary.GetPosition(i));
            }
        }
        public void Advance(float elapsed, float delay, float duration, bool detonated)
        {
            visibleField = true; UpdateReadability();
            var flameQuota = QualityVfxBudget.Request(this, transform.position, IsPoison ? 0 : explosive ? 1 : flames.Length);
            if (IsPoison) { DrawPoison(elapsed, delay, duration); return; }
            var travelling = explosive && !detonated;
            if (landing != null) landing.enabled=travelling;
            bomb.enabled = travelling; fill.enabled = !travelling; boundary.enabled = !travelling;
            VisibleFlameCount = travelling ? 1 : explosive ? 0 : flameQuota;
            VisibleSparkCount = 0;
            foreach (var spark in sparks) if (spark != null) spark.enabled = false;
            foreach (var puff in smoke) if (puff != null) puff.enabled = false;
            var phase = travelling ? Mathf.Clamp01(elapsed / Mathf.Max(.001f, delay)) : Mathf.Clamp01((elapsed - delay) / Mathf.Max(.05f, duration));
            if (explosive && detonated)
            {
                foreach (var flame in flames) flame.enabled = false;
                // A short white core, radial streaks and grey smoke are deliberately unlike a burning field.
                var expansion = Mathf.Sqrt(phase);
                BlastRingRadius = radius * Mathf.Lerp(.2f, 1f, expansion);
                boundary.transform.localScale = Vector3.one * (BlastRingRadius / Mathf.Max(.001f, radius));
                boundary.widthMultiplier = Mathf.Lerp(.12f, .025f, phase);
                boundary.startColor = boundary.endColor = new Color(1f, .86f, .45f, 1f - phase);
                fill.transform.localScale = Vector3.one * radius * Mathf.Lerp(1.25f, .5f, phase);
                fill.color = new Color(1f, Mathf.Lerp(.97f, .45f, phase), .65f * (1f - phase), Mathf.Clamp01(1f - phase * 2.5f) * .62f * ReadabilityOpacity);
                var particleQuota = QualityVfxBudget.Request(this, transform.position, sparks.Length + smoke.Length, true);
                for (var i = 0; i < sparks.Length; i++)
                {
                    var ray = sparks[i]; ray.enabled = phase < .9f && i < particleQuota; if (ray.enabled) VisibleSparkCount++;
                    var angle = i * Mathf.PI * 2f / sparks.Length + .13f;
                    var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    var end = radius * Mathf.Lerp(.3f, 1f, expansion) * (i % 2 == 0 ? 1f : .82f);
                    ray.SetPosition(0, direction * Mathf.Max(0f, end - radius * .28f * (1f - phase)));
                    ray.SetPosition(1, direction * end); ray.startWidth = .085f * (1f - phase); ray.endWidth = .025f;
                    ray.startColor = new Color(1f, .38f, .05f, 1f - phase); ray.endColor = new Color(1f, 1f, .8f, 1f - phase);
                }
                for (var i = 0; i < smoke.Length; i++)
                {
                    var puff = smoke[i]; puff.enabled = phase > .08f && i + sparks.Length < particleQuota;
                    var angle = i * Mathf.PI * 2f / smoke.Length;
                    puff.transform.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * radius * expansion * .55f;
                    puff.transform.localScale = Vector3.one * radius * Mathf.Lerp(.2f, .65f, phase);
                    puff.color = new Color(.38f, .34f, .3f, Mathf.Sin(phase * Mathf.PI) * .32f * ReadabilityOpacity);
                }
                return;
            }
            boundary.transform.localScale = Vector3.one; boundary.widthMultiplier = .045f;
            if (travelling)
            {
                landing.transform.position=landingPoint;
                landing.widthMultiplier=.032f+.022f*phase;
                landing.startColor=landing.endColor=new Color(1f,.84f,.38f,.38f+.36f*phase);
                bomb.transform.localScale = Vector3.one * .45f;
                bomb.transform.localPosition = Vector3.up * Mathf.Sin(phase * Mathf.PI) * .75f;
                bomb.color = new Color(.16f, .12f, .08f, 1f);
            }
            var alpha = explosive ? (1f - phase) * .7f : .18f;
            fill.transform.localScale = Vector3.one * radius * 2f;
            fill.color = new Color(1f, explosive ? .65f : .25f, .02f, alpha * ReadabilityOpacity);
            boundary.startColor = boundary.endColor = new Color(1f, .75f, .15f, explosive ? 1f - phase : .85f);
            for (var i = 0; i < flames.Length; i++)
            {
                var flame = flames[i]; flame.enabled = travelling ? i == 0 : i < flameQuota;
                if (!flame.enabled) continue;
                flame.sprite = flameSprite;
                var angle = i * 2.4f; var distance = i == 0 ? 0f : radius * .62f;
                flame.transform.localPosition = travelling ? bomb.transform.localPosition + Vector3.up * .12f :
                    new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * .75f) * distance;
                var scale = travelling ? .25f : Mathf.Max(.35f, radius * .65f) * (1f + .12f * Mathf.Sin(elapsed * 11f + i * 1.7f));
                flame.transform.localScale = new Vector3(scale * .8f, scale, 1f);
                flame.color = new Color(1f, 1f, 1f, (explosive && !travelling ? 1f - phase : .9f) * ReadabilityOpacity);
            }
        }
        private void DrawPoison(float elapsed, float delay, float duration)
        {
            var phase = Mathf.Clamp01((elapsed - delay) / Mathf.Max(.05f, duration));
            var fade = Mathf.Clamp01((1f - phase) * 5f);
            bomb.enabled = false; fill.enabled = boundary.enabled = true;
            fill.transform.localScale = Vector3.one * radius * 2f;
            fill.color = new Color(.68f, .42f, .85f, .12f * fade * ReadabilityOpacity);
            boundary.transform.localScale = Vector3.one; boundary.widthMultiplier = .025f;
            boundary.startColor = boundary.endColor = new Color(.76f, .58f, .91f, .24f * fade);
            var moteQuota = QualityVfxBudget.Request(this, transform.position, flames.Length, true);
            VisibleFlameCount = VisibleSparkCount = 0; VisiblePoisonMoteCount = moteQuota;
            foreach (var spark in sparks) if (spark != null) spark.enabled = false;
            foreach (var puff in smoke) if (puff != null) puff.enabled = false;
            for (var i = 0; i < flames.Length; i++)
            {
                var mote = flames[i]; mote.enabled = i < moteQuota; mote.sprite = discSprite;
                if (!mote.enabled) continue;
                var angle = i * 2.4f + elapsed * .22f;
                var drift = Mathf.Repeat(elapsed * .3f + i * .19f, 1f);
                mote.transform.localPosition = new Vector3(Mathf.Cos(angle) * radius * .65f,
                    Mathf.Sin(angle) * radius * .55f + drift * radius * .2f, 0);
                mote.transform.localScale = Vector3.one * radius * (.12f + drift * .15f);
                mote.color = new Color(.79f, .63f, .93f, Mathf.Sin(drift * Mathf.PI) * .28f * fade * ReadabilityOpacity);
            }
        }
        public void Hide()
        {
            visibleField = false;
            QualityVfxBudget.Release(this);
            if (fill == null) return;
            fill.enabled = bomb.enabled = boundary.enabled = false;
            if (landing != null) landing.enabled=false;
            foreach (var flame in flames) flame.enabled = false;
            VisibleFlameCount = 0;
            VisiblePoisonMoteCount = 0;
            foreach (var spark in sparks) if (spark != null) spark.enabled = false;
            foreach (var puff in smoke) if (puff != null) puff.enabled = false;
            VisibleSparkCount = 0;
        }
    }
}
