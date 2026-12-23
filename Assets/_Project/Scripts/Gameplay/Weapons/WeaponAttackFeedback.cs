using System;
using Joseon.Gameplay.Data;
using UnityEngine;

namespace Joseon.Gameplay.Weapons
{
    public static class WeaponAttackFeedback
    {
        public static event Action<GameObject, WeaponBehaviourType, Vector2> AnyPerformed;
        public static event Action<GameObject, WeaponBehaviourType, Vector2, float> AnyPrepared;
        public static event Action<GameObject, WeaponBehaviourType> PreparationCancelled;
        public static void CancelPreparation(GameObject source, WeaponBehaviourType behaviour)
        {
            if (source != null) PreparationCancelled?.Invoke(source, behaviour);
        }

        public static void Prepare(GameObject source, WeaponBehaviourType behaviour, Vector2 direction, float seconds)
        {
            if (source == null || seconds <= 0f) return;
            AnyPrepared?.Invoke(source, behaviour, direction.sqrMagnitude < .001f ? Vector2.right : direction.normalized, seconds);
        }

        public static void Report(GameObject source, WeaponBehaviourType behaviour, Vector2 direction)
        {
            if (source == null) return;
            AnyPerformed?.Invoke(source, behaviour,
                direction.sqrMagnitude < 0.001f ? Vector2.right : direction.normalized);
        }
    }
}
