using System.Collections.Generic;
using Joseon.Gameplay.Combat;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    // One owner/weapon shares a per-target hit interval across all its base fire patches.
    // Evolved garlic and Jujakung deliberately do not use this limiter.
    public sealed class SharedAreaHitCadence
    {
        private readonly Dictionary<Health, float> nextHit = new Dictionary<Health, float>();
        private readonly List<Health> expired = new List<Health>();
        private float nextCleanup;
        public bool TryHit(Health target, float now, float interval)
        {
            if (target == null || !target.IsAlive) return false;
            if (now >= nextCleanup)
            {
                expired.Clear();
                foreach (var pair in nextHit)
                    if (pair.Key == null || !pair.Key.IsAlive || pair.Value <= now) expired.Add(pair.Key);
                foreach (var key in expired) nextHit.Remove(key);
                nextCleanup = now + 1;
            }
            if (nextHit.TryGetValue(target, out var at) && now + .00001f < at) return false;
            nextHit[target] = now + Mathf.Max(.05f, interval);
            return true;
        }
        public void Clear() { nextHit.Clear(); expired.Clear(); nextCleanup = 0; }
    }
}
