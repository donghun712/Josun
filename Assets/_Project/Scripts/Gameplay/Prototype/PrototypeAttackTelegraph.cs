using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public enum AttackTelegraphStyle { AreaBox, ArrowMarker, ThinAimLine, ContactRing }
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PrototypeAttackTelegraph : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private Sprite areaSprite;
        private LineRenderer outline;
        private LineRenderer contrastEdge;
        public const int HostileWarningOrder = 32764;
        private static Material outlineMaterial;
        public float WorldLength { get; private set; }
        public float WorldWidth { get; private set; }
        public const float AimLineWidth = .018f;
        public AttackTelegraphStyle Style { get; private set; }
        private bool hostileArrow;
        private Vector2 shownDirection;
        private bool visible;

        public bool IsVisible => visible;
        public void SetStyle(AttackTelegraphStyle style, bool hostile = false)
        {
            Hide(); Style = style; hostileArrow = hostile;
            var group = GetComponent<UnityEngine.Rendering.SortingGroup>();
            var priorityWarning = style != AttackTelegraphStyle.AreaBox || hostile;
            var depth = GetComponent<SpriteDepthVisual>();
            if (depth != null) depth.enabled = !priorityWarning;
            if (priorityWarning)
            {
                if (group == null) group = gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
                group.sortingOrder = hostile ? HostileWarningOrder : 30003; group.sortAtRoot = true;
            }
            if (group != null) group.enabled = priorityWarning;
        }

        public static PrototypeAttackTelegraph Create(
            Transform owner,
            string objectName,
            Color color,
            int sortingOrder = 4)
        {
            var actor = new GameObject(objectName);
            actor.transform.SetParent(owner, false);
            var renderer = actor.AddComponent<SpriteRenderer>();
            actor.AddComponent<PrototypeVisual>().Initialize(color, Vector2.one, sortingOrder);
            var telegraph = actor.AddComponent<PrototypeAttackTelegraph>();
            telegraph.spriteRenderer = renderer;
            telegraph.areaSprite = renderer.sprite;
            telegraph.Hide();
            return telegraph;
        }

        public void Show(Vector2 direction, float length, float width)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            var forward = direction.sqrMagnitude < 0.001f ? Vector2.right : direction.normalized;
            var safeLength = Mathf.Max(0.1f, length);
            var safeWidth = Mathf.Max(0.03f, width);
            shownDirection = forward; visible = true;
            WorldLength = safeLength; WorldWidth = safeWidth;
            if (Style == AttackTelegraphStyle.ContactRing)
            {
                spriteRenderer.enabled = false; EnsureOutline(); outline.loop = true;
                outline.positionCount = 28; outline.widthMultiplier = .032f;
                outline.startColor = outline.endColor = new Color(1f, .4f, .22f, .9f);
                PlaceContactRing();
                outline.enabled = true; return;
            }
            if (Style == AttackTelegraphStyle.ArrowMarker)
            {
                var tint = spriteRenderer.color;
                RangedProjectileArt.ApplyArrow(spriteRenderer, hostileArrow, safeWidth * .5f, .72f, hostileArrow ? HostileWarningOrder : 30003);
                spriteRenderer.color = new Color(tint.r, tint.g, tint.b, hostileArrow ? 1f : .65f);
                PlaceMarker(); spriteRenderer.enabled = true;
                if (outline != null) outline.enabled = false;
                return;
            }
            if (Style == AttackTelegraphStyle.ThinAimLine)
            {
                spriteRenderer.enabled = false; EnsureOutline(); outline.loop = false; outline.positionCount = 2;
                var camera = hostileArrow ? Camera.main : null;
                // The wider naval camera otherwise antialiases the red center into the dark outline.
                outline.widthMultiplier = hostileArrow ? Mathf.Max(.045f, camera != null && camera.orthographic
                    ? 4.4f * camera.orthographicSize / Mathf.Max(1, camera.pixelHeight) : 0f) : AimLineWidth;
                outline.startColor = outline.endColor = new Color(1f, .12f, .10f, hostileArrow ? 1f : .72f);
                PlaceAimLine(); outline.enabled = true; return;
            }
            transform.position = transform.parent.position + (Vector3)(forward * (safeLength * 0.5f));
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg);
            var parentScale = transform.parent.lossyScale;
            spriteRenderer.enabled = true;
            // Reset a reused ranged marker back to the established melee boundary.
            spriteRenderer.sprite = areaSprite;
            transform.localScale = new Vector3(safeLength / Mathf.Max(.001f, Mathf.Abs(parentScale.x)), safeWidth / Mathf.Max(.001f, Mathf.Abs(parentScale.y)), 1f);
            EnsureOutline(); outline.positionCount = 4; outline.loop = true; outline.widthMultiplier = .025f;
            var start = transform.parent.position; var side = new Vector3(-forward.y, forward.x) * (safeWidth * .5f);
            var end = start + (Vector3)forward * safeLength;
            outline.SetPosition(0, start - side); outline.SetPosition(1, end - side);
            outline.SetPosition(2, end + side); outline.SetPosition(3, start + side);
            UpdateOutlineColor(); outline.enabled = true; UpdateContrastEdge();
        }

        public void Hide()
        {
            visible = false;
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            spriteRenderer.enabled = false;
            if (outline != null) outline.enabled = false;
            if (contrastEdge != null) contrastEdge.enabled = false;
        }

        public void SetColor(Color color)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            spriteRenderer.color = color;
            UpdateOutlineColor();
        }
        private void UpdateOutlineColor()
        {
            if(outline==null)return;
            var color=spriteRenderer.color;
            if(hostileArrow) color=Color.Lerp(color,new Color(1f,.24f,.09f),.32f);
            color.a=hostileArrow?1f:.8f;
            outline.startColor=outline.endColor=color;
        }
        private void EnsureOutline()
        {
            if (outline != null) return;
            outline = new GameObject("Attack Boundary").AddComponent<LineRenderer>();
            outline.transform.SetParent(transform, false); outline.useWorldSpace = true;
            if (outlineMaterial == null) outlineMaterial = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
            outline.sharedMaterial = outlineMaterial; outline.sortingOrder = spriteRenderer.sortingOrder + 1;
        }
        private void PlaceMarker()
        {
            transform.position = transform.parent.position + (Vector3)(shownDirection * .8f);
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(shownDirection.y, shownDirection.x) * Mathf.Rad2Deg);
        }
        private void PlaceAimLine()
        {
            outline.SetPosition(0, transform.parent.position);
            outline.SetPosition(1, transform.parent.position + (Vector3)(shownDirection * WorldLength));
            UpdateContrastEdge();
        }

        private void PlaceContactRing()
        {
            var center = transform.parent.position;
            for (var i = 0; i < outline.positionCount; i++)
            {
                var angle = 2f * Mathf.PI * i / outline.positionCount;
                outline.SetPosition(i, center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * WorldLength);
            }
            UpdateContrastEdge();
        }

        private void UpdateContrastEdge()
        {
            if (!hostileArrow) return;
            if (contrastEdge == null)
            {
                contrastEdge = new GameObject("Warning contrast edge").AddComponent<LineRenderer>();
                contrastEdge.transform.SetParent(transform, false);
                contrastEdge.sharedMaterial = outline.sharedMaterial;
                contrastEdge.sortingOrder = outline.sortingOrder - 1;
                contrastEdge.startColor = contrastEdge.endColor = new Color(.12f, .025f, .025f, .88f);
                contrastEdge.useWorldSpace = true;
            }
            contrastEdge.loop = outline.loop;
            contrastEdge.positionCount = outline.positionCount;
            contrastEdge.widthMultiplier = outline.widthMultiplier + .055f;
            for (var i = 0; i < outline.positionCount; i++) contrastEdge.SetPosition(i, outline.GetPosition(i));
            contrastEdge.enabled = true;
        }
        private void LateUpdate()
        {
            if (!visible || Time.deltaTime <= 0f) return;
            if (Style == AttackTelegraphStyle.ArrowMarker) PlaceMarker();
            else if (Style == AttackTelegraphStyle.ThinAimLine) PlaceAimLine();
            else if (Style == AttackTelegraphStyle.ContactRing && outline.GetPosition(0) != transform.parent.position + Vector3.right * WorldLength)
                PlaceContactRing();
        }
        private void OnDisable() => Hide();
    }
}
