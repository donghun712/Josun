using System;
using UnityEngine;

namespace Joseon.Core.Stats
{
    public enum StatModifierOperation
    {
        Flat,
        AdditivePercent,
        Multiplicative
    }

    [Serializable]
    public struct StatModifier
    {
        [SerializeField] private StatType stat;
        [SerializeField] private StatModifierOperation operation;
        [SerializeField] private float value;

        public StatModifier(StatType stat, StatModifierOperation operation, float value)
        {
            this.stat = stat;
            this.operation = operation;
            this.value = value;
        }

        public StatType Stat => stat;
        public StatModifierOperation Operation => operation;
        public float Value => value;
    }
}

