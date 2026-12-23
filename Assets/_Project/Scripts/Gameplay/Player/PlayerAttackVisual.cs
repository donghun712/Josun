using Joseon.Gameplay.Data;
using Joseon.Gameplay.Weapons;
using Joseon.Gameplay.Prototype;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PlayerAttackVisual : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private float flashUntil;
        private Color baseColor = Color.white;
        private SpriteAttackMotion motion;
        private PlayerSpriteFacingVisual spriteAnimation;

        public int FeedbackCount { get; private set; }
        public WeaponBehaviourType LastBehaviour { get; private set; }
        public bool IsFlashing => Time.time < flashUntil;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            baseColor = spriteRenderer.color;
            motion = GetComponent<SpriteAttackMotion>();
            if (motion == null) motion = gameObject.AddComponent<SpriteAttackMotion>();
            spriteAnimation = GetComponent<PlayerSpriteFacingVisual>();
        }

        private void OnEnable()
        {
            WeaponAttackFeedback.AnyPerformed += OnWeaponAttack;
            WeaponAttackFeedback.AnyPrepared += OnWeaponPreparation;
            WeaponAttackFeedback.PreparationCancelled += OnPreparationCancelled;
        }

        private void OnDisable()
        {
            WeaponAttackFeedback.AnyPerformed -= OnWeaponAttack;
            WeaponAttackFeedback.AnyPrepared -= OnWeaponPreparation;
            WeaponAttackFeedback.PreparationCancelled -= OnPreparationCancelled;
            if (spriteAnimation != null) spriteAnimation.CancelSpriteAttack();
            if (spriteRenderer != null) spriteRenderer.color = baseColor;
        }

        private void LateUpdate()
        {
            if (spriteRenderer == null) return;
            spriteRenderer.color = IsFlashing ? new Color(baseColor.r, baseColor.g * .98f, baseColor.b * .95f, baseColor.a) : baseColor;
        }

        private void OnWeaponAttack(GameObject source, WeaponBehaviourType behaviour, Vector2 direction)
        {
            if (source != gameObject || spriteAnimation != null && !spriteAnimation.AllowsAttackAnimation(behaviour)) return;
            FeedbackCount++;
            LastBehaviour = behaviour;
            flashUntil = Time.time + .12f;
            if (spriteAnimation != null) spriteAnimation.CommitSpriteAttack(behaviour, direction);
            var sword = GetComponent<MeleeArcWeapon>();
            motion.Perform(behaviour, direction, false, sword != null && behaviour == WeaponBehaviourType.SwordArc ? sword.Range : 1f);
        }

        private void OnWeaponPreparation(GameObject source, WeaponBehaviourType behaviour, Vector2 direction, float seconds)
        {
            if (source == gameObject && spriteAnimation != null && spriteAnimation.AllowsAttackAnimation(behaviour))
                spriteAnimation.PrepareSpriteAttack(behaviour, direction, seconds);
        }
        private void OnPreparationCancelled(GameObject source, WeaponBehaviourType behaviour)
        {
            if (source == gameObject && spriteAnimation != null && spriteAnimation.IsPreparingAttack && spriteAnimation.ActiveAttackStyle == behaviour)
                spriteAnimation.CancelSpriteAttack();
        }
    }
}
