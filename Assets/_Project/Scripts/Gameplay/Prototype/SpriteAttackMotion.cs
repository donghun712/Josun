using Joseon.Gameplay.Data;
using Joseon.Gameplay.Persistence;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SpriteAttackMotion : MonoBehaviour
    {
        private static Material spriteMaterial, trailMaterial;
        private SpriteRenderer actorRenderer;
        private MaterialPropertyBlock properties;
        private LineRenderer trail;
        private readonly Vector3[] points = new Vector3[18];
        private Vector2 direction;
        private WeaponBehaviourType style;
        private float elapsed, duration, reach;
        private bool enemy;
        private bool frameDriven;
        public bool IsAnimating { get; private set; }
        public int AttackCount { get; private set; }
        public Vector4 CurrentPose { get; private set; }
        public bool IsTrailVisible => trail != null && trail.enabled;

        private void Awake()
        {
            actorRenderer = GetComponent<SpriteRenderer>(); properties = new MaterialPropertyBlock();
            if (spriteMaterial == null)
                spriteMaterial = new Material(Resources.Load<Shader>("ProductionArt/AttackMotion")) { name = "Shared Sprite Attack Motion", hideFlags = HideFlags.DontSave };
            QualityPresentationStyle.ApplyActorMaterial(spriteMaterial);
            actorRenderer.sharedMaterial = spriteMaterial;
        }
        public void Perform(WeaponBehaviourType behaviour, Vector2 facing, bool hostile = false, float visualReach = 1f)
        {
            if (actorRenderer == null) Awake();
            var playerFrames = GetComponent<Joseon.Gameplay.Player.PlayerSpriteFacingVisual>();
            if (!hostile && playerFrames != null && !playerFrames.AllowsAttackAnimation(behaviour)) return;
            if (IsAnimating) return; // Do not jerk back to the start when several weapons fire together.
            style = behaviour; direction = facing.sqrMagnitude < .001f ? Vector2.right : facing.normalized;
            enemy = hostile;
            var enemyFrames = GetComponent<Joseon.Gameplay.Enemies.EnemySpriteAnimation>();
            frameDriven = playerFrames != null && playerFrames.IsSpriteAttacking || enemyFrames != null && enemyFrames.HasFrames;
            elapsed = 0f; duration = frameDriven ? .24f : .32f; reach = Mathf.Clamp(visualReach, .35f, 2.5f);
            AttackCount++; IsAnimating = true; if (enemy) EnsureTrail(); ApplyPose(0f);
        }
        private void LateUpdate() { if (IsAnimating && Time.timeScale > 0f && Time.deltaTime > 0f) Advance(Time.deltaTime); }
        public void Advance(float delta)
        {
            if (!IsAnimating || delta <= 0f) return;
            elapsed = Mathf.Min(duration, elapsed + delta); ApplyPose(elapsed / duration);
            if (elapsed >= duration) ResetPose();
        }
        private void ApplyPose(float progress)
        {
            // Small anticipation -> quick strike -> longer eased recovery. No whole-body rocking.
            var stroke = progress < .20f ? -.25f * Ease(progress / .20f)
                : progress < .45f ? Mathf.Lerp(-.25f, 1f, Ease((progress - .20f) / .25f))
                : 1f - Ease((progress - .45f) / .55f);
            if (frameDriven) stroke = 1f - Ease(progress);
            var melee = style == WeaponBehaviourType.SwordArc || style == WeaponBehaviourType.SpearThrust;
            var offset = direction * stroke * (melee ? .035f : -.018f);
            var angle = -direction.x * stroke * (style == WeaponBehaviourType.SwordArc ? 2f : 1f);
            var scale = transform.lossyScale;
            CurrentPose = new Vector4(offset.x / Mathf.Max(.001f, Mathf.Abs(scale.x)), offset.y / Mathf.Max(.001f, Mathf.Abs(scale.y)), angle * Mathf.Deg2Rad, 0f);
            if (frameDriven) CurrentPose = Vector4.zero;
            actorRenderer.GetPropertyBlock(properties); properties.SetVector("_Motion", CurrentPose); actorRenderer.SetPropertyBlock(properties);
            if (trail == null) return;
            trail.enabled = enemy && !PrototypeAccessibilitySettings.ReducedEffects && (frameDriven || progress >= .20f) && progress < .72f;
            if (!trail.enabled) return;
            var color = enemy ? new Color(1f, .38f, .22f, .85f) : new Color(.9f, .95f, 1f, .9f);
            color.a *= Mathf.Sin(Mathf.Clamp01(progress + .12f) * Mathf.PI);
            trail.startColor = color; trail.endColor = new Color(color.r, color.g, color.b, color.a * .25f);
            var origin = transform.position; var heading = Mathf.Atan2(direction.y, direction.x);
            if (style == WeaponBehaviourType.SwordArc)
            {
                trail.positionCount = points.Length; var sweep = Mathf.Lerp(-1.05f, 1.05f, progress);
                for (var i = 0; i < points.Length; i++)
                {
                    var angleAt = heading + sweep - .85f * i / (points.Length-1);
                    points[i] = origin + new Vector3(Mathf.Cos(angleAt), Mathf.Sin(angleAt)) * reach;
                }
                trail.SetPositions(points);
            }
            else
            {
                trail.positionCount = 2;
                trail.SetPosition(0, origin + (Vector3)direction * .25f);
                trail.SetPosition(1, origin + (Vector3)direction * (melee ? Mathf.Lerp(.25f, reach, Mathf.Clamp01(stroke)) : .65f));
            }
        }
        private static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        private void EnsureTrail()
        {
            if (trail != null) return;
            var actor = new GameObject("Cosmetic Attack Stroke"); actor.transform.SetParent(transform, false);
            trail = actor.AddComponent<LineRenderer>(); trail.useWorldSpace = true;
            if (trailMaterial == null) trailMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Shared Attack Stroke", hideFlags = HideFlags.DontSave };
            trail.sharedMaterial = trailMaterial; trail.widthMultiplier = .055f;
            trail.numCapVertices = 3; trail.sortingOrder = actorRenderer.sortingOrder + 2; trail.enabled = false;
        }
        private void ResetPose()
        {
            IsAnimating = false; CurrentPose = Vector4.zero;
            if (actorRenderer != null)
            {
                actorRenderer.GetPropertyBlock(properties); properties.SetVector("_Motion", Vector4.zero); actorRenderer.SetPropertyBlock(properties);
            }
            if (trail != null) trail.enabled = false;
        }
        private void OnDisable() { ResetPose(); }
    }
}
