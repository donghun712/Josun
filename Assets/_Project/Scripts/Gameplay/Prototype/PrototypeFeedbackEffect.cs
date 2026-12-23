using System;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    internal enum ImpactPattern { Slash, Thrust, Chip, Shot, Shield, Frost }

    [RequireComponent(typeof(SpriteRenderer), typeof(PrototypeVisual))]
    public sealed class PrototypeFeedbackEffect : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private Action<PrototypeFeedbackEffect> release;
        private Color color;
        private float duration;
        private float elapsed;
        private float startScale;
        private float endScale;
        private readonly SpriteRenderer[] fragments = new SpriteRenderer[3];
        private readonly Vector2[] offsets = new Vector2[3];
        private readonly Vector2[] velocities = new Vector2[3];
        private bool isImpact;
        private ImpactPattern activePattern;
        private static readonly Sprite[] shapes = new Sprite[6];

        private static Sprite FragmentShape(ImpactPattern pattern)
        {
            var index = (int)pattern;
            if (shapes[index] != null) return shapes[index];
            const int n = 32;
            var texture = new Texture2D(n,n,TextureFormat.RGBA32,false)
            {
                name = "Contact " + pattern, filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp, hideFlags=HideFlags.HideAndDontSave
            };
            var pixels = new Color32[n*n];
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n, v=(y+.5f)*2/n-1;
                float taper=1-Mathf.Abs(2*u-1);
                bool lit=pattern switch
                {
                    ImpactPattern.Slash => Mathf.Abs(v+.84f*taper-.42f)<.43f*Mathf.Sqrt(taper),
                    ImpactPattern.Thrust => Mathf.Abs(v)<Mathf.Min(u*5,1-u),
                    ImpactPattern.Chip => Mathf.Abs(v-.25f*u)<.69f && u>.13f+v*.15f && u<.88f-v*.17f,
                    ImpactPattern.Shot => Mathf.Abs(v)<(1-u)*(1-u),
                    ImpactPattern.Shield => Mathf.Abs(Mathf.Abs(v)-taper)<.25f,
                    _ => Mathf.Abs(v)<taper
                };
                if (lit) pixels[y*n+x]=new Color32(255,255,255,255);
            }
            texture.SetPixels32(pixels); texture.Apply(false,true);
            var sprite=Sprite.Create(texture,new Rect(0,0,n,n),Vector2.one*.5f,n,0,SpriteMeshType.FullRect);
            sprite.hideFlags=HideFlags.HideAndDontSave;
            return shapes[index]=sprite;
        }

        private void Awake() => spriteRenderer = GetComponent<SpriteRenderer>();

        public void Play(Vector3 position, Color effectColor, float size, float lifetime, float expansion,
            Action<PrototypeFeedbackEffect> releaseAction)
        {
            transform.position = position;
            transform.rotation = Quaternion.identity;
            isImpact = false;
            foreach (var fragment in fragments)
                if (fragment != null) fragment.enabled = false;
            color = effectColor;
            duration = Mathf.Max(0.03f, lifetime);
            elapsed = 0f;
            startScale = Mathf.Max(0.02f, size);
            endScale = startScale * Mathf.Max(1f, expansion);
            release = releaseAction;
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            GetComponent<PrototypeVisual>().Initialize(color, Vector2.one, 20);
            var depth = GetComponent<SpriteDepthVisual>();
            if (depth != null) depth.enabled = true;
            var group = GetComponent<UnityEngine.Rendering.SortingGroup>();
            if (group != null) group.enabled = true;
            spriteRenderer.sprite = Joseon.Gameplay.Weapons.WeaponEffectVisual.DiscSprite;
            spriteRenderer.enabled = true;
            transform.localScale = Vector3.one * startScale;
        }

        internal void PlayImpact(Vector2 point, Vector2 axis, ImpactPattern pattern, bool reduced,
            Action<PrototypeFeedbackEffect> releaseAction)
        {
            isImpact = true;
            activePattern = pattern;
            elapsed = 0f;
            release = releaseAction;
            transform.SetPositionAndRotation(point, Quaternion.Euler(0f, 0f, Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg));
            transform.localScale = Vector3.one;
            spriteRenderer.enabled = false;
            var depth = GetComponent<SpriteDepthVisual>();
            if (depth != null) depth.enabled = false;
            var group = GetComponent<UnityEngine.Rendering.SortingGroup>();
            if (group != null) group.enabled = false;

            var (length, width, spread, drift, lifetime, tint) = pattern switch
            {
                ImpactPattern.Slash => (.19f, .028f, 48f, .17f, .12f, new Color(1f, .86f, .60f, .90f)),
                ImpactPattern.Thrust => (.22f, .021f, 13f, .15f, .10f, new Color(1f, .98f, .83f, .88f)),
                ImpactPattern.Chip => (.063f, .028f, 55f, .12f, .11f, new Color(.98f, .81f, .62f, .88f)),
                ImpactPattern.Shot => (.091f, .035f, 43f, .18f, .13f, new Color(1f, .76f, .42f, .90f)),
                ImpactPattern.Shield => (.126f, .053f, 62f, .25f, .20f, new Color(.58f, .92f, 1f, .91f)),
                _ => (.085f, .036f, 55f, .16f, .23f, new Color(.70f, .92f, 1f, .86f))
            };
            color = tint;
            duration = lifetime;
            for (var i = 0; i < fragments.Length; i++)
            {
                if (reduced && i != 1)
                {
                    if (fragments[i] != null) fragments[i].enabled = false;
                    continue;
                }
                if (fragments[i] == null)
                {
                    var child = new GameObject("Impact fragment");
                    child.transform.SetParent(transform, false);
                    fragments[i] = child.AddComponent<SpriteRenderer>();
                    fragments[i].sortingOrder = 30000;
                }
                var part = fragments[i];
                part.sprite = FragmentShape(pattern);
                var angle = (i - 1) * spread;
                var heading = Quaternion.Euler(0f, 0f, angle);
                var scale = i == 1 ? 1f : .68f;
                offsets[i] = (Vector2)(heading * Vector3.right) * (.035f + length * .34f);
                velocities[i] = (Vector2)(heading * Vector3.right) * (drift * scale);
                part.transform.SetLocalPositionAndRotation(offsets[i], Quaternion.Euler(0f, 0f,
                    angle + (pattern is ImpactPattern.Shield or ImpactPattern.Frost ? 35f : 0f)));
                part.transform.localScale = new Vector3(length * scale, width * scale * (reduced ? 1f : 1.45f), 1f);
                part.color = color;
                part.enabled = true;
            }
        }

        private void Update() => Advance(Time.deltaTime);
        public void Advance(float seconds)
        {
            if (seconds <= 0 || release == null) return;
            elapsed += seconds;
            var progress = Mathf.Clamp01(elapsed / duration);
            var faded = new Color(color.r, color.g, color.b, color.a * (1f - progress));
            if (isImpact)
            {
                for (var i = 0; i < fragments.Length; i++)
                {
                    var part = fragments[i];
                    if (part == null || !part.enabled) continue;
                    var move = offsets[i] + velocities[i] * (progress*(2f-progress));
                    if (activePattern == ImpactPattern.Chip) move.y -= .065f*progress*progress;
                    part.transform.localPosition = move;
                    part.color = faded;
                }
            }
            else
            {
                transform.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, progress);
                spriteRenderer.color = faded;
            }
            if (progress >= 1f) Stop();
        }
        public void Stop() { var callback = release; release = null; callback?.Invoke(this); }
    }
}
