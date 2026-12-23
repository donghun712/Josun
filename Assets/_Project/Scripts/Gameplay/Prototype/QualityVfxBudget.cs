using System.Collections.Generic;
using Joseon.Gameplay.Persistence;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    // Only decorative particles participate. Damage queries, outlines, travelling
    // projectiles and hostile attack warnings never enter this budget.
    public static class QualityVfxBudget
    {
        private sealed class Entry
        { public Object owner; public Vector3 position; public int flames, particles, allowedFlames, allowedParticles; public float distance; }
        private static readonly Dictionary<int, Entry> entries = new Dictionary<int, Entry>();
        private static readonly Stack<Entry> reusable = new Stack<Entry>();
        private static readonly List<Entry> ordered = new List<Entry>();
        private static readonly List<int> expired = new List<int>();
        private static Camera camera;
        private static float nextRefresh;
        public static int RegisteredEffects => entries.Count;
        public static int Request(Object owner, Vector3 position, int desired, bool particles = false)
        {
            if (QualityPresentationStyle.Baseline) return desired;
            var id = owner.GetInstanceID();
            var added = !entries.TryGetValue(id, out var entry);
            if (added)
            { entry = reusable.Count > 0 ? reusable.Pop() : new Entry(); entry.owner = owner; entries[id] = entry; }
            entry.position = position;
            var changed = particles ? entry.particles != desired : entry.flames != desired;
            if (particles) entry.particles = desired; else entry.flames = desired;
            if (added || changed || Time.unscaledTime >= nextRefresh) Rebuild();
            return Mathf.Min(desired, particles ? entry.allowedParticles : entry.allowedFlames);
        }
        public static void Release(Object owner)
        {
            if (owner == null || !entries.TryGetValue(owner.GetInstanceID(), out var entry)) return;
            entries.Remove(owner.GetInstanceID()); Recycle(entry);
        }
        private static void Recycle(Entry entry)
        { entry.owner = null; entry.flames = entry.particles = entry.allowedFlames = entry.allowedParticles = 0; reusable.Push(entry); }
        private static void Rebuild()
        {
            nextRefresh = Time.unscaledTime + .12f;
            if (camera == null) camera = Camera.main;
            var focus = camera == null ? Vector3.zero : camera.transform.position;
            ordered.Clear(); expired.Clear();
            foreach (var pair in entries)
            {
                var e = pair.Value;
                if (e.owner == null) { expired.Add(pair.Key); continue; }
                e.distance = ((Vector2)(e.position - focus)).sqrMagnitude;
                ordered.Add(e);
            }
            foreach (var id in expired) { Recycle(entries[id]); entries.Remove(id); }
            ordered.Sort(Compare);
            var scale = DecorativeLoad.Scale;
            var fire = Mathf.RoundToInt(QualityPresentationStyle.Current.maximumDecorativeFlames * scale);
            var particles = Mathf.RoundToInt(QualityPresentationStyle.Current.maximumAreaParticles * scale);
            foreach (var e in ordered)
            {
                e.allowedFlames = Mathf.Min(e.flames, fire); fire -= e.allowedFlames;
                e.allowedParticles = Mathf.Min(e.particles, particles); particles -= e.allowedParticles;
            }
        }
        private static int Compare(Entry a, Entry b)
        {
            var distance = a.distance.CompareTo(b.distance);
            return distance != 0 ? distance : a.owner.GetInstanceID().CompareTo(b.owner.GetInstanceID());
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { entries.Clear(); ordered.Clear(); expired.Clear(); reusable.Clear(); camera = null; nextRefresh = 0; }
    }
}
