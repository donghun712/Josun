using UnityEngine;
using UnityEngine.Rendering;

namespace Joseon.Gameplay.Prototype
{
    [DefaultExecutionOrder(150)]
    [RequireComponent(typeof(SortingGroup))]
    public sealed class SpriteDepthVisual : MonoBehaviour
    {
        [SerializeField] private float footOffset;
        [SerializeField] private bool fadeForPlayer;
        [SerializeField] private Color baseColor = Color.white;
        private SortingGroup group;
        private SpriteRenderer spriteRenderer;
        private static Camera sceneCamera;
        private static Transform focus;
        public static void SetFocus(Transform player) => focus = player;
        public float FootY => transform.position.y + footOffset;
        public int DepthOrder => group == null ? 0 : group.sortingOrder;
        public static int OrderAt(float footY, float referenceY) => Mathf.Clamp(16000 - Mathf.RoundToInt((footY - referenceY) * 64f), 1024, 30000);
        public static void Configure(GameObject actor, float offset, bool occluder = false)
        {
            var visual = actor.GetComponent<SpriteDepthVisual>();
            if (visual == null) visual = actor.AddComponent<SpriteDepthVisual>();
            visual.footOffset = offset; visual.fadeForPlayer = occluder;
            var renderer = actor.GetComponent<SpriteRenderer>(); if (renderer != null) visual.baseColor = renderer.color;
            visual.Refresh();
        }
        public void Refresh()
        {
            if (group == null) group = GetComponent<SortingGroup>();
            if (sceneCamera == null) sceneCamera = Camera.main;
            var foot = FootY;
            var order = OrderAt(foot, sceneCamera == null ? 0f : sceneCamera.transform.position.y);
            if (group.sortingOrder != order) group.sortingOrder = order;
            if (fadeForPlayer)
            {
                if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
                var bounds = spriteRenderer.bounds;
                var player = focus != null ? focus.position : default;
                var obscures = focus != null && player.y - .48f > foot &&
                    Mathf.Abs(player.x - bounds.center.x) < bounds.extents.x + .25f &&
                    player.y + .58f >= bounds.min.y && player.y - .58f <= bounds.max.y;
                var tint = baseColor; var alpha = baseColor.a * (obscures ? .55f : 1f);
                var current = spriteRenderer.color;
                tint.a = Application.isPlaying ? Mathf.MoveTowards(current.a, alpha, Time.deltaTime * 4f) : alpha;
                if (!current.Equals(tint)) spriteRenderer.color = tint;
            }
        }
        private void LateUpdate() => Refresh();
    }
}
