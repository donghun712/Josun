using System;
using UnityEngine;

namespace Joseon.Gameplay.Pickups
{
    public sealed class RewardChest : MonoBehaviour
    {
        public static event Action<Vector3> AnyCollected;
        private Transform target;
        private Func<bool> collectReward;
        private float collectDistance;

        public bool IsCollected { get; private set; }

        public void Initialize(Transform newTarget, float newCollectDistance, Func<bool> onCollectReward)
        {
            target = newTarget;
            collectDistance = Mathf.Max(0.1f, newCollectDistance);
            collectReward = onCollectReward ?? throw new ArgumentNullException(nameof(onCollectReward));
            IsCollected = false;
        }

        private void Update()
        {
            if (IsCollected || target == null || collectReward == null || Time.deltaTime <= 0f) return;
            if (((Vector2)target.position - (Vector2)transform.position).sqrMagnitude > collectDistance * collectDistance) return;
            if (!collectReward()) return;

            IsCollected = true;
            AnyCollected?.Invoke(transform.position);
            gameObject.SetActive(false);
        }
    }
}
