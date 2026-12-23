using UnityEngine;
using UnityEngine.Rendering;

namespace Joseon.Gameplay.Weapons
{
    // Independent weapon stroke; never asks the player body to change its starting-weapon animation.
    public sealed class MeleeWeaponEffectVisual : MonoBehaviour
    {
        public const float Lifetime = .24f;
        public const float SpearShaftWidth = .04f;
        public const float MaximumSpearHeadLength = .26f;
        public const float SpearHeadHalfWidth = .032f;
        private LineRenderer edge, core;
        private readonly Vector3[] points = new Vector3[32];
        private Vector2 origin, direction;
        private float reach, arc, width, elapsed;
        private bool spear;
        private bool saingeom;
        private LineRenderer[] stars;
        private Mesh spearHeadMesh;
        private MeshRenderer spearHead;
        private readonly Vector3[] headVertices = new Vector3[4];
        private readonly Color[] headColors = new Color[4];
        public bool IsVisible { get; private set; }
        public float Reach => reach;
        public Vector2 Origin => origin;
        public void Show(Vector2 start, Vector2 forward, float range, float arcDegrees, float hitWidth, bool thrust, bool awakened = false)
        {
            if (edge == null)
            {
                var group = gameObject.AddComponent<SortingGroup>(); group.sortAtRoot = true; group.sortingOrder = 30006;
                edge = Line("Melee colored stroke", 0); core = Line("Melee bright core", 1);
            }
            origin = start; direction = forward.sqrMagnitude < .001f ? Vector2.right : forward.normalized;
            reach = range; arc = arcDegrees; width = hitWidth; spear = thrust; saingeom = awakened;
            if (awakened && stars == null)
            {
                stars = new LineRenderer[3];
                for (var i = 0; i < stars.Length; i++) stars[i] = Line("Saingeom constellation glint", 2);
            }
            elapsed = 0f; IsVisible = true; Render();
        }
        private LineRenderer Line(string name, int order)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>(); line.transform.SetParent(transform, false);
            line.useWorldSpace = false; line.sharedMaterial = WeaponEffectVisual.LineMaterial;
            line.sortingOrder = order; line.numCapVertices = 3; line.numCornerVertices = 2; return line;
        }
        private void Update() { if (Time.timeScale > 0f) Advance(Time.deltaTime); }
        private void LateUpdate() { if (IsVisible) Place(); }
        private void Place()
        {
            transform.position = origin; transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            transform.localScale = Vector3.one; var scale = transform.lossyScale;
            transform.localScale = new Vector3(1f / Mathf.Max(.001f, Mathf.Abs(scale.x)), 1f / Mathf.Max(.001f, Mathf.Abs(scale.y)), 1f);
        }
        public void Advance(float seconds)
        {
            if (!IsVisible || seconds <= 0f) return;
            elapsed += seconds; if (elapsed >= Lifetime) { Hide(); return; } Render();
        }
        private void Render()
        {
            Place(); edge.enabled = core.enabled = true;
            var phase = elapsed / Lifetime; var alpha = 1f - phase;
            edge.widthMultiplier = spear ? SpearShaftWidth : .12f;
            core.widthMultiplier = spear ? .01f : .045f;
            edge.startColor = edge.endColor = spear ? new Color(.48f, .30f, .14f, .85f * alpha) : new Color(1, 1, 1, .32f * alpha);
            core.startColor = core.endColor = spear ? new Color(.82f, .85f, .87f, .8f * alpha) : new Color(1, 1, 1, .32f * alpha);
            if (stars != null)
            {
                for (var i = 0; i < 3; i++)
                {
                    var star = stars[i]; star.enabled = saingeom; star.widthMultiplier = .035f;
                    star.startColor = star.endColor = new Color(.55f, .85f, 1f, alpha); star.positionCount = 5;
                    var a = (i - 1) * arc * .3f * Mathf.Deg2Rad; var p = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * reach * .9f;
                    var r = .07f * alpha;
                    star.SetPosition(0, p + Vector3.left * r); star.SetPosition(1, p + Vector3.right * r);
                    star.SetPosition(2, p); star.SetPosition(3, p + Vector3.up * r); star.SetPosition(4, p + Vector3.down * r);
                }
            }
            if (spearHead != null) spearHead.enabled = spear;
            if (spear)
            {
                RenderSpear(phase, alpha);
            }
            else
            {
                edge.positionCount = core.positionCount = points.Length;
                for (var i = 0; i < points.Length; i++)
                {
                    var angle = Mathf.Lerp(-arc * .5f, arc * .5f, i / (float)(points.Length - 1)) * Mathf.Deg2Rad;
                    points[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * reach * Mathf.Lerp(.82f, 1f, phase);
                }
                edge.SetPositions(points); core.SetPositions(points);
            }
        }
        private void RenderSpear(float phase, float alpha)
        {
            if (spearHead == null)
            {
                var actor = new GameObject("Steel spearhead"); actor.transform.SetParent(transform, false);
                spearHeadMesh = new Mesh { name = "Reusable steel spearhead", hideFlags = HideFlags.DontSave };
                actor.AddComponent<MeshFilter>().sharedMesh = spearHeadMesh;
                spearHead = actor.AddComponent<MeshRenderer>(); spearHead.sharedMaterial = WeaponEffectVisual.LineMaterial; spearHead.sortingOrder = 2;
            }
            spearHead.enabled = true;
            // Quick extension, brief full reach, then an eased retraction. Lengths are world units.
            var extension = phase < .34f ? Mathf.SmoothStep(.55f, 1, phase / .34f)
                : phase < .55f ? 1 : Mathf.SmoothStep(1, .72f, (phase - .55f) / .45f);
            var tip = reach * extension;
            // A narrow leaf-shaped metal head on a wooden shaft, not a hit-width-sized arrowhead.
            var headLength = Mathf.Min(MaximumSpearHeadLength, reach * .16f); var neck = tip - headLength;
            var half = Mathf.Min(SpearHeadHalfWidth, headLength * .125f);
            edge.positionCount = 2; edge.SetPosition(0, Vector3.right * Mathf.Max(.12f, tip - 1.7f)); edge.SetPosition(1, Vector3.right * neck);
            headVertices[0] = Vector3.right * neck;
            headVertices[1] = new Vector3(neck + headLength * .3f, half, 0);
            headVertices[2] = Vector3.right * tip;
            headVertices[3] = new Vector3(neck + headLength * .3f, -half, 0);
            core.positionCount = 5;
            // The second point is the tip, also exposing the visual reach to readability checks.
            core.SetPosition(0, headVertices[1]); core.SetPosition(1, headVertices[2]); core.SetPosition(2, headVertices[3]);
            core.SetPosition(3, headVertices[0]); core.SetPosition(4, headVertices[1]);
            for (var i = 0; i < 4; i++) headColors[i] = new Color(i == 1 ? .86f : .56f, i == 1 ? .88f : .60f, i == 1 ? .90f : .64f, .8f * alpha);
            spearHeadMesh.vertices = headVertices; spearHeadMesh.colors = headColors;
            if (spearHeadMesh.vertexCount == 4 && spearHeadMesh.triangles.Length == 0) spearHeadMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            spearHeadMesh.RecalculateBounds();
        }
        public void Hide() { IsVisible = false; if (edge != null) edge.enabled = core.enabled = false; if (spearHead != null) spearHead.enabled = false; if (stars != null) foreach (var star in stars) star.enabled = false; }
        private void OnDisable() => Hide();
        private void OnDestroy() { if (spearHeadMesh == null) return; if (Application.isPlaying) Destroy(spearHeadMesh); else DestroyImmediate(spearHeadMesh); }
    }
}
