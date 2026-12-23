using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Weapons;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    // Separate ground layer: a shadow never inherits the actor's enlarged sprite scale
    // or draws over another actor. Pooled actors retain one shadow for their lifetime.
    [DefaultExecutionOrder(130)]
    public sealed class GroundedActorVisual : MonoBehaviour
    {
        private SpriteRenderer shadow;
        private Health health;
        private MountedSoldierVisual mounted;
        private float height;
        private float nextMountCheck;
        private bool naval;
        private bool lastRiding;
        private float lastHeight;
        public SpriteRenderer Shadow => shadow;
        public static void Configure(GameObject actor, float worldHeight)
        {
            if (QualityPresentationStyle.Baseline || actor.GetComponent<NavalShipVisual>() != null) return;
            var visual = actor.GetComponent<GroundedActorVisual>() ?? actor.AddComponent<GroundedActorVisual>();
            visual.height = worldHeight;
            visual.health = actor.GetComponent<Health>();
            visual.naval = actor.GetComponent<NavalShipVisual>() != null;
            visual.Refresh();
        }
        private void Refresh()
        {
            if (shadow == null)
            {
                lastHeight = -1;
                shadow = new GameObject("Ground contact shadow").AddComponent<SpriteRenderer>();
                shadow.sprite = WeaponEffectVisual.DiscSprite; shadow.sortingOrder = 700;
                shadow.color = new Color(.035f, .028f, .025f, QualityPresentationStyle.Current.footShadowOpacity);
            }
            if (mounted == null && Time.unscaledTime >= nextMountCheck)
            { mounted = GetComponent<MountedSoldierVisual>(); nextMountCheck = Time.unscaledTime + .4f; }
            var riding = mounted != null && mounted.IsMounted;
            var h = height * (riding ? MountedSoldierVisual.HeightRatio : 1f);
            var visible = isActiveAndEnabled && (health == null || health.IsAlive) && !naval;
            if (shadow.enabled != visible) shadow.enabled = visible;
            if (!visible) return;
            shadow.transform.position = transform.position + Vector3.down * h * .43f;
            if (lastHeight == h && lastRiding == riding) return;
            lastHeight = h;
            lastRiding = riding;
            shadow.transform.localScale = new Vector3(h * (riding ? .7f : .48f), h * .135f, 1);
        }
        private void LateUpdate() => Refresh();
        private void OnDisable() { if (shadow != null) shadow.enabled = false; }
        private void OnDestroy()
        { if (shadow != null) { if (Application.isPlaying) Destroy(shadow.gameObject); else DestroyImmediate(shadow.gameObject); } }
    }
}
