using System;
using Joseon.Gameplay.Combat;
using UnityEngine;

namespace Joseon.Gameplay.Pickups
{
    public enum FieldPickupType
    {
        Healing,
        ExperienceMagnet,
        Currency,
        Collectible
    }

    public static class TemporaryFieldDropSchedule
    {
        public static bool TryGet(int killCount, out FieldPickupType type, out float amount)
        {
            type = default; amount = 0f;
            if (killCount > 0 && killCount % 12 == 0)
            {
                // Keep the old priority slot empty when skipped, rather than turning
                // it into an extra currency drop. Magnet frequency is halved.
                if (killCount % 24 != 0) return false;
                type = FieldPickupType.ExperienceMagnet;
                amount = 1f;
                return true;
            }
            if (killCount > 0 && killCount % 8 == 0)
            {
                if (killCount % 16 != 0) return false;
                type = FieldPickupType.Healing;
                amount = 20f;
                return true;
            }
            if (killCount > 0 && killCount % 5 == 0)
            {
                type = FieldPickupType.Currency;
                amount = 3f;
                return true;
            }
            type = default;
            amount = 0f;
            return false;
        }
    }

    public sealed class FieldPickup : MonoBehaviour
    {
        public static event Action<Vector3, FieldPickupType> AnyCollected;
        private Transform target;
        private Health targetHealth;
        private Action attractExperience;
        private Action<int> addCurrency;
        private Action<FieldPickup> release;
        private Func<int, bool> collectCollectible;
        private int collectibleIndex;
        private float amount;
        private bool collected;

        public FieldPickupType PickupType { get; private set; }
        public float Amount => amount;

        public void Initialize(
            FieldPickupType type,
            Transform player,
            Health health,
            float value,
            Action attractExperienceAction,
            Action<int> addCurrencyAction,
            Action<FieldPickup> releaseAction,
            Func<int, bool> collectibleAction = null,
            int itemIndex = -1)
        {
            PickupType = type;
            target = player;
            targetHealth = health;
            amount = Mathf.Max(0f, value);
            attractExperience = attractExperienceAction;
            addCurrency = addCurrencyAction;
            release = releaseAction;
            collectCollectible = collectibleAction;
            collectibleIndex = itemIndex;
            collected = false;
        }

        private void Update()
        {
            if (target == null || collected || Time.deltaTime <= 0f) return;
            var distance = Vector2.Distance(transform.position, target.position);
            if (distance <= 0.65f)
            {
                CollectNow();
                return;
            }
            if (distance <= 3f)
                transform.position = Vector3.MoveTowards(transform.position, target.position, 7f * Time.deltaTime);
        }

        public bool CollectNow()
        {
            if (collected) return false;
            if (PickupType == FieldPickupType.Collectible && (collectCollectible == null || !collectCollectible(collectibleIndex)))
                return false;
            collected = true;
            switch (PickupType)
            {
                case FieldPickupType.Healing:
                    targetHealth?.Heal(amount);
                    break;
                case FieldPickupType.ExperienceMagnet:
                    attractExperience?.Invoke();
                    break;
                case FieldPickupType.Currency:
                    addCurrency?.Invoke(Mathf.RoundToInt(amount));
                    break;
                case FieldPickupType.Collectible:
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
            AnyCollected?.Invoke(transform.position, PickupType);
            release?.Invoke(this);
            return true;
        }
    }
}
