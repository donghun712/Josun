using Joseon.Gameplay.Progression;
using System;
using UnityEngine;

namespace Joseon.Gameplay.Pickups
{
    public sealed class ExperienceGem : MonoBehaviour
    {
        public static event Action<Vector3> AnyCollected;
        private Transform target;
        private PlayerProgression progression;
        private int value;
        private float collectRadius;
        private float attractionSpeed;
        private Action<ExperienceGem> release;
        private bool forceAttract;

        public int ExperienceValue => value;
        public float AttractionRadius => progression == null ? 4f : 4f * progression.PickupRadiusMultiplier;
        public float CollectRadius => collectRadius;

        public void Initialize(
            Transform player,
            PlayerProgression playerProgression,
            int experienceValue,
            Action<ExperienceGem> releaseAction)
        {
            target = player;
            progression = playerProgression;
            value = Mathf.Max(1, experienceValue);
            collectRadius = 0.6f;
            attractionSpeed = 9f;
            release = releaseAction;
            forceAttract = false;
        }

        public void ForceAttract() => forceAttract = true;

        private void Update()
        {
            if (target == null || progression == null || Time.deltaTime <= 0f)
            {
                return;
            }

            var delta = target.position - transform.position;
            var distance = delta.magnitude;
            if (distance <= collectRadius)
            {
                progression.AddExperience(value);
                AnyCollected?.Invoke(transform.position);
                release?.Invoke(this);
                return;
            }

            if (forceAttract || distance <= AttractionRadius)
            {
                transform.position = Vector3.MoveTowards(
                    transform.position,
                    target.position,
                    attractionSpeed * Time.deltaTime);
            }
        }
    }
}
