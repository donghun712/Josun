using Joseon.Core.Content;
using UnityEngine;

namespace Joseon.Gameplay.Data
{
    [CreateAssetMenu(menuName = "Joseon/Character", fileName = "Character_")]
    public sealed class CharacterData : ContentDefinition
    {
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(0f)] private float moveSpeed = 5f;

        public float MaxHealth => maxHealth;
        public float MoveSpeed => moveSpeed;
    }
}
