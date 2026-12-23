using System.Collections.Generic;
using Joseon.Gameplay.Prototype;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    // Measurements are cached from the immutable pose geometry. Only visible boots move;
    // the actor, collider, torso, hand and weapon anchors never move with this interpolation.
    public static class MotionContactAlignment
    {
        private struct Feet { public float ground; public Vector2 left, right; }
        private static readonly Dictionary<Mesh, Feet> poses = new Dictionary<Mesh, Feet>();
        private static Feet Measure(Mesh mesh, float height)
        {
            if (mesh == null) return default;
            if (poses.TryGetValue(mesh, out var found)) return found;
            var points = mesh.vertices; var ground = float.PositiveInfinity;
            for (var i = 0; i < points.Length; i += 4)
                if (points[i].x < height * .28f && points[i + 2].x > -height * .28f && points[i].y < -height * .2f)
                    ground = Mathf.Min(ground, points[i].y);
            if (float.IsInfinity(ground)) ground = mesh.bounds.min.y;
            var l = Vector2.zero; var r = Vector2.zero; var lw = 0f; var rw = 0f;
            for (var i = 0; i < points.Length; i += 4)
            {
                var top = Mathf.Min(points[i + 1].y, ground + height * .20f);
                if (top <= points[i].y) continue;
                var center = new Vector2((points[i].x + points[i + 2].x) * .5f, (points[i].y + top) * .5f);
                if (Mathf.Abs(center.x) > height * .32f) continue;
                var area = Mathf.Max(.000001f, (points[i + 2].x - points[i].x) * (top - points[i].y));
                if (center.x < 0) { l += (Vector2)center * area; lw += area; } else { r += (Vector2)center * area; rw += area; }
            }
            found = new Feet { ground = ground, left = lw > 0 ? l / lw : new Vector2(-height * .08f, ground), right = rw > 0 ? r / rw : new Vector2(height * .08f, ground) };
            poses[mesh] = found; return found;
        }
        public static float Ground(Mesh mesh, float height) => Measure(mesh, height).ground;
        public static float Offset(Mesh mesh, float height, float reference)
        {
            if (QualityPresentationStyle.Baseline || float.IsNaN(reference)) return 0;
            var limit = height * QualityPresentationStyle.Current.contactCorrectionLimit;
            return Mathf.Clamp(reference - Ground(mesh, height), -limit, limit);
        }
        public static Vector4 Tween(Mesh current, Mesh next, float height, float fraction)
        {
            if (QualityPresentationStyle.Baseline || current == null || next == null) return Vector4.zero;
            var a = Measure(current, height); var b = Measure(next, height);
            var left = Vector2.ClampMagnitude(b.left - a.left, height * .06f) * Mathf.Clamp01(fraction);
            var right = Vector2.ClampMagnitude(b.right - a.right, height * .06f) * Mathf.Clamp01(fraction);
            return new Vector4(left.x, left.y, right.x, right.y);
        }
        public static Vector4 Region(Mesh mesh, float height) => new Vector4(Ground(mesh, height), Ground(mesh, height) + height * .28f, 0, height * .12f);
        public static void Clear() => poses.Clear();
        public static void Forget(Mesh mesh) { if (mesh != null) poses.Remove(mesh); }
    }
}
