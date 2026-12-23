using System;
using UnityEngine;
using UnityEngine.Rendering;
using Joseon.Gameplay.Prototype;

namespace Joseon.Gameplay.Weapons
{
    public sealed class FireTrailField : MonoBehaviour
    {
        private readonly WeaponAreaDamage damageQuery = new WeaponAreaDamage();
        private GameObject owner;
        private Vector2 start, end;
        private float damage, radius, duration, interval, age, remaining, nextPulse;
        private bool extending, activeEffect;
        private Action<FireTrailField> release;
        private string telemetryId;
        private LineRenderer glow, core;
        private readonly SpriteRenderer[] flames = new SpriteRenderer[12];
        public const float VisualOpacityMultiplier = .35f;
        public Vector2 Start => start;
        public Vector2 End => end;
        public bool IsActiveEffect => activeEffect;
        public bool IsExtending => extending;
        public int DamagePulses { get; private set; }
        public float Duration => duration;
        public int Generation { get; private set; }

        public void Launch(GameObject source, Vector2 origin, float tickDamage, float halfWidth, float seconds, float tickInterval, string id, Action<FireTrailField> releaseAction)
        {
            Generation++;
            owner = source; start = end = origin; damage = tickDamage; radius = halfWidth; duration = Mathf.Max(.1f, seconds);
            interval = Mathf.Max(.05f, tickInterval); remaining = duration; age = nextPulse = 0f; DamagePulses = 0;
            release = releaseAction; telemetryId = id; activeEffect = extending = true;
            transform.position = Vector3.zero; transform.localScale = Vector3.one;
            if (glow == null)
            {
                gameObject.AddComponent<SortingGroup>().sortingOrder = QualityPresentationStyle.Baseline ? 30002 : 800;
                glow = Line("Fire path", 0); core = Line("Fire path core", 1);
                for (var i = 0; i < flames.Length; i++)
                {
                    var actor = new GameObject("Path flame " + i); actor.transform.SetParent(transform, false);
                    flames[i] = actor.AddComponent<SpriteRenderer>(); flames[i].sprite = WeaponEffectVisual.FlameSprite; flames[i].sortingOrder = 2;
                }
            }
            glow.widthMultiplier = radius * 2f; core.widthMultiplier = radius * .7f;
            RefreshVisual();
        }
        private LineRenderer Line(string name, int order)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>(); line.transform.SetParent(transform, false);
            line.sharedMaterial = WeaponEffectVisual.LineMaterial; line.useWorldSpace = true; line.positionCount = 2;
            line.sortingOrder = order; line.numCapVertices = 4; return line;
        }
        public void ExtendTo(Vector2 point) { if (activeEffect) { end = point; RefreshVisual(); } }
        public void Finish() { if (activeEffect) { extending = false; remaining = duration; } }
        private void Update() => Advance(Time.deltaTime);
        public void Advance(float seconds)
        {
            if (!activeEffect || seconds <= 0f) return;
            if (owner == null || !owner.activeInHierarchy) { Cancel(); return; }
            age += seconds;
            if (!extending) { remaining -= seconds; if (remaining <= 0f) { Cancel(); return; } }
            if (age >= nextPulse && (end - start).sqrMagnitude > .01f)
            {
                damageQuery.PulseSegment(owner, start, end, radius, damage, telemetryId);
                DamagePulses++; nextPulse = age + interval;
            }
            RefreshVisual();
        }
        private void RefreshVisual()
        {
            var alpha = (extending ? 1f : Mathf.Clamp01(remaining / Mathf.Min(.4f, duration))) * VisualOpacityMultiplier *
                Joseon.Gameplay.Persistence.PrototypeAccessibilitySettings.FieldOpacity;
            glow.SetPosition(0, start); glow.SetPosition(1, end); core.SetPosition(0, start); core.SetPosition(1, end);
            glow.startColor = glow.endColor = new Color(1f, .2f, .02f, .55f * alpha);
            core.startColor = core.endColor = new Color(1f, .8f, .15f, .9f * alpha);
            var count = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(start, end) / .65f), 1, flames.Length);
            count = QualityVfxBudget.Request(this, (start + end) * .5f, count);
            for (var i = 0; i < flames.Length; i++)
            {
                var flame = flames[i]; flame.enabled = i < count;
                if (!flame.enabled) continue;
                flame.transform.position = Vector2.Lerp(start, end, (i + .5f) / count);
                var scale = .4f + .06f * Mathf.Sin(age * 12f + i * 1.5f);
                flame.transform.localScale = new Vector3(scale, scale, 1f); flame.color = new Color(1f, 1f, 1f, .85f * alpha);
            }
        }
        public void Cancel() { if (!activeEffect) return; activeEffect = false; extending = false; QualityVfxBudget.Release(this); release?.Invoke(this); }
        private void OnDisable() => QualityVfxBudget.Release(this);
    }
}
