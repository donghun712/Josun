using Joseon.Gameplay.Persistence;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public static class DecorativeLoad
    {
        private static float slow, fast, window;
        private static int frames;
        private static int viewFrame = -1;
        private static Vector2 focus, extent;
        internal static bool InView(Vector2 position)
        {
            if (viewFrame != Time.frameCount)
            {
                viewFrame = Time.frameCount;
                var camera = Camera.main;
                extent = Vector2.positiveInfinity;
                if (camera && camera.orthographic && camera.transform.rotation == Quaternion.identity)
                {
                    focus = camera.transform.position;
                    extent = new Vector2(camera.aspect, 1f) * camera.orthographicSize + Vector2.one * 2f;
                }
            }
            var delta = position - focus;
            return Mathf.Abs(delta.x) <= extent.x && Mathf.Abs(delta.y) <= extent.y;
        }
        public static bool Constrained { get; private set; }
        public static float Scale => PrototypeAccessibilitySettings.ReducedEffects ?
            (Constrained ? .25f : .5f) : Constrained ? .5f : 1f;
        public static void Sample(float dt)
        {
            // Ignore load stalls and require sustained pressure before reducing decoration.
            if (dt <= 0 || dt > .25f) return;
            window += dt;
            frames++;
            if (window < .5f) return;
            float fps = frames/window;
            if (fps < 42) { slow += window; fast = Mathf.Max(0,fast-2*window); }
            else if (fps > 53) { fast += window; slow = Mathf.Max(0,slow-window); }
            else { fast = Mathf.Max(0,fast-window); slow = Mathf.Max(0,slow-window); }
            frames=0;
            window=0;
            if (slow >= 1.5f) { Constrained=true; slow=fast=0; }
            if (fast >= 5f) Reset();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() { slow=fast=window=0; frames=0; Constrained=false; viewFrame=-1; }
    }
}
